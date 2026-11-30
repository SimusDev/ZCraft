using System;
using Godot;
using ZCraft.Source.World.Item;

namespace ZCraft.Content.Base.Items.Behaivor;

[GlobalClass]
public partial class ConsumableItemBehavior : ItemBehavior
{
    public override IItemBehaviorSystem Build()
    {
        return new ConsumableItemBehaviorSystem();
    }


}
