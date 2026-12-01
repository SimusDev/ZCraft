using System;
using System.Collections.Generic;
using Godot;
using ZCraft.Source.Networking;
using ZCraft.Source.Serialization;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ZCraft.Source.World;

public partial class Level
{
	private const int MinimumAppearanceCost = 1024;
	private const int MaximumAcknowledgements = (NetworkTransport.MaxRawPacketBytes - 17) / 10;

	private sealed class ClientAppearance(ulong rootId, ulong visibility, long sceneUid, string scenePath)
	{
		public ulong RootId { get; } = rootId;
		public ulong Visibility { get; } = visibility;
		public long SceneUid { get; } = sceneUid;
		public string ScenePath { get; } = scenePath;
		public LinkedListNode<ClientWork> Spawn;
		public int DeferredMessages;
		public bool Cancelled;
	}

	private enum WorkKind { Appear, Remove, Message }

	private readonly record struct ClientWork(WorkKind Kind, ulong RootId, ClientAppearance Appearance = null,
		BytePacker Payload = null, NetworkId ObjectId = default);

	private readonly HashSet<Node> _unsendableRoots = new();
	private int _nextStreamingPeer;

	private readonly LinkedList<ClientWork> _clientWork = new();
	private readonly Dictionary<ulong, ClientAppearance> _clientPendingByRoot = new();
	private readonly Dictionary<ulong, ClientAppearance> _clientPendingByVisibility = new();
	private readonly HashSet<ulong> _clientPendingRemovals = new();
	private readonly List<ulong> _clientAcknowledgements = new();

	public override void _Process(double delta)
	{
		double budget = _serverSide ? ServerInterestBudgetMs : ClientInterestBudgetMs;
		if (!double.IsFinite(budget) || budget <= 0)
			budget = 2;

		long deadline = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * (Math.Min(budget, 1000) / 1000));
		if (_serverSide)
			StreamServerFrame(deadline);
		else
			StreamClientFrame(deadline);
	}

	private void StreamServerFrame(long deadline)
	{
		int peerCount = PeerVisibility.Count;
		if (peerCount == 0)
			return;

		ulong frame = Engine.GetProcessFrames();
		long window = Math.Clamp(InterestWindowKiB, 64, 16384) * 1024L;
		int idlePeers = 0;
		do
		{
			if (_nextStreamingPeer >= peerCount)
				_nextStreamingPeer = 0;
			int peer = PeerVisibility[_nextStreamingPeer++];
			if (StreamNextServerOperation(peer, _interestPeers[peer], window, frame))
				idlePeers = 0;
			else
				idlePeers++;
		}
		while (idlePeers < peerCount && Stopwatch.GetTimestamp() < deadline);
	}

	private bool StreamNextServerOperation(int peer, PeerInterest interest, long window, ulong frame)
	{
		if (interest.RetryFromFrame > frame || !NetworkManager.IsPeerConnected(peer))
			return false;

		if (interest.PendingRemovals.TryPeek(out ulong rootId))
		{
			if (!SendRemoval(peer, rootId))
			{
				interest.RetryFromFrame = frame + 1;
				return false;
			}
			interest.PendingRemovals.Dequeue();
			return true;
		}

		if (interest.InFlightBytes >= window || !interest.PendingAppearances.TryPeek(out Node node))
			return false;

		if (!IsInstanceValid(node) || node.IsQueuedForDeletion() || _unsendableRoots.Contains(node) ||
			interest.Visible.Contains(node) || !_replicatedTrees.TryGetValue(node, out var tree))
		{
			interest.PendingAppearances.Dequeue();
			return true;
		}

		ulong visibility = ZCraftWorld.GenerateUniqueId();
		AppearanceResult result = SendAppearance(peer, node, tree, visibility, out int size);
		if (result == AppearanceResult.Retry)
		{
			interest.RetryFromFrame = frame + 1;
			return false;
		}

		interest.PendingAppearances.Dequeue();
		if (result == AppearanceResult.Skip)
		{
			_unsendableRoots.Add(node);
			return true;
		}

		int cost = Math.Max(size, MinimumAppearanceCost);
		interest.InFlightAppearances.Add(visibility, (cost, tree.NetworkRegion));
		interest.InFlightBytes += cost;
		interest.Visible.Add(node);
		tree.NetworkRegion.AddViewer(peer, visibility);
		return true;
	}

	private void ReceiveAppearanceAcknowledgements(int peer, BytePacker packer)
	{
		if (!_interestPeers.TryGetValue(peer, out var interest))
			return;

		while (packer.Remaining > 0)
		{
			ulong visibility = packer.ReadVarULong();
			if (interest.InFlightAppearances.Remove(visibility, out var pending))
			{
				interest.InFlightBytes -= pending.Cost;
				pending.Region.ConfirmViewer(peer, visibility);
			}
		}
	}

	private void EnqueueClientAppearance(BytePacker packer)
	{
		long sceneUid = packer.ReadLong();
		string scenePath = sceneUid < 0 ? packer.ReadString() : null;
		ulong rootId = packer.ReadULong();
		ulong visibility = packer.ReadVarULong();
		if (visibility == 0 || _clientPendingByVisibility.ContainsKey(visibility))
			return;
		if (_clientPendingByRoot.ContainsKey(rootId) ||
			_clientRoots.ContainsKey(rootId) && !_clientPendingRemovals.Contains(rootId))
		{
			_clientAcknowledgements.Add(visibility);
			return;
		}

		var appearance = new ClientAppearance(rootId, visibility, sceneUid, scenePath);
		appearance.Spawn = _clientWork.AddLast(new ClientWork(WorkKind.Appear, rootId, appearance,
			BytePackerPool.Rent(packer.RemainingSpan)));
		_clientPendingByRoot.Add(rootId, appearance);
		_clientPendingByVisibility.Add(visibility, appearance);
		NetworkReplicator.TrackPendingReplica(visibility, this);
	}

	private void EnqueueClientRemoval(ulong rootId)
	{
		if (_clientPendingByRoot.TryGetValue(rootId, out var appearance))
		{
			appearance.Cancelled = true;
			if (appearance.Spawn != null)
			{
				BytePackerPool.Return(appearance.Spawn.Value.Payload);
				_clientWork.Remove(appearance.Spawn);
				appearance.Spawn = null;
			}
			AcknowledgeAppearance(appearance);
		}

		if (_clientRoots.TryGetValue(rootId, out Node node) && _clientPendingRemovals.Add(rootId))
		{
			_replicatedTrees[node].NetworkRegion.CloseReplica();
			_clientWork.AddLast(new ClientWork(WorkKind.Remove, rootId));
		}
	}

	internal bool QueuePendingReplicaMessage(ulong visibility, NetworkId id, ReadOnlySpan<byte> payload)
	{
		if (!_clientPendingByVisibility.TryGetValue(visibility, out var appearance))
			return false;

		appearance.DeferredMessages++;
		_clientWork.AddLast(new ClientWork(WorkKind.Message, appearance.RootId, appearance,
			BytePackerPool.Rent(payload), id));
		return true;
	}

	private void StreamClientFrame(long deadline)
	{
		while (_clientWork.First is { } next)
		{
			ClientWork work = next.Value;
			_clientWork.RemoveFirst();
			try
			{
				switch (work.Kind)
				{
					case WorkKind.Appear:
						work.Appearance.Spawn = null;
						CreateClientAppearance(work.Appearance, work.Payload);
						break;
					case WorkKind.Remove:
						_clientPendingRemovals.Remove(work.RootId);
						ReceiveRemoval(work.RootId);
						break;
					case WorkKind.Message:
						if (!work.Appearance.Cancelled)
							NetworkReplicator.DeliverPendingReplicaMessage(work.ObjectId, work.Appearance.Visibility, work.Payload);
						break;
				}
			}
			catch (Exception error)
			{
				if (work.Kind == WorkKind.Appear)
					work.Appearance.Cancelled = true;
				GD.PushError($"Ошибка репликации {work.RootId}: {error}");
			}
			finally
			{
				if (work.Payload != null)
					BytePackerPool.Return(work.Payload);
				if (work.Kind == WorkKind.Message)
					work.Appearance.DeferredMessages--;
				if (work.Appearance is { Spawn: null, DeferredMessages: 0 } appearance)
					AcknowledgeAppearance(appearance);
			}

			if (Stopwatch.GetTimestamp() >= deadline)
				break;
		}

		FlushAppearanceAcknowledgements();
	}

	private void AcknowledgeAppearance(ClientAppearance appearance)
	{
		if (!_clientPendingByVisibility.Remove(appearance.Visibility))
			return;

		_clientPendingByRoot.Remove(appearance.RootId);
		NetworkReplicator.UntrackPendingReplica(appearance.Visibility);
		_clientAcknowledgements.Add(appearance.Visibility);
	}

	private void FlushAppearanceAcknowledgements()
	{
		if (_clientAcknowledgements.Count == 0 || NetworkManager.IsServer)
			return;

		int count = Math.Min(MaximumAcknowledgements, _clientAcknowledgements.Count);
		var packer = BytePackerPool.Rent();
		try
		{
			packer.WriteByte((byte)PacketHeader.AppearancesConsumed);
			for (int i = 0; i < count; i++)
				packer.WriteVarULong(_clientAcknowledgements[i]);
			if (NetworkReplicator.TrySendMessageToServer(this, packer))
				_clientAcknowledgements.RemoveRange(0, count);
		}
		finally
		{
			BytePackerPool.Return(packer);
		}
	}

	private void ClearClientStreaming()
	{
		foreach (ClientWork work in _clientWork)
			if (work.Payload != null)
				BytePackerPool.Return(work.Payload);
		foreach (ulong visibility in _clientPendingByVisibility.Keys)
			NetworkReplicator.UntrackPendingReplica(visibility);
		_clientWork.Clear();
		_clientPendingByRoot.Clear();
		_clientPendingByVisibility.Clear();
		_clientPendingRemovals.Clear();
		_clientAcknowledgements.Clear();
	}
}
