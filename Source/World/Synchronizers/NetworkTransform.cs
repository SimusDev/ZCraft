using System;
using Godot;
using ZCraft.Source.Entity;
using ZCraft.Source.Networking;
using ZCraft.Source.Serialization;

namespace ZCraft.Source.World.Synchronizers;

[GlobalClass]
public partial class NetworkTransform : Node, ILevelObject, INetworkReplicationObject, ITickable
{
	private const double IdleRefreshInterval = 1.0;
	private const int SettleRepeats = 2;
	private const int PoseBytes = 24;
	private const float PoseToleranceSquared = .0001f * .0001f;

	[Export] private bool _serverAuth = true;
	[Export] private Godot.Collections.Array<Node3D> _nodes = new();
	[Export] private double _tickRate = 0;
	[Export] private double _interpolationDelayTicks = 1.5;

	private readonly record struct Pose(Vector3 Position, Vector3 Rotation)
	{
		public bool Matches(Pose other) => Position.DistanceSquaredTo(other.Position) <= PoseToleranceSquared &&
			Rotation.DistanceSquaredTo(other.Rotation) <= PoseToleranceSquared;
	}

	private struct Blend
	{
		public Pose From;
		public Pose Target;
		public double Elapsed;
		public bool Active;
	}

	private Node3D[] _trackedNodes = Array.Empty<Node3D>();
	private Pose[] _lastSent;
	private Pose[] _sample;
	private Blend[] _blends;
	private bool _interpolating;
	private bool _hasSent;
	private int _repeats;
	private int _lastViewerCount;
	private ulong _lastViewerRevision;
	private double _tickInterval;
	private double _tickTime;
	private double _sinceLastSend;
	private double _interpolationDuration;
	private NetworkRegion _network;

	public override void _EnterTree()
	{
		if (_serverAuth)
			SetMultiplayerAuthority(NetworkManager.ServerId, false);

		double tickRate = double.IsFinite(_tickRate) && _tickRate > 0 ? _tickRate : 32;
		_tickInterval = 1.0 / tickRate;
		_interpolationDuration = double.IsFinite(_interpolationDelayTicks)
			? Math.Max(0, _tickInterval * _interpolationDelayTicks) : _tickInterval * 1.5;
		_trackedNodes = new Node3D[_nodes.Count];
		_nodes.CopyTo(_trackedNodes, 0);
		_lastSent = null;
		_sample = null;
		_blends = null;
		ResetStream();
		Ticker.Registry.Add(this);
	}

	public override void _ExitTree()
	{
		Ticker.Registry.Remove(this);
		ResetStream();
	}

	void ITickable.OnTick(double delta)
	{
		if (_network == null || _trackedNodes.Length == 0)
			return;

		_tickTime += delta;
		_sinceLastSend += delta;
		bool sampleDue = _tickTime >= _tickInterval;
		if (!sampleDue && !_interpolating)
			return;
		if (sampleDue)
			_tickTime %= _tickInterval;

		bool isServer = NetworkManager.IsServer;
		int viewerCount = isServer ? _network.ReadyViewerCount : 1;
		if (viewerCount == 0)
		{
			_hasSent = false;
			if (!_interpolating)
				return;
		}
		if (!isServer && Multiplayer.MultiplayerPeer?.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Connected)
		{
			ResetStream();
			return;
		}

		bool localAuthority = isServer ? GetMultiplayerAuthority() == NetworkManager.ServerId : IsMultiplayerAuthority();
		if (_interpolating)
		{
			if (localAuthority)
			{
				Array.Clear(_blends);
				_interpolating = false;
			}
			else
				AdvanceInterpolation(delta);
		}

		if (!sampleDue || viewerCount == 0)
			return;

		if (!isServer && !localAuthority)
		{
			_hasSent = false;
			return;
		}

		SendIfNeeded(isServer, viewerCount, _network.ReadyViewerRevision);
	}

	private void SendIfNeeded(bool isServer, int viewerCount, ulong viewerRevision)
	{
		_sample ??= new Pose[_trackedNodes.Length];
		_lastSent ??= new Pose[_trackedNodes.Length];
		bool changed = false;
		for (int i = 0; i < _trackedNodes.Length; i++)
		{
			Node3D node = _trackedNodes[i];
			// Пустой слот занимает прежнее место в пакете.
			Pose pose = IsInstanceValid(node) ? new Pose(node.Position, node.Rotation) : _lastSent[i];
			_sample[i] = pose;
			changed |= !_lastSent[i].Matches(pose);
		}

		bool audienceChanged = !_hasSent || viewerRevision != _lastViewerRevision || viewerCount > _lastViewerCount;
		_lastViewerCount = viewerCount;
		if (!audienceChanged && !changed && _repeats == 0 && _sinceLastSend < IdleRefreshInterval)
			return;

		var packer = BytePackerPool.Rent();
		try
		{
			packer.WriteByte(0);
			packer.WriteVarInt(_sample.Length);
			foreach (Pose pose in _sample)
			{
				packer.WriteVector3(pose.Position);
				packer.WriteVector3(pose.Rotation);
			}

			if (isServer)
				_network.ServerBroadcast(this, packer, NetworkManager.NetChannel.Unreliable);
			else
				_network.ClientSend(this, packer, NetworkManager.NetChannel.Unreliable);
		}
		finally
		{
			BytePackerPool.Return(packer);
		}

		(_sample, _lastSent) = (_lastSent, _sample);
		_hasSent = true;
		_sinceLastSend = 0;
		_lastViewerRevision = viewerRevision;
		// Последняя поза повторяется, если один из ненадёжных пакетов потерялся.
		_repeats = audienceChanged || changed ? SettleRepeats : Math.Max(0, _repeats - 1);
	}

	void INetworkReplicationObject.OnNetworkMessage(int fromPeer, BytePacker packer)
	{
		if (_network == null || packer.Remaining < 2)
			return;
		if (NetworkManager.IsServer)
		{
			if (fromPeer == NetworkManager.ServerId || fromPeer != GetMultiplayerAuthority())
				return;
		}
		else if (fromPeer != NetworkManager.ServerId || IsMultiplayerAuthority())
			return;

		if (packer.ReadByte() != 0)
			return;
		int count = packer.ReadVarInt();
		if (count < 0 || count > packer.Remaining / PoseBytes || packer.Remaining != count * PoseBytes)
			return;

		int toApply = Math.Min(count, _trackedNodes.Length);
		if (toApply == 0)
			return;

		_blends ??= new Blend[_trackedNodes.Length];
		for (int i = 0; i < toApply; i++)
		{
			var target = new Pose(packer.ReadVector3(), packer.ReadVector3());
			Node3D node = _trackedNodes[i];
			if (!IsInstanceValid(node) || !target.Position.IsFinite() || !target.Rotation.IsFinite())
				continue;

			ref Blend blend = ref _blends[i];
			if (blend.Active && blend.Target.Matches(target))
				continue;

			var current = new Pose(node.Position, node.Rotation);
			if (current.Matches(target))
			{
				blend.Active = false;
				continue;
			}

			blend = new Blend { From = current, Target = target, Active = true };
			_interpolating = true;
		}
	}

	private void AdvanceInterpolation(double delta)
	{
		_interpolating = false;
		for (int i = 0; i < _blends.Length; i++)
		{
			ref Blend blend = ref _blends[i];
			if (!blend.Active)
				continue;

			Node3D node = _trackedNodes[i];
			if (!IsInstanceValid(node))
			{
				blend.Active = false;
				continue;
			}

			blend.Elapsed += delta;
			if (blend.Elapsed >= _interpolationDuration)
			{
				node.Position = blend.Target.Position;
				node.Rotation = blend.Target.Rotation;
				blend.Active = false;
				continue;
			}

			float weight = (float)(blend.Elapsed / _interpolationDuration);
			node.Position = blend.From.Position.Lerp(blend.Target.Position, weight);
			node.Rotation = new Vector3(
				Mathf.LerpAngle(blend.From.Rotation.X, blend.Target.Rotation.X, weight),
				Mathf.LerpAngle(blend.From.Rotation.Y, blend.Target.Rotation.Y, weight),
				Mathf.LerpAngle(blend.From.Rotation.Z, blend.Target.Rotation.Z, weight));
			_interpolating = true;
		}
	}

	private void ResetStream()
	{
		_hasSent = false;
		_interpolating = false;
		if (_blends != null)
			Array.Clear(_blends);
		_tickTime = 0;
		_sinceLastSend = 0;
	}

	public void SnapshotNetworkWrite(BytePacker packer) {}
	public void SnapshotNetworkRead(BytePacker packer) {}
	public void SnapshotSave(TagCompound tagCompound) {}
	public void SnapshotLoad(TagCompound tagCompound) {}

	public void LevelObjectCreate(Level level, NetworkId id, NetworkRegion network)
	{
		_network = network;
		ResetStream();
		NetworkReplicator.AddObject(this, id);
	}

	public void LevelObjectDestroy(Level level)
	{
		_network = null;
		ResetStream();
		NetworkReplicator.RemoveObject(this);
	}
}
