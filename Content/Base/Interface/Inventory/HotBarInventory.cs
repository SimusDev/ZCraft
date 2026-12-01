using Godot;
using System;
using ZCraft.Content.Base.Events;
using ZCraft.Source.Content.Base.Interface.Survival;
using ZCraft.Source.Entity;
using ZCraft.Source.World.Container;
using ZCraft.Source.World.Player;

namespace ZCraft.Source.Content.Base.Interface.Inventory;

public partial class HotBarInventory : Control
{
	[Export] private HBoxContainer _slotsContainer;
	[Export] private Control _playerAttributesRoot;

	[Export] private SurvivalMeter _healthMeter;
	[Export] private SurvivalMeter _hungerMeter;
	[Export] private SurvivalMeter _thirstMeter;

	[Export] private PackedScene _slotPackedScene;

	private PlayerInventory _inventoryRef;
	private LivingEntityAttributes _attributesRef;

    public override void _Ready()
	{
		Hide();
	}

    public override void _EnterTree()
	{
		PlayerEvents.LocalPlayerSpawned += OnLocalPlayerSpawned;
		PlayerEvents.LocalPlayerDespawned += OnLocalPlayerDespawned;
	}

    public override void _ExitTree()
	{
		PlayerEvents.LocalPlayerSpawned -= OnLocalPlayerSpawned;
		PlayerEvents.LocalPlayerDespawned -= OnLocalPlayerDespawned;
	}
	
    private void OnLocalPlayerDespawned(PlayerComponent component)
	{
		Hide();

		if (_attributesRef != null)
		{
			_attributesRef.OnHealthChanged -= OnAttributesHealthChanged;
			_attributesRef.OnHungerChanged -= OnAttributesHungerChanged;
			_attributesRef.OnThirstChanged -= OnAttributesThirstChanged;
			_attributesRef = null;
		}

		if (_inventoryRef != null)
		{
			_inventoryRef.SlotItemStackChanged -= OnInventorySlotItemStackChanged;
			_inventoryRef = null;
		}

	}

    private void OnInventorySlotItemStackChanged(int obj)
	{
		
	}

    private void OnLocalPlayerSpawned(PlayerComponent component)
	{
		Show();

		_attributesRef = NodeComposition.FindNodeInChildrenRecursive<LivingEntityAttributes>(component.RootNode);
		_playerAttributesRoot.Visible = _attributesRef != null;

		if (_playerAttributesRoot != null)
		{
			_attributesRef.OnHealthChanged += OnAttributesHealthChanged;
			_attributesRef.OnHungerChanged += OnAttributesHungerChanged;
			_attributesRef.OnThirstChanged += OnAttributesThirstChanged;
			_healthMeter.MaxValue = _attributesRef.GetMaxHealth();
			_hungerMeter.MaxValue = _attributesRef.GetMaxHunger();
			_thirstMeter.MaxValue = _attributesRef.GetMaxThirst();
			OnAttributesHealthChanged();
			OnAttributesHungerChanged();
			OnAttributesThirstChanged();
		}

		
		PlayerInventory _inventoryRef = NodeComposition.FindNodeInChildrenRecursive<PlayerInventory>(component.RootNode);
		if (_inventoryRef == null)
			return;
		
		for (int i = 0; i < _inventoryRef.GetSlotCount(); i++)
		{
			if (i == PlayerInventory.MaxHotbarSlots)
				break;
			
						

		}

		_inventoryRef.SlotItemStackChanged += OnInventorySlotItemStackChanged;

		

	}

    private void OnAttributesHealthChanged()
	{
		_healthMeter.Value = _attributesRef.GetHealth();
	}

    private void OnAttributesHungerChanged()
	{
		_hungerMeter.Value = _attributesRef.GetHunger();
	}

    private void OnAttributesThirstChanged()
	{
		_thirstMeter.Value = _attributesRef.GetThirst();
	}




}
