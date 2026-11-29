using System;
using System.ComponentModel;
using Godot;
using ZCraft.Source.Networking;
using ZCraft.Source.World.Item;
using ZCraft.Source.World.Item.ClientComponents;

namespace ZCraft.Source.Entity;

[GlobalClass]
public partial class FirstPersonHUDRenderer : Node3D

{
    [Export] private ItemHolderComponent _itemHolder;

    public ItemHolderComponent ItemHolder => _itemHolder;

    public override void _Ready()
    {
        if (IsMultiplayerAuthority())
        {
            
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

        OnItemStackChanged(_itemHolder.GetItemStackRef());

    }

    public override void _EnterTree()
    {
        if (_itemHolder != null)
            _itemHolder.ItemStackChanged += OnItemStackChanged;
    }

    public override void _ExitTree()
    {
        if (_itemHolder != null)
            _itemHolder.ItemStackChanged -= OnItemStackChanged;
    }

    private void CleanUpRender()
    {
        for (int i = 0; i < GetChildCount(); i++)
        {
            GetChild(i).QueueFree();
        }
    }

    private void OnItemStackChanged(ItemStack itemStack)
    {
        CleanUpRender();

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
