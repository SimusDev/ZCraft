using System;
using System.Collections.Generic;
using Godot;
using ZCraft.Content.Base.Items.Components;
using ZCraft.Source;
using ZCraft.Source.Entity;
using ZCraft.Source.Networking;
using ZCraft.Source.Serialization;
using ZCraft.Source.World;
using ZCraft.Source.World.Interaction;
using ZCraft.Source.World.Item;

namespace ZCraft.Content.Base.Source.Environment;

[GlobalClass]
public partial class MineableAreaComponent : Area3D, IDamageReceiver, ILevelObject
{
    [Export] private float _health = 1000;
    [Export] public Godot.Collections.Array<MineableAreaLoot> Loot = new();

    public Action<DamageContext> ClientImpact;

    public Level Level;

    public override void _Ready()
    {
        Priority = 2;
        Monitoring = false;
        Monitorable = true;
        SetCollisionMaskValue((int)WorldPhysicsCollisions.Layers.Interaction, true);
        SetCollisionLayerValue((int)WorldPhysicsCollisions.Layers.Interaction, true);
    }

    public void SetHealth(float points)
    {
        _health = points;
    }

    public float GetHealth() => _health;

    public void ApplyDamage(DamageContext context)
    {
        if (!context.IsServer)
        {
            ClientImpact?.Invoke(context);
            return;
        }

        SetHealth(_health - context.Points);
        
        if (context.ItemStack == null)
        {
            return;
        }

        ItemStack stack = context.ItemStack;
        Item item = stack.ResolveItem();

        var comps = item.GetComponents<MineableMinerItemComponent>();
        float? multiplier = null;

        if (comps != null)
        {
            foreach(MineableMinerItemComponent comp in comps)
            {
                multiplier += comp.LootMultiplier;
            }
        }

        if (multiplier == null)
            multiplier = 1;
        
        MineableAreaLoot picked = Loot.PickRandom();
        if (picked == null)
            return;
        
        ItemStack drop = new ItemStack(picked.ItemId);
        var dropped = ItemStack.DropAtGlobalPosition(drop, Level, GlobalPosition);
        dropped.Position = new Vector3(dropped.Position.X, dropped.Position.Y + 1, dropped.Position.Z);
    }

    public override void _EnterTree()
    {
        
    }

    public override void _ExitTree()
    {
        
    }

    public void LevelObjectCreate(Level level, NetworkId id, NetworkRegion network)
    {
        Level = level;
    }

    public void LevelObjectDestroy(Level level)
    {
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
}
