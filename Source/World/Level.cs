using Godot;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using ZCraft.Source.Networking;
using ZCraft.Source.Serialization;
using ZCraft.Source.World.Player;

namespace ZCraft.Source.World;

public partial class Level : Node3D, INetworkReplicationObject
{
	public const int ChunkSize = 32;

	[Export] public bool Debug = true;
	[Export(PropertyHint.Range, "1,16,1")] public int RenderDistance = 4;
	[Export(PropertyHint.Range, "0,4,0.25")] public float InterestUnloadMargin = 1;
	[ExportGroup("Interest Streaming")]
	[Export(PropertyHint.Range, "0.1,50,0.1,or_greater")] public double ServerInterestBudgetMs = 2;
	[Export(PropertyHint.Range, "0.1,50,0.1,or_greater")] public double ClientInterestBudgetMs = 2;
	[Export(PropertyHint.Range, "64,16384,64")] public int InterestWindowKiB = 2048;

	public readonly List<int> PeerVisibility = new();
	public List<PlayerLevelTracker> PlayerTrackers => _playerTrackers;
	public List<int> OnlinePlayerPeers => _onlinePlayersPeers;
	public static List<Level> All { get; } = new();
	public static Level ClientLocalLevel;

	private readonly List<PlayerLevelTracker> _playerTrackers = new();
	private readonly List<int> _onlinePlayersPeers = new();
	private readonly Dictionary<string, long> _sceneFilePathCache = new();
	private readonly Dictionary<long, PackedScene> _packedSceneCache = new();
	private readonly Dictionary<Node, LevelUniqueTree> _replicatedTrees = new();
	private readonly Dictionary<ulong, Node> _clientRoots = new();
	private bool _serverSide;
	private string _savePath;

	private enum PacketHeader : byte
	{
		ObjectsRequest = 0,
		ObjectRemove = 2,
		ObjectAppear = 3,
		AppearancesConsumed = 4,
	}

	public long CacheSceneFileAndGetUID(string sceneFilePath)
	{
		if (!_sceneFilePathCache.TryGetValue(sceneFilePath, out long id))
		{
			id = ResourceLoader.GetResourceUid(sceneFilePath);
			_sceneFilePathCache.Add(sceneFilePath, id);
		}
		return id;
	}

	public PackedScene CacheUIDAndGetPackedScene(long sceneUid)
	{
		if (sceneUid < 0 || !ResourceUid.HasId(sceneUid))
			return null;

		if (!_packedSceneCache.TryGetValue(sceneUid, out PackedScene scene))
		{
			scene = GD.Load<PackedScene>(ResourceUid.GetIdPath(sceneUid));
			if (scene != null)
				_packedSceneCache.Add(sceneUid, scene);
		}
		return scene;
	}

	public string GenerateRuntimeSavePath()
	{
		string basePath = OS.HasFeature("editor") ? "res://.world" : OS.GetExecutablePath().PathJoin(".world");
		string levelPath = basePath.PathJoin(Name);
		DirAccess.MakeDirRecursiveAbsolute(levelPath);
		return levelPath;
	}

	public override void _EnterTree()
	{
		_serverSide = NetworkManager.IsServer;
		All.Add(this);
		NetworkReplicator.AddObject(this, new NetworkId(GetPath()));
		ChildExitingTree += OnChildExitingTree;
		if (_serverSide)
		{
			ChildEnteredTree += OnChildEnteredTree;
			Multiplayer.PeerDisconnected += OnPeerDisconnected;
		}
	}

	public override void _Ready()
	{
		if (_serverSide)
		{
			_savePath = GenerateRuntimeSavePath();
			foreach (Node child in GetChildren())
				OnChildEnteredTree(child);
			return;
		}

		SetPhysicsProcess(false);
		ClientLocalLevel = this;
		var packer = BytePackerPool.Rent();
		try
		{
			packer.WriteByte((byte)PacketHeader.ObjectsRequest);
			NetworkReplicator.SendMessageToServer(this, packer);
		}
		finally
		{
			BytePackerPool.Return(packer);
		}
	}

	public override void _ExitTree()
	{
		ChildExitingTree -= OnChildExitingTree;
		if (_serverSide)
		{
			ChildEnteredTree -= OnChildEnteredTree;
			Multiplayer.PeerDisconnected -= OnPeerDisconnected;
			ClearInterest();
		}
		else
			ClearClientStreaming();
		if (ClientLocalLevel == this)
			ClientLocalLevel = null;
		All.Remove(this);
		NetworkReplicator.RemoveObject(this);
	}

	private void OnChildEnteredTree(Node node)
	{
		if (!IsRootTreeSerializable(node) || _replicatedTrees.ContainsKey(node))
			return;

		var tree = new LevelUniqueTree(this, ZCraftWorld.GenerateUniqueId());
		try
		{
			// Компоненты, включая инвентарь, получают регион до своего _Ready.
			tree.CreateServer(node, NetworkRegion.CreateVisibilityRegion());
			node.Name = tree.RootUniqueId.ToString();
			_replicatedTrees.Add(node, tree);
			_pendingRoots.Add(node);
			ZCraftWorldDebug.UniqueNodeRoots++;
		}
		catch
		{
			tree.Destroy();
			throw;
		}
	}

	private void OnChildExitingTree(Node node)
	{
		_pendingRoots.Remove(node);
		if (!_replicatedTrees.Remove(node, out var tree))
			return;

		ZCraftWorldDebug.UniqueNodeRoots--;
		if (_serverSide)
			RemoveServerRoot(node, tree);
		else
			_clientRoots.Remove(tree.RootUniqueId);
		tree.Destroy();
	}

	private enum AppearanceResult { Sent, Retry, Skip }

	private AppearanceResult SendAppearance(int peer, Node node, LevelUniqueTree tree, ulong visibility, out int size)
	{
		size = 0;
		var packer = BytePackerPool.Rent();
		try
		{
			packer.WriteByte((byte)PacketHeader.ObjectAppear);
			long sceneUid = CacheSceneFileAndGetUID(node.SceneFilePath);
			packer.WriteLong(sceneUid);
			if (sceneUid < 0)
				packer.WriteString(node.SceneFilePath);
			packer.WriteULong(tree.RootUniqueId);
			packer.WriteVarULong(visibility);

			packer.WriteBool(node is Node3D);
			if (node is Node3D body)
			{
				packer.WriteVector3(body.Position);
				packer.WriteVector3(body.Rotation);
			}
			// Зарезервированный флаг пакета появления.
			packer.WriteBool(false);

			tree.SnapshotSerialize(packer);
			// Заголовок сетевого объекта занимает не более 16 байт.
			if (packer.Length > NetworkTransport.MaxRawPacketBytes - 16)
				throw new InvalidOperationException($"Снапшот размером {packer.Length} байт превышает лимит транспорта.");

			size = packer.Length;
			return NetworkReplicator.TrySendMessageToPeer(peer, this, packer) ? AppearanceResult.Sent : AppearanceResult.Retry;
		}
		catch (Exception error)
		{
			GD.PushError($"Ошибка снапшота {node.SceneFilePath}: {error.Message}");
			return AppearanceResult.Skip;
		}
		finally
		{
			BytePackerPool.Return(packer);
		}
	}

	private bool SendRemoval(int peer, ulong rootId)
	{
		var packer = BytePackerPool.Rent();
		try
		{
			packer.WriteByte((byte)PacketHeader.ObjectRemove);
			packer.WriteULong(rootId);
			return NetworkReplicator.TrySendMessageToPeer(peer, this, packer);
		}
		finally
		{
			BytePackerPool.Return(packer);
		}
	}

	public void OnNetworkMessage(int fromPeer, BytePacker packer)
	{
		if (packer.Remaining == 0)
			return;

		var header = (PacketHeader)packer.ReadByte();
		if (_serverSide)
		{
			if (header == PacketHeader.ObjectsRequest && packer.Remaining == 0 &&
				NetworkManager.IsPeerConnected(fromPeer) && OnlinePlayerPeers.Contains(fromPeer))
				OpenInterest(fromPeer);
			else if (header == PacketHeader.AppearancesConsumed)
				ReceiveAppearanceAcknowledgements(fromPeer, packer);
			return;
		}

		if (fromPeer != NetworkManager.ServerId)
			return;
		if (header == PacketHeader.ObjectAppear)
			EnqueueClientAppearance(packer);
		else if (header == PacketHeader.ObjectRemove)
			EnqueueClientRemoval(packer.ReadULong());
	}

	private void CreateClientAppearance(ClientAppearance appearance, BytePacker packer)
	{
		long sceneUid = appearance.SceneUid;
		string scenePath = appearance.ScenePath;
		ulong rootId = appearance.RootId;
		bool spatial = packer.ReadBool();
		Vector3 position = spatial ? packer.ReadVector3() : Vector3.Zero;
		Vector3 rotation = spatial ? packer.ReadVector3() : Vector3.Zero;
		if (packer.ReadBool())
			throw new InvalidOperationException("Сервер ожидает автоматическую синхронизацию трансформа префаба.");

		PackedScene scene = scenePath != null ? GD.Load<PackedScene>(scenePath) : CacheUIDAndGetPackedScene(sceneUid);
		if (scene == null)
			throw new InvalidOperationException($"Не найден сетевой префаб {scenePath ?? sceneUid.ToString()}.");
		string clientPath = NetworkReplicator.TryGetClientScenePath(scene.ResourcePath);
		if (clientPath != null)
			scene = GD.Load<PackedScene>(clientPath) ?? throw new InvalidOperationException($"Не найден клиентский префаб {clientPath}.");

		Node node = scene.Instantiate();
		node.Name = rootId.ToString();
		if (spatial && node is Node3D body)
		{
			body.Position = position;
			body.Rotation = rotation;
		}
		if (node is RigidBody3D rigidBody)
			rigidBody.Freeze = true;

		var tree = new LevelUniqueTree(this, rootId);
		try
		{
			tree.CreateClient(node, NetworkRegion.CreateReplicaRegion(appearance.Visibility));
			tree.SnapshotDeserialize(node, packer);
			_replicatedTrees.Add(node, tree);
			_clientRoots.Add(rootId, node);
			ZCraftWorldDebug.UniqueNodeRoots++;
			AddChild(node);
		}
		catch
		{
			if (_replicatedTrees.Remove(node))
			{
				_clientRoots.Remove(rootId);
				ZCraftWorldDebug.UniqueNodeRoots--;
			}
			tree.Destroy();
			node.QueueFree();
			throw;
		}
	}

	private void ReceiveRemoval(ulong rootId)
	{
		if (!_clientRoots.TryGetValue(rootId, out Node node))
			return;

		// Освобождаем имя узла и сетевые ID до следующего пакета появления.
		RemoveChild(node);
		node.QueueFree();
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsDynamicObject(Node node) => node is RigidBody3D or CharacterBody3D;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsRootTreeSerializable(Node rootTree) => rootTree.SceneFilePath != string.Empty;

	internal void AddPlayerTracker(PlayerLevelTracker tracker) => _playerTrackers.Add(tracker);

	internal void RemovePlayerTracker(PlayerLevelTracker tracker)
	{
		_playerTrackers.Remove(tracker);
		if (_serverSide)
			CloseTrackerInterest(tracker);
	}

	public static Level FindAbove(Node node)
	{
		for (; node != null; node = node.GetParent())
			if (node is Level level)
				return level;
		return null;
	}

	public void Save()
	{
		using var file = FileAccess.Open(_savePath, FileAccess.ModeFlags.WriteRead);
	}

	public void Load()
	{
		using var file = FileAccess.Open(_savePath, FileAccess.ModeFlags.WriteRead);
	}

	public static bool IsNodeTreeQueuedForDeletion(Node node)
	{
		for (; node != null; node = node.GetParent())
			if (node.IsQueuedForDeletion())
				return true;
		return false;
	}
}
