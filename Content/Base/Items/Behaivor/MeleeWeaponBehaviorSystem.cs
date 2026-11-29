using System;
using System.Diagnostics;
using Godot;
using ZCraft.Content.Base.Items.Components;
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
    private ItemBehaviorContext _context = null;

    private double _cooldown;

    enum PacketType : byte
    {
        Attack,
        SynchronizeState,
    }

    public void OnReady(ItemBehaviorContext context)
    {
        _context = context;
        _cooldown = _context.ItemStack.GetTags().GetDouble("MeleeAttackCooldown");
        NetworkReplicator.AddObject(this, context.NetworkId);
        _interactor = NodeComposition.FindNodeInChildrenRecursive<EntityInteractor3D>(context.EntityRoot);
        if (_interactor == null)
            context.Active = false;
    }

    public void OnDestroy(ItemBehaviorContext context)
    {
        context.ItemStack.GetTags().SetDouble("MeleeAttackCooldown", _cooldown);
        _context = null;
        _behavior = null;
        _interactor = null;
        NetworkReplicator.RemoveObject(this);
    }

    public void OnInput(ItemBehaviorContext context, InputEvent @event)
    {
        if (Input.IsActionJustPressed("hands.interact"))
        {
            TryAttack();
        }
    }

    // Клиент сможет считерить!!! XDDDDDDDDDDD да и похуй!
    public bool CanAttack()
    {
        if (_cooldown >= 0)
            return false;
        
        return true;
    }

    public bool CannotAttack()
    {
        return !CanAttack();
    }

    public void TryAttack()
    {
        if (CannotAttack())
            return;
        
        ItemStack itemStack = _context.ItemStack;
        bool hasDurability = DurabilityItemComponent.Has(itemStack);
        int durability = DurabilityItemComponent.Get(itemStack);

        if (hasDurability && durability <= 0)
            return;

        BytePacker packer = BytePackerPool.Rent();
        packer.WriteByte((byte)PacketType.Attack);
        _context.Network.ClientSend(this, packer);
        BytePackerPool.Return(packer);
        TryAttackLocal();
        _cooldown = _behavior.AttackCooldownSeconds;
    }

    private void TryAttackLocal()
    {
        if (_interactor == null)
            return;
        
        ItemStack itemStack = _context.ItemStack;
        bool hasDurability = DurabilityItemComponent.Has(itemStack);
        int durability = DurabilityItemComponent.Get(itemStack);

        if (hasDurability && durability <= 0)
            return;

        GodotObject collider = _interactor.ForceGetCollider();
        if (collider == null)
        {
            return;
        }

        

        if (hasDurability && _context.IsServer)
        {
            durability--;
            DurabilityItemComponent.Set(itemStack, durability);
            BytePacker packer = BytePackerPool.Rent();
            packer.WriteByte((byte)PacketType.SynchronizeState);
            packer.WriteVarInt(durability);
            _context.Network.ServerBroadcast(this, packer);
            BytePackerPool.Return(packer);
        }

        _cooldown = _behavior.AttackCooldownSeconds;

    }

    private void SynchronizeState(BytePacker packer)
    {
        ItemStack itemStack = _context.ItemStack;
        DurabilityItemComponent.Set(itemStack, packer.ReadVarInt());
    }

    public void OnTick(ItemBehaviorContext context, double delta)
    {
        if (_cooldown > 0)
            _cooldown -= delta;
    }

    public void OnFixedTick(ItemBehaviorContext context, double delta)
    {
        
    }

    public void OnNetworkMessage(int fromPeer, BytePacker packer)
    {
        PacketType type = (PacketType)packer.ReadByte();
        switch (type)
        {
            case PacketType.Attack:
                TryAttackLocal();
                break;
            case PacketType.SynchronizeState:
                SynchronizeState(packer);
                break;
        }
    }
}
