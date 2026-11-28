using System;
using Godot;
using ZCraft.Source;
using ZCraft.Source.Networking;
using ZCraft.Source.Serialization;
using ZCraft.Source.World.Interaction;
using ZCraft.Source.World.Item;

namespace ZCraft.Content.Base.Items.Behaivor;

public sealed class MeleeWeaponBehaviorSystem : IItemBehaviorSystem, INetworkReplicationObject
{
    public MeleeWeaponBehaviorSystem(MeleeWeaponBehavior behavior)
    {
        _behavior = behavior;
    }

    private MeleeWeaponBehavior _behavior;
    private EntityInteractor3D _interactor = null; 
    public void OnReady(ItemBehaviorContext context)
    {
        NetworkReplicator.AddObject(this, context.NetworkId);
        _interactor = NodeComposition.FindNodeInChildrenRecursive<EntityInteractor3D>(context.EntityRoot);
    }

    public void OnDestroy(ItemBehaviorContext context)
    {
        _interactor = null;
        NetworkReplicator.RemoveObject(this);
    }

    public void OnInput(ItemBehaviorContext context, InputEvent @event)
    {
        if (Input.IsActionJustPressed("hands.interact"))
        {
            
        }
    }

    public void OnTick(ItemBehaviorContext context, double delta)
    {
        
    }

    public void OnFixedTick(ItemBehaviorContext context, double delta)
    {
        
    }

    public void OnNetworkMessage(int fromPeer, BytePacker packer)
    {
        
    }
}
