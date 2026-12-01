using System;
using System.Buffers;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;
using ZCraft.Source.Serialization;
using ZCraft.Source.World;

namespace ZCraft.Source.Networking;

public static class NetworkReplicator
{
    #nullable enable
    public static Dictionary<NetworkId, INetworkReplicationObject> _objectsById = new();
    public static Dictionary<INetworkReplicationObject, NetworkId> _idByObjects = new();

    public static int ActiveObjectCount => _objectsById.Count;

    public static Dictionary<string, string> _clientPackedScenes = new();
    public static HashSet<string> _packedScenes = new();

    public static void AddClientPackedScene(PackedScene serverScene, PackedScene clientScene)
    {
        AddClientPackedScene(serverScene.ResourcePath, clientScene.ResourcePath);
    }

    public static void AddClientPackedScene(string serverSceneFilePath, string clientSceneFilePath)
    {
        _clientPackedScenes[serverSceneFilePath] = clientSceneFilePath;
    }

    public static void AddPackedScene(PackedScene scene)
    {
        AddPackedScene(scene.ResourcePath);
    }

    public static void AddPackedScene(string sceneFilePath)
    {
        _packedScenes.Add(sceneFilePath);
    }

    public static bool IsPackedSceneCanBeReplicated(string sceneFilePath)
    {
        return _packedScenes.Contains(sceneFilePath);
    }

    public static void ClearRegistry()
    {
        _clientPackedScenes.Clear();
        _packedScenes.Clear();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string? TryGetClientScenePath(string serverScenePath)
    {
        if (_clientPackedScenes.TryGetValue(serverScenePath, out var scene))
        {
            return scene;
        }

        return null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static NetworkId GetObjectNetworkId(INetworkReplicationObject @object)
    {
        if (_idByObjects.TryGetValue(@object, out var netId))
        {
            return netId;
        }

        throw new ArgumentException($"INetworkReplicationObject Id was not found {@object}, use NetworkReplicator.AddObject to register with Id");
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static INetworkReplicationObject? TryGetObjectByNetworkId(NetworkId id)
    {
        if (_objectsById.TryGetValue(id, out var @object))
        {
            return @object;
        }

        return null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void AddObject(INetworkReplicationObject @object, NetworkId networkId)
    {
        _objectsById[networkId] = @object;
        _idByObjects[@object] = networkId;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void RemoveObject(INetworkReplicationObject @object)
    {
        _visibilityRegions.Remove(@object);
        if (_idByObjects.TryGetValue(@object, out var networkId))
        {
            _idByObjects.Remove(@object);
            _objectsById.Remove(networkId);
        }
    }

    private static readonly Dictionary<INetworkReplicationObject, NetworkRegion> _visibilityRegions = new();
    private static readonly Dictionary<ulong, Level> _pendingReplicas = new();

    internal static void TrackPendingReplica(ulong visibility, Level level) => _pendingReplicas.Add(visibility, level);
    internal static void UntrackPendingReplica(ulong visibility) => _pendingReplicas.Remove(visibility);

    internal static void AttachVisibility(ILevelObject levelObject, NetworkRegion region)
    {
        if (region.UsesVisibility && levelObject is INetworkReplicationObject replica)
            _visibilityRegions[replica] = region;
    }

    internal static void DetachVisibility(ILevelObject levelObject)
    {
        if (levelObject is INetworkReplicationObject replica)
            _visibilityRegions.Remove(replica);
    }

    internal static void OnObjectMessagePacket(int fromPeer, BytePacker packer, bool scoped = false, bool reliable = false)
    {
        var type = (NetworkId.TypeEnum)packer.ReadByte();
        var id = new NetworkId(type, packer.ReadVarULong());
        ulong visibility = scoped ? packer.ReadVarULong() : 0;
        int length = packer.ReadVarInt();
        if (length <= 0 || length > packer.Remaining || scoped && length != packer.Remaining)
            throw new InvalidOperationException($"Invalid payload length: {length}, remaining: {packer.Remaining}");

        if (scoped && reliable && !NetworkManager.IsServer && fromPeer == NetworkManager.ServerId &&
            _pendingReplicas.TryGetValue(visibility, out var level) &&
            level.QueuePendingReplicaMessage(visibility, id, packer.RemainingSpan))
            return;

        DeliverObjectMessage(fromPeer, id, visibility, scoped, packer);
    }

    internal static void DeliverPendingReplicaMessage(NetworkId id, ulong visibility, BytePacker packer) =>
        DeliverObjectMessage(NetworkManager.ServerId, id, visibility, scoped: true, packer);

    private static void DeliverObjectMessage(int fromPeer, NetworkId id, ulong visibility, bool scoped, BytePacker packer)
    {
        var target = TryGetObjectByNetworkId(id);
        if (target == null)
        {
#if DEBUG
            if (!scoped)
                GD.PushError($"Failed to deliver message. INetworkReplicationObject by (ID: {id}) was not found on your registry.");
#endif
            return;
        }

        if (_visibilityRegions.TryGetValue(target, out var region))
        {
            if (!scoped || !region.TryGetVisibility(fromPeer, out ulong current) || visibility != current)
                return;
        }
        else if (scoped)
            return;

        target.OnNetworkMessage(fromPeer, packer);
    }

    public static void SendMessageToServer(INetworkReplicationObject @object, BytePacker message,
        NetworkManager.NetChannel channel = NetworkManager.NetChannel.Reliable) =>
        TrySendMessageToServer(@object, message, channel);

    internal static bool TrySendMessageToServer(INetworkReplicationObject @object, BytePacker message,
        NetworkManager.NetChannel channel = NetworkManager.NetChannel.Reliable) =>
        !NetworkManager.IsServer && TryQueueMessage(NetworkManager.ServerId, @object, message, channel);

    public static void SendMessageToPeers(List<int> peers, INetworkReplicationObject @object, BytePacker message,
        NetworkManager.NetChannel channel = NetworkManager.NetChannel.Reliable)
    {
        if (!NetworkManager.IsServer)
            throw new InvalidOperationException("Only a server can send messages to peers.");
        if (peers == null || peers.Count == 0)
            return;

        if (_visibilityRegions.ContainsKey(@object))
        {
            foreach (int peer in peers)
                TryQueueMessage(peer, @object, message, channel);
            return;
        }

        var packet = BytePackerPool.Rent();
        try
        {
            SerializeMessage(@object, packet, message, 0, channel);
            foreach (int peer in peers)
                SendPacket(peer, packet, channel);
        }
        catch (Exception error)
        {
            GD.PushError($"SendMessageToPeers failed: {error.Message}");
        }
        finally
        {
            BytePackerPool.Return(packet);
        }
    }

    public static void SendMessageToPeer(int peer, INetworkReplicationObject @object, BytePacker message,
        NetworkManager.NetChannel channel = NetworkManager.NetChannel.Reliable) =>
        TrySendMessageToPeer(peer, @object, message, channel);

    internal static bool TrySendMessageToPeer(int peer, INetworkReplicationObject @object, BytePacker message,
        NetworkManager.NetChannel channel = NetworkManager.NetChannel.Reliable)
    {
        if (!NetworkManager.IsServer)
            throw new InvalidOperationException("Only a server can send messages to peers.");
        return TryQueueMessage(peer, @object, message, channel);
    }

    private static bool TryQueueMessage(int peer, INetworkReplicationObject @object, BytePacker message,
        NetworkManager.NetChannel channel)
    {
        ulong visibility = 0;
        if (_visibilityRegions.TryGetValue(@object, out var region) &&
            !region.TryGetVisibility(peer, out visibility, requireReady: NetworkManager.IsServer &&
                NetworkManager.NetChannelToMultiplayerTransferMode(channel) != MultiplayerPeer.TransferModeEnum.Reliable))
            return false;

        var packet = BytePackerPool.Rent();
        try
        {
            SerializeMessage(@object, packet, message, visibility, channel);
            SendPacket(peer, packet, channel);
            return true;
        }
        catch (Exception error)
        {
            GD.PushError($"SendMessageToPeer({peer}) failed: {error.Message}");
            return false;
        }
        finally
        {
            BytePackerPool.Return(packet);
        }
    }

    private static void SendPacket(int peer, BytePacker packet, NetworkManager.NetChannel channel)
    {
        NetworkManager.Instance.SendPacketToPeer(peer, packet.WrittenSpan,
            NetworkManager.NetChannelToMultiplayerTransferMode(channel), (int)channel);
    }

    private static void SerializeMessage(INetworkReplicationObject @object, BytePacker packet, BytePacker message,
        ulong visibility, NetworkManager.NetChannel channel)
    {
        NetworkId id = GetObjectNetworkId(@object);
        var header = NetworkManager.PacketHeader.NetworkObjectMessage;
        if (visibility != 0)
            header = NetworkManager.NetChannelToMultiplayerTransferMode(channel) == MultiplayerPeer.TransferModeEnum.Reliable
                ? NetworkManager.PacketHeader.ScopedReliableNetworkObjectMessage
                : NetworkManager.PacketHeader.ScopedNetworkObjectMessage;
        packet.WriteByte((byte)header);
        packet.WriteByte((byte)id.Type);
        packet.WriteVarULong(id.Value);
        if (visibility != 0)
            packet.WriteVarULong(visibility);
        packet.WriteVarInt(message.Length);
        packet.WriteBytes(message.WrittenSpan);
    }
}
