using System;
using System.Collections.Generic;
using Godot;
using ZCraft.Source.Content;
using ZCraft.Source.Networking;
using ZCraft.Source.Serialization;
using ZCraft.Source.World;
using ZCraft.Source.World.Container;
using ZCraft.Source.World.Item;

namespace ZCraft.Source.Entity;

[GlobalClass]
public sealed partial class ItemHolderComponent : Node, INetworkReplicationObject, ILevelObject, ITickable, IFixedTickable
{
    [Export] public Node EntityRoot;
    [Export] public InventoryComponent Inventory;
    [Export] public string EmptyHolderItem;

    public Action<int, InventoryComponent> HeldItemUpdated;

    private NetworkRegion _net;
    private List<IItemBehaviorSystem> _behaviorSystems = new();
    private List<NetworkId> _behaviorSystemsNetworks = new();
    private Level _level;
    private ItemBehaviorContext _context;
    private int _currentSlotId = 0;

    private enum PacketHeader
    {
        ReceiveState
    }

    #nullable enable
    public int GetHeldSlotId() => _currentSlotId;
    public ItemStack? GetHeldItemStack()
    {
        return Inventory.GetItemStack(_currentSlotId);
    }

    private void TryCleanUpBehaviors()
    {
        for (int i = 0; i < _behaviorSystems.Count; i++)
        {
            _behaviorSystems[i].OnDestroy(_context, _behaviorSystemsNetworks[i]);
        }

        _behaviorSystems.Clear();
        _behaviorSystemsNetworks.Clear();
    }

    public void SwitchToSlot(int slot)
    {
        if (!NetworkManager.IsServer)
            return;

        TryCleanUpBehaviors();

        SwitchSlotLocally(slot);

        ItemStack? itemStack = Inventory.GetItemStack(slot);

        if (itemStack != null)
        {
            Item item = itemStack.ResolveItem();
            if (item.Behaviors != null)
            {
                foreach(ItemBehavior behavior in item.Behaviors)
                {
                    IItemBehaviorSystem system = behavior.Build();
                    if (system == null)
                        continue;
                    
                    NetworkId id = new();
                    _behaviorSystems.Add(system);
                    _behaviorSystemsNetworks.Add(id);
                    system.OnReady(_context, id);
                }
            }
        }


        BytePacker packer = BytePackerPool.Rent();
        packer.WriteByte((byte)PacketHeader.ReceiveState);
        SerializeFullState(packer);
        _net.ServerBroadcast(this, packer);
        BytePackerPool.Return(packer);
    }

    private void SwitchSlotClientFromServer(BytePacker packer)
    {
        TryCleanUpBehaviors();
        _currentSlotId = packer.ReadVarInt();
        int behaviorSystemsCount = packer.ReadVarInt();

        SwitchSlotLocally(_currentSlotId);

        ItemStack? itemStack = GetHeldItemStack();

        if (itemStack != null)
        {
            Item item = itemStack.ResolveItem();

            for (int i = 0; i < behaviorSystemsCount; i++)
            {
                NetworkId netId = packer.ReadNetworkId();
                IItemBehaviorSystem system = item.Behaviors[i].Build();
                _behaviorSystems.Add(system);
                _behaviorSystemsNetworks.Add(netId);
                system.OnReady(_context, netId);
            }
        }

    }

    private void SwitchSlotLocally(int slot)
    {
        _currentSlotId = slot;
        HeldItemUpdated?.Invoke(slot, Inventory);
    }

    private void SerializeFullState(BytePacker packer)
    {
        packer.WriteVarInt(_currentSlotId);
        packer.WriteVarInt(_behaviorSystems.Count);
        for (int i = 0; i < _behaviorSystems.Count; i++)
        {
            packer.WriteNetworkId(_behaviorSystemsNetworks[i]);
        }
    }

    private void DeserializeFullState(BytePacker packer)
    {
        SwitchSlotClientFromServer(packer);
    }

    #nullable disable


    public override void _Ready()
    {
        if (NetworkManager.IsServer)
        {
            ServerReady();
        }

        else
        {
            ClientReady();
        }
    }

    private void ServerReady()
    {
        SetProcessInput(false);
        SwitchToSlot(_currentSlotId);
    }

    private void ClientReady()
    {
        SetProcessInput(IsMultiplayerAuthority());
    }

    public override void _EnterTree()
    {
        Inventory.SlotItemStackChanged += OnSlotItemStackChanged;
        Ticker.Registry.Add(this);
        Ticker.FixedRegistry.Add(this);
    }

    public override void _ExitTree()
    {
        Inventory.SlotItemStackChanged -= OnSlotItemStackChanged;
        Ticker.Registry.Remove(this);
        Ticker.FixedRegistry.Remove(this);
    }

    private void OnSlotItemStackChanged(int slot)
    {
        if (!NetworkManager.IsServer)
            return;
        
        SwitchToSlot(slot);
    }

    public override void _Input(InputEvent @event)
    {
        for (int i = 0; i < _behaviorSystems.Count; i++)
        {
            _behaviorSystems[i].OnInput(_context, @event);
        }
    }

    public void OnTick(double delta)
    {
        for (int i = 0; i < _behaviorSystems.Count; i++)
        {
            _behaviorSystems[i].OnTick(_context, delta);
        }
    }

    public void OnFixedTick(double delta)
    {
        for (int i = 0; i < _behaviorSystems.Count; i++)
        {
            _behaviorSystems[i].OnFixedTick(_context, delta);
        }
    }

    public void LevelObjectCreate(Level level, NetworkId id, NetworkRegion network)
    {
        _context = new ItemBehaviorContext(this, level, network);
        _net = network;
        _level = level;
        NetworkReplicator.AddObject(this, id);
    }

    public void LevelObjectDestroy(Level level)
    {
        _context = null;
        _net = null;
        _level = null;
        NetworkReplicator.RemoveObject(this);
    }

    public void OnNetworkMessage(int fromPeer, BytePacker packer)
    {
        PacketHeader packet = (PacketHeader)packer.ReadByte();
        switch(packet)
        {
            case PacketHeader.ReceiveState:
                DeserializeFullState(packer);
                break;
        }
    }

    public void SnapshotSave(TagCompound tagCompound)
    {
        
    }
    public void SnapshotLoad(TagCompound tagCompound)
    {
        
    }

    public void SnapshotNetworkWrite(BytePacker packer)
    {
        SerializeFullState(packer);
    }

    public void SnapshotNetworkRead(BytePacker packer)
    {
        DeserializeFullState(packer);
    }




}
