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
public partial class MineableAreaComponent : Area3D, IDamageReceiver, ILevelObject, INetworkReplicationObject
{
    [Export] private float _health = 1000;
    [Export] public Godot.Collections.Array<MineableAreaLoot> Loot = new();

    public Action<Vector3> ClientImpact;

    public Level Level;

    private NetworkRegion _net;

    enum PacketType : byte
    {
        ClientImpact
    }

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
            return;
        }

        SetHealth(_health - context.Points);

        BytePacker packer = BytePackerPool.Rent();
        packer.WriteByte((byte)PacketType.ClientImpact);
        packer.WriteVector3(context.CollisionPoint);
        _net.ServerBroadcast(this, packer);
        BytePackerPool.Return(packer);
        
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

    public void OnNetworkMessage(int fromPeer, BytePacker packer)
    {
        PacketType type = (PacketType)packer.ReadByte();
        switch (type)
        {
            case PacketType.ClientImpact:
                Vector3 collisionPoint = packer.ReadVector3();
                ClientImpact?.Invoke(collisionPoint);
                break;
        }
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
        _net = network;
        NetworkReplicator.AddObject(this, id);
    }

    public void LevelObjectDestroy(Level level)
    {
        _net = null;
        NetworkReplicator.RemoveObject(this);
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
