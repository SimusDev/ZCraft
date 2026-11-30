using Godot;
using System;
using ZCraft.Content.Base.Items.Components;
using ZCraft.Source.Networking;
using ZCraft.Source.World.Item;

namespace ZCraft.Source.Content.Military.Behaviors;

public partial class FirearmWeaponSystem : IItemBehaviorSystem
{ //blya*t
    private FirearmWeaponBehavior _firearmWeaponBehavior;
    private double _fireCooldown = 0.0f;
    
    public FirearmWeaponSystem(FirearmWeaponBehavior firearmWeaponBehavior)
    {
        _firearmWeaponBehavior = firearmWeaponBehavior;
    }

    public void OnReady(ItemBehaviorContext context, NetworkId networkId)
    {
    }
    public void OnDestroy(ItemBehaviorContext context, NetworkId networkId)
    {
    }

    public void OnFixedTick(ItemBehaviorContext context, double delta)
    {
    }

    public void OnInput(ItemBehaviorContext context, InputEvent @event)
    {
        if (Input.IsActionPressed("military.fire"))
        {
            if (_fireCooldown > 0.0f) return;
            
            _fireCooldown = _firearmWeaponBehavior.FireRate;
            MilitaryEvents.GunFireEvent?.Invoke(new(_firearmWeaponBehavior, context.EntityRoot, context.Level));
        }
    }

    public void OnTick(ItemBehaviorContext context, double delta)
    {
        if (_fireCooldown > 0.0f) _fireCooldown -= delta;
        if (context.IsServer)
        {
            
        }
        else
        {
            
        }
    }
}
