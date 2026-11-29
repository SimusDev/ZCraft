using Godot;
using System;
using ZCraft.Content.Base.Items.Components;
using ZCraft.Source.Content.Military.Behaviors;
using ZCraft.Source.World.Item;

namespace ZCraft.Source.Content.Military;

public partial class Military : Content
{
    public override void OnRegistryStep()
    {
        MilitaryAudio.Init(this);
        RegisterFirearm("Ak47");
    }

    public void RegisterFirearm(string id)
    {
        Item i = new();
        FirearmWeaponBehavior b = new();
        b.FireAudio = LoadGDResource<AudioStream>("Sounds/Ak47.ogg");

        i.Behaviors.Add(b);
        Registry.Items.Add(i, "Military:" + id);
    }

}
