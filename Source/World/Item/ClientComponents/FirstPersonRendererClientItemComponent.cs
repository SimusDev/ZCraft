using System;
using Godot;
using ZCraft.Source.Entity;

namespace ZCraft.Source.World.Item.ClientComponents;

public partial class FirstPersonRendererClientItemComponent : ClientItemComponent
{
    public virtual Node Instantiate(FirstPersonHUDRenderer renderer)
    {
        return null;
    }
}
