using System;
using System.Collections.Generic;
using Godot;
using ZCraft.Content.Base.Items.Components;
using ZCraft.Content.Base.Prefabs.World;
using ZCraft.Source.Entity;
using ZCraft.Source.Networking;
using ZCraft.Source.Serialization;
using ZCraft.Source.World.Interaction;

namespace ZCraft.Source.World.Item;

public partial class DroppedItem : RigidBody3D, ILevelObject, ITickable, IInteractable
{
	private ItemStack _serverItemStack = null;
	public ItemStack ServerItemStack => _serverItemStack;
	public Item _clientItem;
	public const string DroppedItemScenePath = "res://Resources/Scenes/World/Items/DroppedItemServer.tscn";

	public bool _isServerSide = true;
	public double _liveTime = 0;

	private LootBagClientRender _clientRender;

	public override void _EnterTree()
	{
		SetCollisionLayerValue((int)WorldPhysicsCollisions.Layers.Interaction, true);
		SetCollisionMaskValue((int)WorldPhysicsCollisions.Layers.Interaction, true);

		_isServerSide = NetworkManager.IsServer;
		Ticker.Registry.Add(this);

	}
	

	public override void _ExitTree()
	{
		Ticker.Registry.Remove(this);
	}

	public override void _Ready()
	{
		if (NetworkManager.IsServer)
			return;
		
		_clientRender = GetNode<LootBagClientRender>("Client");

		List<UIIconLayerClientItemComponent> comps = _clientItem.GetClientComponents<UIIconLayerClientItemComponent>();
		if (comps == null)
			return;
		
		foreach(UIIconLayerClientItemComponent comp in comps)
		{
			_clientRender.ItemIcon = comp.Texture;
			_clientRender.IconTint = comp.Color;
		}
	}


	public void OnTick(double delta)
	{
		if (_liveTime == -1)
			return;
		
		if (_isServerSide)
		{
			_liveTime += delta;

			if (_liveTime >= 60 * 5)
			{
				_liveTime = -1;
				QueueFree();
			}
		}

	}

	public void SetItemStackRef(ItemStack stack)
	{
		_serverItemStack = stack;
	}

	public void LevelObjectCreate(Level level, NetworkId id, NetworkRegion network)
	{
		
	}

	public void LevelObjectDestroy(Level level)
	{
		
	}

	public void SnapshotNetworkWrite(BytePacker packer)
	{
		ServerItemStack.ResolveItem().Serialize(packer);
	}

	public void SnapshotNetworkRead(BytePacker packer)
	{
		_clientItem = Item.Deserialize(packer);
	}

	public void SnapshotSave(TagCompound tagCompound) {}
	public void SnapshotLoad(TagCompound tagCompound) {}

	public void OnInteract(InteractionContext context)
	{
		
	}

}
