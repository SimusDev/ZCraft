using System;
using Godot;
using ZCraft.Source.Entity;
using ZCraft.Source.Events;

public struct MeleeWeaponAttackEvent(Node entityRoot, ItemHolderComponent itemHolder)
{
    public readonly Node EntityRoot = entityRoot;
    public readonly Node ItemHolder = itemHolder;

}
