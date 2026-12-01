using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using ZCraft.Source.Networking;
using ZCraft.Source.Serialization;

namespace ZCraft.Source.World;

public class NetworkRegion
{
    public NetworkRegion(List<int> peers)
    {
        _peers = peers;
    }

    public NetworkRegion() {}

    public List<int> Peers => _peers;
    private List<int> _peers;
    private readonly Dictionary<int, Viewer> _visibilityByPeer;
    private ulong _clientVisibility;
    private int _readyViewerCount;

    internal int ReadyViewerCount => _visibilityByPeer != null ? _readyViewerCount : _peers?.Count ?? 0;
    internal ulong ReadyViewerRevision { get; private set; }

    private readonly record struct Viewer(ulong Visibility, bool Ready);

    private NetworkRegion(bool server, ulong visibility)
    {
        _peers = new();
        _visibilityByPeer = server ? new() : null;
        _clientVisibility = visibility;
    }

    internal static NetworkRegion CreateVisibilityRegion() => new(true, 0);
    internal static NetworkRegion CreateReplicaRegion(ulong visibility) => new(false, visibility);
    internal bool UsesVisibility => _visibilityByPeer != null || _clientVisibility != 0;
    internal void CloseReplica() => _clientVisibility = 0;

    internal void AddViewer(int peer, ulong visibility)
    {
        if (_visibilityByPeer.TryAdd(peer, new Viewer(visibility, false)))
            _peers.Add(peer);
    }

    internal void ConfirmViewer(int peer, ulong visibility)
    {
        if (_visibilityByPeer.TryGetValue(peer, out var viewer) && viewer.Visibility == visibility && !viewer.Ready)
        {
            _visibilityByPeer[peer] = viewer with { Ready = true };
            _readyViewerCount++;
            ReadyViewerRevision++;
        }
    }

    internal void RemoveViewer(int peer)
    {
        if (_visibilityByPeer.Remove(peer, out var viewer))
        {
            _peers.Remove(peer);
            if (viewer.Ready)
                _readyViewerCount--;
        }
    }

    internal bool TryGetVisibility(int peer, out ulong visibility, bool requireReady = false)
    {
        if (_visibilityByPeer != null)
        {
            bool found = _visibilityByPeer.TryGetValue(peer, out var viewer);
            visibility = viewer.Visibility;
            return found && (!requireReady || viewer.Ready);
        }
        visibility = _clientVisibility;
        return peer == NetworkManager.ServerId && visibility != 0;
    }

    public void SetPeers(List<int> peers)
    {
        _peers = peers;
        ReadyViewerRevision++;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ClientSend(INetworkReplicationObject @object, BytePacker bytePacker, NetworkManager.NetChannel channel = NetworkManager.NetChannel.Reliable)
    {
        NetworkReplicator.SendMessageToServer(@object, bytePacker, channel);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ServerBroadcast(INetworkReplicationObject @object, BytePacker bytePacker, NetworkManager.NetChannel channel = NetworkManager.NetChannel.Reliable)
    {
        NetworkReplicator.SendMessageToPeers(Peers, @object, bytePacker, channel);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ServerBroadcastTo(int peer, INetworkReplicationObject @object, BytePacker bytePacker, NetworkManager.NetChannel channel = NetworkManager.NetChannel.Reliable)
    {
        NetworkReplicator.SendMessageToPeer(peer, @object, bytePacker, channel);
    }

}
