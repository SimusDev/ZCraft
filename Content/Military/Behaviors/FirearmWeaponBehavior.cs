using Godot;
using System;
using ZCraft.Content.Base.Items.Components;
using ZCraft.Source.World.Item;

namespace ZCraft.Source.Content.Military.Behaviors;

public partial class FirearmWeaponBehavior : ItemBehavior
{
    [Export] public float FireRate = 0.25f;
    [Export] public AudioStream FireAudio;

    public override IItemBehaviorSystem Build()
    {
        return new FirearmWeaponSystem(this);
    }
}
