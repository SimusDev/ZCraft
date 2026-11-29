using System;
using Godot;
using ZCraft.Source.Content.Military.Behaviors;
using ZCraft.Source.World;
using ZCraft.Source.World.Item;

namespace ZCraft.Source.Content.Military;

public readonly struct GunFireEvent(FirearmWeaponBehavior firearmWeaponBehavior, Node entityRoot, Level level)
{
    public readonly FirearmWeaponBehavior FirearmWeaponBehavior = firearmWeaponBehavior;
    public readonly Node EntityRoot = entityRoot;
    public readonly Level Level = level;
}

public static class MilitaryEvents 
{
    public static Action<GunFireEvent> GunFireEvent;

}
