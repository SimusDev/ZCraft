using System;
using System.Collections.Generic;
using Godot;
using ZCraft.Source.Content;
using ZCraft.Source.Networking;
using ZCraft.Source.Serialization;
using ZCraft.Source.World;
using ZCraft.Source.World.Item;

namespace ZCraft.Source.Entity;

[GlobalClass]
public sealed partial class ItemHolderComponent : Node, INetworkReplicationObject, ILevelObject, ITickable, IFixedTickable
{
    [Export] public Node EntityRoot;

    public event Action<ItemStack> ItemStackChanged;

    [Export] private string _initialItemName;

    private ItemStack _itemStackRef = null;
    private NetworkRegion _net;
    private List<IItemBehaviorSystem> _behaviorSystems = new();
    private List<ItemBehaviorContext> _behaviorSystemsContext = new();
    private Level _level;

    private enum PacketHeader
    {
        ReceiveState
    }

    #nullable enable
    public ItemStack? GetItemStackRef() => _itemStackRef;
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

    #nullable enable
    public void SetItemStack(ItemStack? stack)
    {
        if (!NetworkManager.IsServer)
            return;

        if (!IsNodeReady())
        {
            _itemStackRef = stack;
            return;
        }
        
        if (_itemStackRef == stack)
            return;

        _itemStackRef = stack;
        
        TryCleanUpSystems();

        if (_itemStackRef != null)
        {
            Item item =_itemStackRef.ResolveItem();
            if (item.Behaviors != null)
            {
                foreach(ItemBehavior behavior in item.Behaviors)
                {
                    IItemBehaviorSystem system = behavior.Build();
                    if (system != null)
                    {
                        ItemBehaviorContext context = new(this, _itemStackRef, _level, new(), _net);
                        _behaviorSystems.Add(system);
                        _behaviorSystemsContext.Add(context);
                        system.OnReady(context);
                    }
                }
            }
        }

        ItemStackChanged?.Invoke(_itemStackRef);

        BytePacker packer = BytePackerPool.Rent();
        packer.WriteByte((byte)PacketHeader.ReceiveState);
        SerializeFullState(packer);
        _net.ServerBroadcast(this, packer);
    }

    #nullable disable

    #nullable enable
    private void SetItemStackClient(ItemStack? stack)
    {
        ItemStackChanged?.Invoke(_itemStackRef);
    }
    #nullable disable



    private void TryCleanUpSystems()
    {
        for(int i = 0; i < _behaviorSystems.Count; i++)
        {
            _behaviorSystems[i].OnDestroy(_behaviorSystemsContext[i]);
        }

        _behaviorSystems.Clear();
        _behaviorSystemsContext.Clear();
    }

    private void ServerReady()
    {
        SetProcessInput(false);

        Item item = Registry.Items.GetByName(_initialItemName);
        ItemStack itemStack = new ItemStack(item);
        SetItemStack(itemStack);
    }

    private void ClientReady()
    {
        SetProcessInput(IsMultiplayerAuthority());
    }

    private void SerializeFullState(BytePacker packer)
    {
        ItemStack.NetworkSerialize(_itemStackRef, packer);
        packer.WriteVarInt(_behaviorSystemsContext.Count);

        for (int i = 0; i < _behaviorSystemsContext.Count; i++)
        {
            packer.WriteNetworkId(_behaviorSystemsContext[i].NetworkId);
        }
    }

    private void DeserializeFullState(BytePacker packer)
    {
        _itemStackRef = ItemStack.NetworkDeserialize(packer);
        
        int systemCount = packer.ReadVarInt();

        TryCleanUpSystems();
        
        if (_itemStackRef != null)
        {
            Item item =_itemStackRef.ResolveItem();

            if (item.Behaviors != null)
            {
                foreach(ItemBehavior behavior in item.Behaviors)
                {
                    IItemBehaviorSystem system = behavior.Build();
                    if (system != null)
                    {
                        NetworkId netId = packer.ReadNetworkId();
                        ItemBehaviorContext context = new(this, _itemStackRef, _level, netId, _net);
                        _behaviorSystems.Add(system);
                        _behaviorSystemsContext.Add(context);
                        system.OnReady(context);
                    }
                }
            }
        }
    }

    public override void _EnterTree()
    {
        Ticker.Registry.Add(this);
        Ticker.FixedRegistry.Add(this);
    }

    public override void _ExitTree()
    {
        Ticker.Registry.Remove(this);
        Ticker.FixedRegistry.Remove(this);
    }

    public override void _Input(InputEvent @event)
    {
        for (int i = 0; i < _behaviorSystems.Count; i++)
        {
            ItemBehaviorContext context = _behaviorSystemsContext[i];
            if (context.Active)
                _behaviorSystems[i].OnInput(context, @event);
        }
    }

    public void OnTick(double delta)
    {
        for (int i = 0; i < _behaviorSystems.Count; i++)
        {
            ItemBehaviorContext context = _behaviorSystemsContext[i];
            if (context.Active)
                _behaviorSystems[i].OnTick(context, delta);
        }
    }

    public void OnFixedTick(double delta)
    {
        for (int i = 0; i < _behaviorSystems.Count; i++)
        {
            ItemBehaviorContext context = _behaviorSystemsContext[i];
            if (context.Active)
                _behaviorSystems[i].OnFixedTick(context, delta);
        }
    }

    public void LevelObjectCreate(Level level, NetworkId id, NetworkRegion network)
    {
        _net = network;
        _level = level;
        NetworkReplicator.AddObject(this, id);
    }

    public void LevelObjectDestroy(Level level)
    {
        _net = null;
        _itemStackRef = null;
        TryCleanUpSystems();
        NetworkReplicator.RemoveObject(this);
    }

    public void OnNetworkMessage(int fromPeer, BytePacker packer)
    {
        PacketHeader packet = (PacketHeader)packer.ReadByte();
        switch(packet)
        {
            case PacketHeader.ReceiveState:
                DeserializeFullState(packer);
                SetItemStackClient(_itemStackRef);
                break;
        }
    }

    public void SnapshotLoad(TagCompound tagCompound)
    {
        
    }

    public void SnapshotNetworkRead(BytePacker packer)
    {
        DeserializeFullState(packer);
    }

    public void SnapshotNetworkWrite(BytePacker packer)
    {
        SerializeFullState(packer);
    }

    public void SnapshotSave(TagCompound tagCompound)
    {
        
    }


}
