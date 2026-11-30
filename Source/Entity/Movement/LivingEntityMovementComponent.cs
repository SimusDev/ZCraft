using System;
using Godot;
using ZCraft.Source.Networking;
using ZCraft.Source.Serialization;
using ZCraft.Source.World;

namespace ZCraft.Source.Entity.Movement;

[GlobalClass]
public partial class LivingEntityMovementComponent : Node, ILevelObject, INetworkReplicationObject
{
    [Export] private CharacterBody3D _body;

    private NetworkRegion _network;

    public override void _EnterTree()
    {
        
    }

    public override void _ExitTree()
    {
        
    }

    public override void _Ready()
    {
        if (NetworkManager.IsServer)
        {
            SetProcessInput(false);
        }
        
        else
        {
            bool isAuth = IsMultiplayerAuthority();
            SetProcessInput(isAuth);
        }
    }

    public override void _Input(InputEvent @event)
    {
        
    }

    public void Jump()
    {
        
    }

    public void LevelObjectCreate(Level level, NetworkId id, NetworkRegion network)
    {
        _network = network;
    }

    public void LevelObjectDestroy(Level level)
    {
        _network = null;
    }

    public void SnapshotNetworkWrite(BytePacker packer)
    {
        
    }

    public void SnapshotNetworkRead(BytePacker packer)
    {
        
    }

    public void SnapshotSave(TagCompound tagCompound)
    {
        
    }

    public void SnapshotLoad(TagCompound tagCompound)
    {
        
    }

    public void OnNetworkMessage(int fromPeer, BytePacker packer)
    {
        
    }
}
