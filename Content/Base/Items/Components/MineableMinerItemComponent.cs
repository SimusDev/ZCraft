using System;
using Godot;
using ZCraft.Source.World.Item;

namespace ZCraft.Content.Base.Items.Components;

public partial class MineableMinerItemComponent : ItemComponent
{
    [Export] public float LootMultiplier = 1;
}
