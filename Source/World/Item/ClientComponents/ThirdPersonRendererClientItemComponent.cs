using System;
using Godot;
using ZCraft.Source.Entity;

namespace ZCraft.Source.World.Item.ClientComponents;

public partial class ThirdPersonRendererClientItemComponent : ClientItemComponent
{
    public virtual Node Instantiate(ThirdPersonItemRenderer renderer)
    {
        return null;
    }
}
