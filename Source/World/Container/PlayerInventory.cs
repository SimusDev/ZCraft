using System;
using System.Collections.Generic;
using Godot;
using ZCraft.Content.Base.Interface.Inventory;
using ZCraft.Source.Entity;
using ZCraft.Source.Networking;
using ZCraft.Source.Serialization;
using ZCraft.Source.World.Item;

namespace ZCraft.Source.World.Container;

[GlobalClass]
public partial class PlayerInventory : InventoryComponent
{
	[Export] private ItemHolderComponent _itemHolder;
	[Export] private Godot.Collections.Dictionary<string, int> _initialItems = new();

	public static Dictionary<Key, int> InputKeys = new()
	{
		{Key.Key1, 0},
		{Key.Key2, 1},
		{Key.Key3, 2},
		{Key.Key4, 3},
		{Key.Key5, 4},
		{Key.Key6, 5},
	};

	public const int MaxHotbarSlots = 6;

	public override void _EnterTree()
	{
		base._EnterTree();
	}

	public override void _ExitTree()
	{
		base._ExitTree();
	}

	public override void _Ready()
	{
		base._Ready();

		if (NetworkManager.IsServer)
		{
			foreach(var kvp in _initialItems)
			{
				ItemStack stack = new(kvp.Key);
				stack.SetQuantity(kvp.Value);
				TryAddItem(stack);
			}

			SetProcessInput(false);
			return;
		}

		SetProcessInput(IsMultiplayerAuthority());
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventKey key)
		{
			if (!key.IsPressed())
				return;
			
			if (InputKeys.TryGetValue(key.Keycode, out int slotId))
			{
				BytePacker packer = BytePackerPool.Rent();
				packer.WriteByte((byte)PacketType.PlayerInput);
				packer.WriteByte((byte)slotId);
				NetworkReplicator.SendMessageToServer(this, packer);
				BytePackerPool.Return(packer);
			}
		}

	}

	public override void OnNetworkMessage(int fromPeer, BytePacker packer, PacketType packet)
	{
		if (packet == PacketType.PlayerInput)
		{
			int slotId = packer.ReadByte();
			if (slotId > MaxHotbarSlots - 1)
			{
				slotId = MaxHotbarSlots - 1;
			}

			_itemHolder.SwitchToSlot(slotId);
		}
	}


}
