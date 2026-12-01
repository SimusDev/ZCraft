using System;
using System.Collections.Generic;
using Godot;
using ZCraft.Source.Networking;
using ZCraft.Source.World.Player;

namespace ZCraft.Source.World;

public partial class Level
{
	private const double InterestInterval = 0.1;

	private sealed class PeerInterest
	{
		public PlayerLevelTracker Tracker;
		public readonly HashSet<Node> Visible = new();
		public readonly Queue<Node> PendingAppearances = new();
		public readonly Queue<ulong> PendingRemovals = new();
		public readonly Dictionary<ulong, (int Cost, NetworkRegion Region)> InFlightAppearances = new();
		public long InFlightBytes;
		public ulong RetryFromFrame;
	}

	private readonly record struct SpatialEntry(Vector3 Position, Vector3I Cell);

	private readonly Dictionary<int, PeerInterest> _interestPeers = new();
	private readonly HashSet<Node> _pendingRoots = new();
	private readonly HashSet<Node> _globalRoots = new();
	private readonly HashSet<Node3D> _movingRoots = new();
	private readonly Dictionary<Node, SpatialEntry> _spatialEntries = new();
	private readonly Dictionary<Vector3I, HashSet<Node>> _cells = new();

	private readonly List<Node> _registrationBuffer = new();
	private readonly List<Node> _removalBuffer = new();
	private readonly Dictionary<int, PlayerLevelTracker> _observers = new();
	private double _elapsedInterest = InterestInterval;

	public override void _PhysicsProcess(double delta)
	{
		if (!_serverSide)
			return;

		RegisterPendingRoots();
		foreach (Node3D body in _movingRoots)
			UpdateSpatialPosition(body);

		_elapsedInterest += delta;
		if (_elapsedInterest < InterestInterval)
			return;

		_elapsedInterest %= InterestInterval;
		RefreshInterest();
	}

	private void RegisterPendingRoots()
	{
		if (_pendingRoots.Count == 0)
			return;

		_registrationBuffer.AddRange(_pendingRoots);
		_pendingRoots.Clear();
		foreach (Node node in _registrationBuffer)
		{
			if (!IsInstanceValid(node) || node.GetParent() != this || node.IsQueuedForDeletion() ||
				!_replicatedTrees.ContainsKey(node))
				continue;

			if (node is Node3D body)
			{
				UpdateSpatialPosition(body);
				if (IsDynamicObject(body))
					_movingRoots.Add(body);
			}
			else
				_globalRoots.Add(node);
		}
		_registrationBuffer.Clear();
		_elapsedInterest = InterestInterval;
	}

	private static Vector3I GetCell(Vector3 position) => new(
		Mathf.FloorToInt(position.X / ChunkSize),
		Mathf.FloorToInt(position.Y / ChunkSize),
		Mathf.FloorToInt(position.Z / ChunkSize));

	private void UpdateSpatialPosition(Node3D body)
	{
		Vector3 position = body.GlobalPosition;
		if (!position.IsFinite())
		{
			if (_spatialEntries.Remove(body, out var previous))
				RemoveFromCell(body, previous.Cell);
			return;
		}

		Vector3I cell = GetCell(position);
		if (_spatialEntries.TryGetValue(body, out var entry))
		{
			if (entry.Cell == cell)
			{
				if (entry.Position != position)
					_spatialEntries[body] = new(position, cell);
				return;
			}
			RemoveFromCell(body, entry.Cell);
		}

		if (!_cells.TryGetValue(cell, out var members))
			_cells[cell] = members = new();
		members.Add(body);
		_spatialEntries[body] = new(position, cell);
	}

	private void RemoveFromCell(Node node, Vector3I cell)
	{
		var members = _cells[cell];
		members.Remove(node);
		if (members.Count == 0)
			_cells.Remove(cell);
	}

	private void OpenInterest(int peer)
	{
		if (_interestPeers.TryAdd(peer, new PeerInterest()))
		{
			PeerVisibility.Add(peer);
			_elapsedInterest = InterestInterval;
		}
	}

	private void RefreshInterest()
	{
		if (_interestPeers.Count == 0)
			return;

		_observers.Clear();
		foreach (PlayerLevelTracker tracker in _playerTrackers)
		{
			int peer = tracker.GetMultiplayerAuthority();
			if (_interestPeers.ContainsKey(peer) && !IsNodeTreeQueuedForDeletion(tracker))
				_observers[peer] = tracker;
		}

		float loadDistance = Math.Clamp(RenderDistance, 1, 16) * ChunkSize;
		float unloadMargin = float.IsFinite(InterestUnloadMargin) ? Math.Clamp(InterestUnloadMargin, 0, 4) : 1;
		float unloadDistance = loadDistance + unloadMargin * ChunkSize;
		foreach (var (peer, interest) in _interestPeers)
		{
			interest.PendingAppearances.Clear();
			_observers.TryGetValue(peer, out var tracker);
			if (interest.Tracker != tracker)
			{
				ForgetSpatial(peer, interest);
				interest.Tracker = tracker;
			}

			Node ownedRoot = tracker != null ? FindDirectRoot(tracker) : null;
			if (ownedRoot != null && _replicatedTrees.ContainsKey(ownedRoot))
				QueueAppearance(interest, ownedRoot);
			foreach (Node node in _globalRoots)
				if (node != ownedRoot)
					QueueAppearance(interest, node);

			Node3D tracked = tracker?.TrackNode;
			if (!IsInstanceValid(tracked) || !tracked.IsInsideTree() || !tracked.GlobalPosition.IsFinite())
			{
				ForgetSpatial(peer, interest, ownedRoot);
				continue;
			}

			Vector3 center = tracked.GlobalPosition;
			UnloadFarRoots(peer, interest, ownedRoot, center, unloadDistance * unloadDistance);
			CollectNearRoots(interest, ownedRoot, center, loadDistance);
		}
	}

	private Node FindDirectRoot(Node node)
	{
		while (node.GetParent() is Node parent)
		{
			if (parent == this)
				return node;
			node = parent;
		}
		return null;
	}

	private void CollectNearRoots(PeerInterest interest, Node ownedRoot, Vector3 center, float radius)
	{
		Vector3 extent = Vector3.One * radius;
		Vector3I min = GetCell(center - extent);
		Vector3I max = GetCell(center + extent);
		float radiusSquared = radius * radius;

		for (int z = min.Z; z <= max.Z; z++)
			for (int y = min.Y; y <= max.Y; y++)
				for (int x = min.X; x <= max.X; x++)
				{
					if (!_cells.TryGetValue(new Vector3I(x, y, z), out var members))
						continue;

					foreach (Node node in members)
						if (node != ownedRoot && center.DistanceSquaredTo(_spatialEntries[node].Position) <= radiusSquared)
							QueueAppearance(interest, node);
				}
	}

	private void UnloadFarRoots(int peer, PeerInterest interest, Node ownedRoot, Vector3 center, float radiusSquared)
	{
		foreach (Node node in interest.Visible)
		{
			if (node is Node3D && node != ownedRoot &&
				(!_spatialEntries.TryGetValue(node, out var entry) || center.DistanceSquaredTo(entry.Position) > radiusSquared))
				_removalBuffer.Add(node);
		}
		HideBufferedRoots(peer, interest);
	}

	private void ForgetSpatial(int peer, PeerInterest interest, Node ownedRoot = null)
	{
		foreach (Node node in interest.Visible)
			if (node is Node3D && node != ownedRoot)
				_removalBuffer.Add(node);
		HideBufferedRoots(peer, interest);
	}

	private void HideBufferedRoots(int peer, PeerInterest interest)
	{
		foreach (Node node in _removalBuffer)
			HideRoot(peer, interest, node, _replicatedTrees[node]);
		_removalBuffer.Clear();
	}

	private void QueueAppearance(PeerInterest interest, Node node)
	{
		if (!interest.Visible.Contains(node) && !_unsendableRoots.Contains(node) && !node.IsQueuedForDeletion())
			interest.PendingAppearances.Enqueue(node);
	}

	private void HideRoot(int peer, PeerInterest interest, Node node, LevelUniqueTree tree)
	{
		interest.Visible.Remove(node);
		tree.NetworkRegion.RemoveViewer(peer);
		if (NetworkManager.IsPeerConnected(peer))
			interest.PendingRemovals.Enqueue(tree.RootUniqueId);
	}

	private void RemoveServerRoot(Node node, LevelUniqueTree tree)
	{
		_globalRoots.Remove(node);
		_unsendableRoots.Remove(node);
		if (node is Node3D body)
			_movingRoots.Remove(body);
		if (_spatialEntries.Remove(node, out var entry))
			RemoveFromCell(node, entry.Cell);

		var peers = tree.NetworkRegion.Peers;
		for (int i = peers.Count - 1; i >= 0; i--)
		{
			int peer = peers[i];
			if (_interestPeers.TryGetValue(peer, out var interest))
				HideRoot(peer, interest, node, tree);
		}
	}

	private void CloseTrackerInterest(PlayerLevelTracker tracker)
	{
		foreach (var (peer, interest) in _interestPeers)
		{
			if (interest.Tracker != tracker)
				continue;

			interest.Tracker = null;
			interest.PendingAppearances.Clear();
			ForgetSpatial(peer, interest);
			_elapsedInterest = InterestInterval;
		}
	}

	private void OnPeerDisconnected(long id)
	{
		int peer = (int)id;
		OnlinePlayerPeers.Remove(peer);
		PeerVisibility.Remove(peer);
		if (!_interestPeers.Remove(peer, out var interest))
			return;

		foreach (Node node in interest.Visible)
			if (_replicatedTrees.TryGetValue(node, out var tree))
				tree.NetworkRegion.RemoveViewer(peer);
	}

	private void ClearInterest()
	{
		_pendingRoots.Clear();
		_interestPeers.Clear();
		_globalRoots.Clear();
		_movingRoots.Clear();
		_spatialEntries.Clear();
		_cells.Clear();
		_observers.Clear();
		_unsendableRoots.Clear();
		PeerVisibility.Clear();
		OnlinePlayerPeers.Clear();
	}
}
