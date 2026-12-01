using System;
using System.Collections.Generic;
using Godot;
using ZCraft.Source.Networking;
using ZCraft.Source.Serialization;
using ZCraft.Source.World.Item;

namespace ZCraft.Source.World.Container;

[GlobalClass]
public partial class InventoryComponent : Node, ILevelObject, INetworkReplicationObject
{
	[Export] protected int _initialSlotCount = 18;

	private ItemStack?[] _items = null;

	private Level _level;
	private NetworkRegion _network;
	public Level Level => _level;

	public Action AllSynchronized;
	public Action<int> SlotItemStackChanged;

	public enum PacketType : byte
	{
		RequestSync,
		ReceiveFullState,
		PlayerInput,

	}
	private HashSet<int> _listeners = new();

	#nullable enable
	protected void ServerSendToListenersAndReturnToPool(BytePacker packer)
	{
		if (_listeners.Count < 1)
		{
			_network.ServerBroadcast(this, packer);
			BytePackerPool.Return(packer);
			return;
		}

		List<int>? toRemove = null;

		foreach(int peer in _listeners)
		{
			if (!NetworkManager.IsPeerConnected(peer))
			{
				(toRemove ??= new List<int>()).Add(peer);
				continue;
			}

			NetworkReplicator.SendMessageToPeer(peer, this, packer);
		}

		if (toRemove != null)
		{
			foreach (int peer in toRemove)
				_listeners.Remove(peer);
		}

		BytePackerPool.Return(packer);
	}
	#nullable disable

	public void SendFullState(int peer)
	{
		BytePacker packer = BytePackerPool.Rent();
		packer.WriteByte((byte)PacketType.ReceiveFullState);
		NetworkSerialize(packer);
		NetworkReplicator.SendMessageToPeer(peer, this, packer);
		BytePackerPool.Return(packer);
	}

	protected void AddListenerPeer(int peer)
	{
		if (_listeners.Contains(peer))
			return;
		
		_listeners.Add(peer);
	}

	protected void RemoveListenerPeer(int peer)
	{
		_listeners.Remove(peer);
	}

	public override void _Ready()
	{
		if (NetworkManager.IsServer)
		{
			_items = new ItemStack[_initialSlotCount];
		}
	}

	protected virtual void NetworkSerialize(BytePacker packer)
	{
		packer.WriteVarInt(_items.Length);
		for (int i = 0; i < _items.Length; i++)
		{
			ItemStack.NetworkSerialize(_items[i], packer);
		}
	}

	protected virtual void NetworkDeserialize(BytePacker packer)
	{
		int itemCount = packer.ReadVarInt();
		_items = new ItemStack[_initialSlotCount];

		for (int i = 0; i < itemCount; i++)
		{
			_items[i] = ItemStack.NetworkDeserialize(packer);
			SlotItemStackChanged?.Invoke(i);
		}
	}

	public void LevelObjectCreate(Level level, NetworkId id, NetworkRegion network)
	{
		_items = new ItemStack[_initialSlotCount];
		NetworkReplicator.AddObject(this, id);
		_level = level;
		_network = network;
	}

	public void LevelObjectDestroy(Level level)
	{
		NetworkReplicator.RemoveObject(this);
		_items = null;
		_items = null;
		_level = null;
		_network = null;
	}

	#nullable enable
	public virtual bool CanInsertItem(ItemStack? stack)
	{
		return stack != null;
	}

	public ItemStack? TryAddItemWithCopy(ItemStack? itemStack)
	{
		if (itemStack == null)
			return null;
		
		if (!CanInsertItem(itemStack))
			return null;

		var copy = itemStack.Copy();
		TryAddItem(copy);
		return copy;
	}

	public void TryAddItem(ItemStack? itemStackRef)
	{
		if (itemStackRef == null)
			return;
		
		if (!CanInsertItem(itemStackRef))
			return;
		
		for (int i = 0; i < _items.Length; i++)
		{
			if (HasItemStack(i))
			{
				continue;
			}

			_items[i] = itemStackRef;
			break;
		}
	}

	public void TryRemoveItem(ItemStack? itemStackRef)
	{
		
	}

	public bool HasItemStack(int slot)
	{
		return GetItemStack(slot) != null;
	}

	public ItemStack? GetItemStack(int slot)
	{
		if (slot > _items.Length - 1)
			return null;
		return _items[slot];
	}

	public int GetSlotCount()
	{
		return _items.Length;
	}

	public bool HasFreeSlot()
	{
		for (int i = 0; i < _items.Length; i++)
		{
			if (!HasItemStack(i))
			{
				return true;
			}
		}

		return false;
	}


	#nullable disable

	public void SnapshotSave(TagCompound tagCompound) {}
	public void SnapshotLoad(TagCompound tagCompound) {}
	public void SnapshotNetworkWrite(BytePacker packer)
    {
        NetworkSerialize(packer);
    }
	public void SnapshotNetworkRead(BytePacker packer)
    {
        NetworkDeserialize(packer);
    }

	public virtual void OnNetworkMessage(int fromPeer, BytePacker packer)
	{
		PacketType packet = (PacketType)packer.ReadByte();
		OnNetworkMessage(fromPeer, packer, packet);
		switch (packet)
		{
			case PacketType.RequestSync:
				break;

			case PacketType.ReceiveFullState:
				NetworkDeserialize(packer);
				AllSynchronized?.Invoke();
				break;
		}
	}

	public virtual void OnNetworkMessage(int fromPeer, BytePacker packer, PacketType packet)
	{
		
	}
}
