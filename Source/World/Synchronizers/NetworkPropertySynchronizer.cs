using System;
using Godot;
using ZCraft.Source.Entity;
using ZCraft.Source.Networking;
using ZCraft.Source.Serialization;

namespace ZCraft.Source.World.Synchronizers;

public partial class NetworkPropertySynchronizer : Node, ILevelObject, ITickable, INetworkReplicationObject
{
    [Export] private bool _ticking = true;
    [Export] private bool _serverAuthority = false;
    [Export] private double _tickRate = 0.0;

    private double _tickTime = 0;

    private NetworkRegion _net;

    private enum PacketType : byte
    {
        ReceiveSnapshotFromClient,
        ReceiveSnapshotFromServer,
    }

    public void OnTick(double delta)
    {
        bool isAuth = GetMultiplayerAuthority() == Multiplayer.GetUniqueId();

        if (!isAuth)
        {
            InterpolateProperties(delta);
            return;
        }

        _tickTime += delta;

        if (_tickTime >= 1.0 / _tickRate)
        {
            _tickTime = 0;

            BytePacker packer = BytePackerPool.Rent();

            if (NetworkManager.IsServer)
            {
                packer.WriteByte((byte)PacketType.ReceiveSnapshotFromServer);
                packer.WriteInt(NetworkManager.ServerId);
                SerializeProperties(packer);
                _net.ServerBroadcast(this, packer, NetworkManager.NetChannel.Unreliable);
            }
            else
            {
                packer.WriteByte((byte)PacketType.ReceiveSnapshotFromClient);
                SerializeProperties(packer);
                _net.ClientSend(this, packer, NetworkManager.NetChannel.Unreliable);
            }

            BytePackerPool.Return(packer);
        }
    }

    public override void _EnterTree()
    {
        if (_tickRate <= 0)
            _tickRate = 32;
        
        if (_serverAuthority)
            SetMultiplayerAuthority(NetworkManager.ServerId, false);
        
        if (_ticking)
            Ticker.Registry.Add(this);
    }

    public override void _ExitTree()
    {
        if (_ticking)
            Ticker.Registry.Remove(this);
    }

    public void LevelObjectCreate(Level level, NetworkId id, NetworkRegion network)
    {
        _net = network;
        NetworkReplicator.AddObject(this, id);
    }

    public void LevelObjectDestroy(Level level)
    {
        _net = null;
        NetworkReplicator.RemoveObject(this);
    }

    public void SnapshotSave(TagCompound tagCompound) {}
    public void SnapshotLoad(TagCompound tagCompound) {}

    public void SnapshotNetworkRead(BytePacker packer)
    {
        if (!_ticking)
        {
            DeserializeProperties(packer);
        }
    }

    public void SnapshotNetworkWrite(BytePacker packer)
    {
        if (!_ticking)
        {
            SerializeProperties(packer);
        }
    }

    protected virtual void SerializeProperties(BytePacker packer) {}
    protected virtual void DeserializeProperties(BytePacker packer) {}
    protected virtual void InterpolateProperties(double delta) {}


    public void OnNetworkMessage(int fromPeer, BytePacker packer)
    {
        PacketType packet = (PacketType)packer.ReadByte();

        if (packet == PacketType.ReceiveSnapshotFromClient)
        {
            DeserializeProperties(packer);

            if (NetworkManager.IsServer)
            {
                if (fromPeer != GetMultiplayerAuthority())
                    return;
                
                packer.Reset();
                packer.WriteByte((byte)PacketType.ReceiveSnapshotFromServer);
                packer.WriteInt(fromPeer);
                SerializeProperties(packer);
                _net.ServerBroadcast(this, packer, NetworkManager.NetChannel.Unreliable);
            }
        }

        else if(packet == PacketType.ReceiveSnapshotFromServer)
        {
            int auth = packer.ReadInt();
            if (auth == GetMultiplayerAuthority() && !_serverAuthority)
                return;
            
            DeserializeProperties(packer);
        }
    }
}
