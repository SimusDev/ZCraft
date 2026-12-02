using System;
using Godot;
using ZCraft.Source.World.Item;

namespace ZCraft.Content.Base.Items.Behaivor;

[GlobalClass]
public partial class MeleeWeaponBehavior : ItemBehavior
{
    [Export] public double AttackCooldownSeconds = 1;
    [Export] public float Damage = 25;

    public override IItemBehaviorSystem Build()
    {
        return new MeleeWeaponBehaviorSystem(this);
    }
}
