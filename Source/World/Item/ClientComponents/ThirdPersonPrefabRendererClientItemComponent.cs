using System;
using Godot;
using ZCraft.Source.Entity;

namespace ZCraft.Source.World.Item.ClientComponents;

[GlobalClass]
public partial class ThirdPersonPrefabRendererClientItemComponent : ThirdPersonRendererClientItemComponent
{
    [Export] public PackedScene Prefab;
    [Export] public Vector3 ViewPosition = new Vector3(0, 0, 0);
    [Export] public Vector3 ViewRotation = new Vector3(0, 0, 0);
    [Export] public Vector3 ViewScale = new(1, 1, 1);

    public override Node Instantiate(ThirdPersonItemRenderer renderer)
    {
        if (Prefab == null)
            return null;
        
        Node node = Prefab.Instantiate();

        if (node is Node3D node3D)
        {
            node3D.Position = ViewPosition;
            node3D.Rotation = ViewRotation;
            node3D.Scale = ViewScale;
        }

        return node;
    }
}
