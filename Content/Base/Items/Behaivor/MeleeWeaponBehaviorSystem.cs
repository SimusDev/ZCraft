using System;
using System.Diagnostics;
using Godot;
using ZCraft.Content.Base.Items.Components;
using ZCraft.Content.Base.Items.Events;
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

    private DamageContext _damage;

    enum PacketType : byte
    {
        Attack,
        SynchronizeState,
        BroadcastEvent,
    }

    public void OnReady(ItemBehaviorContext context, NetworkId networkId)
    {
        _context = context;
        _cooldown = _context.ItemStack.GetTags().GetDouble("MeleeAttackCooldown");
        _damage = new(context.EntityRoot);
        _damage.WithItemStack(context.ItemStack);
        NetworkReplicator.AddObject(this, networkId);
        _interactor = NodeComposition.FindNodeInChildrenRecursive<EntityInteractor3D>(context.EntityRoot);
        if (_interactor == null)
            context.Active = false;
    }

    public void OnDestroy(ItemBehaviorContext context, NetworkId networkId)
    {
        context.ItemStack.GetTags().SetDouble("MeleeAttackCooldown", _cooldown);
        _context = null;
        _behavior = null;
        _interactor = null;
        _damage = null;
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
        return _cooldown <= 0;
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
        
        BroadCastEvent();

        if (_context.IsServer)
        {
            BytePacker packerE = BytePackerPool.Rent();
            packerE.WriteByte((byte)PacketType.BroadcastEvent);
            _context.Network.ServerBroadcast(this, packerE);
            BytePackerPool.Return(packerE);
        }

        GodotObject collider = _interactor.ForceGetCollider();

        if (collider == null) {return;}

        if (collider is IDamageReceiver damageReceiver)
        {
            _damage.SetPoints(_behavior.Damage);
            _damage.SetCollisionPoint(_interactor.GetCollisionPoint());
            _damage.WithItemStack(_context.ItemStack);
            damageReceiver.ApplyDamage(_damage);
        }

        if (hasDurability && _context.IsServer)
        {
            durability--;
            DurabilityItemComponent.Set(itemStack, durability);
            BytePacker packer = BytePackerPool.Rent();
            packer.WriteByte((byte)PacketType.SynchronizeState);
            packer.WriteVarInt(durability);
            _context.Network.ServerBroadcastTo(_context.NetworkAuthority, this, packer);
            BytePackerPool.Return(packer);
        }

        _cooldown = _behavior.AttackCooldownSeconds;
    }

    private void BroadCastEvent()
    {
        BaseEvents.OnMeleeWeaponAttackEvent?.Invoke(new MeleeWeaponAttackEvent(_context.EntityRoot, _context.ItemHolder));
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
            case PacketType.BroadcastEvent:
                BroadCastEvent();
                break;
        }
    }
}
