using System;
using Godot;
using ZCraft.Source.Networking;
using ZCraft.Source.Serialization;
using ZCraft.Source.World;

namespace ZCraft.Source.Entity;

[GlobalClass]
public partial class LivingEntityAttributes : Node, ILevelObject, INetworkReplicationObject, ITickable
{
    [Export] public bool _ticking = true;
    [Export] private float _health = 100;
    [Export] private float _hunger = 100;
    [Export] private float _thirst = 100;

    private float _maxHealth = 0;
    private float _maxHunger = 0;
    private float _maxThirst = 0;

    public float GetMaxHealth() => _maxHealth;
    public float GetMaxHunger() => _maxHunger;
    public float GetMaxThirst() => _maxThirst;

    public const float ConsumePoints = 0.0005f;
    [Export] public float HungerConsumeMultiplier = 1.0f;
    [Export] public float ThirstConsumeMultiplier = 2.0f;
    [Export] public float DamageWhenExhausted = 5f;
    [Export] public float ExhaustedCooldown = 5;

    private bool _isDied = false;
    private NetworkRegion _network;

    private double _exhaustedTime = 0;
    private double _consumablesTickTime = 0;

    public Action OnHealthChanged;
    public Action OnHungerChanged;
    public Action OnThirstChanged;
    public Action OnDied;
    public Action OnAlived;

    private enum PacketType : byte
    {
        SyncState,
    }

    public bool IsDead() => _isDied;
    public bool IsAlive() => !_isDied;

    public bool IsExhausted() => _hunger <= 0 || _thirst <= 0;

    public LivingEntityAttributes SetHealth(float points)
    {
        _health = points;
        OnHealthChanged?.Invoke();

        if (_isDied)
        {
            if (_health > 0)
            {
                _isDied = false;
                OnAlived?.Invoke();
            }
        }

        else
        {
            if (_health <= 0)
            {
                _isDied = true;
                OnDied?.Invoke();
            }
        }

        BroadcastState();
        return this;
    }

    public float GetHealth() => _health;

    public LivingEntityAttributes SetHunger(float points)
    {
        _hunger = points;
        OnHungerChanged?.Invoke();
        BroadcastState();
        return this;
    }
    
    public float GetHunger() => _hunger;

    public LivingEntityAttributes SetThirst(float points)
    {
        _thirst = points;
        OnThirstChanged?.Invoke();
        BroadcastState();
        return this;
    }

    public void OnNetworkMessage(int fromPeer, BytePacker packer)
    {
        PacketType packet = (PacketType)packer.ReadByte();
        switch(packet)
        {
            case PacketType.SyncState:
                NetworkDeserialize(packer);
                break;
        }
    }
    
    public float GetThirst() => _thirst;

    public void OnTick(double delta)
    {
        if (_isDied)
            return;
        
        if (_exhaustedTime > 0)
            _exhaustedTime -= delta;
        
        OnConsumablesTick(delta);

        if (!IsExhausted())
            return;
        
        TryTakeDamageServer();
    }

    private void OnConsumablesTick(double delta)
    {
        _hunger -= ConsumePoints * HungerConsumeMultiplier;
        _thirst -= ConsumePoints * ThirstConsumeMultiplier;

        _consumablesTickTime += delta;
        if (_consumablesTickTime >= 2)
        {
            _consumablesTickTime = 0;
            BroadcastState();
        }
    }

    private void TryTakeDamageServer()
    {
        if (_exhaustedTime <= 0)
        {
            _exhaustedTime = ExhaustedCooldown;
            SetHealth(_health - DamageWhenExhausted);
        }
    }

    private void BroadcastState()
    {
        if (!NetworkManager.IsServer)
            return;
        
        BytePacker packer = BytePackerPool.Rent();
        packer.WriteByte((byte)PacketType.SyncState);
        NetworkSerialize(packer);
        _network.ServerBroadcast(this, packer);
        BytePackerPool.Return(packer);
    }

    public void NetworkSerialize(BytePacker packer)
    {
        packer.WriteFloat(_health);
        packer.WriteFloat(_hunger);
        packer.WriteFloat(_thirst);
    }

    public void NetworkDeserialize(BytePacker packer)
    {
        SetHealth(packer.ReadFloat());
        SetHunger(packer.ReadFloat());
        SetThirst(packer.ReadFloat());
    }

    public override void _Ready()
    {
        if (!NetworkManager.IsServer)
            return;
        
        _maxHealth = GetHealth();
        _maxHunger = GetHunger();
        _maxThirst = GetThirst();
    }

    public override void _EnterTree()
    {
        if (_ticking && NetworkManager.IsServer)
            Ticker.Registry.Add(this);

    }

    public override void _ExitTree()
    {
        if (_ticking && NetworkManager.IsServer)
            Ticker.Registry.Remove(this);
    }

    public void LevelObjectCreate(Level level, NetworkId id, NetworkRegion network)
    {
        NetworkReplicator.AddObject(this, id);
        _network = network;
    }

    public void LevelObjectDestroy(Level level)
    {
        NetworkReplicator.RemoveObject(this);
        _network = null;
    }

    public void SnapshotLoad(TagCompound tagCompound)
    {
        
    }

    public void SnapshotNetworkRead(BytePacker packer)
    {
        _maxHealth = packer.ReadFloat();
        _maxHunger = packer.ReadFloat();
        _maxThirst = packer.ReadFloat();
        NetworkDeserialize(packer);
    }

    public void SnapshotNetworkWrite(BytePacker packer)
    {

        packer.WriteFloat(_maxHealth);
        packer.WriteFloat(_maxHunger);
        packer.WriteFloat(_maxThirst);
        NetworkSerialize(packer);
    }

    public void SnapshotSave(TagCompound tagCompound)
    {
    }


}
