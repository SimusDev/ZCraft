using System;
using System.ComponentModel;
using Godot;
using ZCraft.Source.Networking;
using ZCraft.Source.World.Container;
using ZCraft.Source.World.Item;
using ZCraft.Source.World.Item.ClientComponents;

namespace ZCraft.Source.Entity;

[GlobalClass]
public partial class FirstPersonHUDRenderer : Node3D

{
    private static FirstPersonHUDRenderer _instance;
    [Export] private ItemHolderComponent _itemHolder;

    public ItemHolderComponent ItemHolder => _itemHolder;

    #nullable enable
    public static FirstPersonHUDRenderer? Get() => _instance;

    public static InventoryComponent GetInventory() => _instance.ItemHolder.Inventory;
    public static ItemStack? GetHeldItemStack() => _instance.ItemHolder.GetHeldItemStack();
    public static ItemHolderComponent? GetItemHolder() => _instance.ItemHolder;

    #nullable disable

    public override void _Ready()
    {
        if (IsMultiplayerAuthority())
        {
            _instance = this;
        }

        else
        {
            Hide();
            QueueFree();
        }

        if (!IsInstanceValid(_itemHolder))
        {
            return;
        }

        HeldItemUpdated(_itemHolder.GetHeldSlotId(), _itemHolder.Inventory);

    }

    public override void _EnterTree()
    {
        if (_itemHolder != null)
            _itemHolder.HeldItemUpdated += HeldItemUpdated;
    }

    public override void _ExitTree()
    {
        if (_itemHolder != null)
            _itemHolder.HeldItemUpdated -= HeldItemUpdated;
    }

    private void CleanUpRender()
    {
        for (int i = 0; i < GetChildCount(); i++)
        {
            GetChild(i).QueueFree();
        }
    }

    private void HeldItemUpdated(int slot, InventoryComponent component)
    {
        CleanUpRender();

        ItemStack itemStack = component.GetItemStack(slot);

        if (itemStack == null)
            return;

        Item item = itemStack.ResolveItem();

        var comps = item.GetClientComponents<FirstPersonRendererClientItemComponent>();
        if (comps == null)
            return;
        
        foreach (FirstPersonRendererClientItemComponent renderer in comps)
        {
            Node node = renderer.Instantiate(this);

            if (node == null)
            {
                continue;
            }

            AddChild(node);
        }
    }
}
