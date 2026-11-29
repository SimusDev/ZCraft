using System;
using System.Runtime.CompilerServices;
using Godot;
using ZCraft.Source.Content;
using ZCraft.Source.Serialization;

namespace ZCraft.Source.World.Item;

public sealed class ItemStack
{
    private int _itemId;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Item ResolveItem() => Registry.Items.GetById(_itemId);

    private TagCompound _tags = null;
    
    public TagCompound GetTags()
    {
        if (_tags == null)
            _tags = new();
        
        return _tags;
    }

    public ItemStack(Item item)
    {
        _itemId = Registry.Items.GetId(item);

        if (item.Components == null)
            return;

        foreach(ItemComponent component in item.Components)
        {
            component.OnCreate(this);
        }
    }

    public ItemStack(string itemId)
    {
        Item item = Registry.Items.GetByName(itemId);
        _itemId = Registry.Items.GetId(item);

        if (item.Components == null)
            return;
        
        foreach(ItemComponent component in item.Components)
        {
            component.OnCreate(this);
        }
    }

    public static DroppedItem Drop(ItemStack item, Level level)
    {
        DroppedItem droppedItem = (DroppedItem)GD.Load<PackedScene>(DroppedItem.DroppedItemScenePath).Instantiate();
        droppedItem.SetItemStackRef(item);
        level.AddChild(droppedItem);
        return droppedItem;
    }

    public static DroppedItem DropAtPosition(ItemStack item, Level level, Vector3 pos)
    {
        DroppedItem droppedItem = Drop(item, level);
        droppedItem.Position = pos;
        return droppedItem;
    }

    public static DroppedItem DropAtGlobalPosition(ItemStack item, Level level, Vector3 pos)
    {
        DroppedItem droppedItem = Drop(item, level);
        droppedItem.GlobalPosition = pos;
        return droppedItem;
    }

    #nullable enable
    public static void NetworkSerialize(ItemStack? itemStack, BytePacker packer)
    {
        packer.WriteBool(itemStack == null);

        if (itemStack == null)
            return;
        
        Item item = itemStack.ResolveItem();
        item.Serialize(packer);

        packer.WriteBool(itemStack._tags == null);
        if (itemStack._tags != null)
            itemStack._tags.Serialize(packer);

        if (item.Components == null)
            return;
        
        for (int i = 0; i < item.Components.Count; i++)
        {
            item.Components[i].NetworkSerialize(itemStack, packer);
        }
    }

    #nullable disable

    #nullable enable
    public static ItemStack? NetworkDeserialize(BytePacker packer)
    {
        bool isNull = packer.ReadBool();
        if (isNull == true)
            return null;
        
        Item item = Item.Deserialize(packer);
        ItemStack itemStack = new ItemStack(item);

        bool hasNoTags = packer.ReadBool();
        if (hasNoTags == false)
        {
            itemStack._tags = new();
            itemStack._tags.Deserialize(packer);
        }

        if (item.Components == null)
            return itemStack;
        
        for (int i = 0; i < item.Components.Count; i++)
        {
            item.Components[i].NetworkDeserialize(itemStack, packer);
        }

        return itemStack;
    }
    #nullable disable

    public void WorldSerialize(TagCompound tagCompound)
    {
        Item item = ResolveItem();

        if (item.Components == null)
            return;
        
        //TODO: WORLD SERIALIZATION

    }

    public void WorldDeserialize(TagCompound tagCompound)
    {
        Item item = ResolveItem();

        if (item.Components == null)
            return;
        
        //TODO: WORLD DESERIALIZATION
        

    }


}
