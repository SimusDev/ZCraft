using System;
using System.Collections.Generic;
using Godot;
using ZCraft.Source.World.Container;
using ZCraft.Source.World.Item;
using ZCraft.Source.World.Item.ClientComponents;

namespace ZCraft.Source.Entity;

[GlobalClass]
public partial class ThirdPersonItemRenderer : Node3D
{
    [Export] private ItemHolderComponent _itemHolder;

    public override void _EnterTree()
    {
        _itemHolder.HeldItemUpdated += OnHeldItemUpdated;
    }

    public override void _ExitTree()
    {
        _itemHolder.HeldItemUpdated -= OnHeldItemUpdated;
    }

    public override void _Ready()
    {
        OnHeldItemUpdated(_itemHolder.GetHeldSlotId(), _itemHolder.Inventory);
    }

    private void OnHeldItemUpdated(int slot, InventoryComponent component)
    {
        for(int i = 0; i < GetChildCount(); i++)
        {
            GetChild(i).QueueFree();
        }

        ItemStack heldItem = _itemHolder.GetHeldItemStack();
        if (heldItem == null)
            return;
        
        Item item = heldItem.ResolveItem();
        List<ThirdPersonRendererClientItemComponent> renderers = item.GetClientComponents<ThirdPersonRendererClientItemComponent>();
        if (renderers == null)
            return;
        
        foreach(ThirdPersonRendererClientItemComponent renderer in renderers)
        {
            Node node = renderer.Instantiate(this);
            if (node != null)
                AddChild(node);
        }
    }
}
