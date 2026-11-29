using System;
using Godot;
using ZCraft.Source.World.Item;

namespace ZCraft.Content.Base.Items.Behaivor;

public partial class MeleeWeaponBehavior : ItemBehavior
{
    [Export] public double AttackCooldownSeconds = 1;

    public override IItemBehaviorSystem Build()
    {
        return new MeleeWeaponBehaviorSystem(this);
    }
}
