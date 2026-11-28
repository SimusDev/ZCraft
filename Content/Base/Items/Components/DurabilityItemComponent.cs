using System;
using Godot;
using ZCraft.Source.Serialization;
using ZCraft.Source.World.Item;

namespace ZCraft.Content.Base.Items.Components;

[GlobalClass]
public partial class DurabilityItemComponent : ItemComponent
{
    [Export] public int Durability = 100;

    public override void OnCreate(ItemStack source)
    {
        Set(source, Durability);
    }

    public override void NetworkSerialize(ItemStack source, BytePacker packer)
    {
        packer.WriteVarInt(Get(source));
    }

    public override void NetworkDeserialize(ItemStack source, BytePacker packer)
    {
        Set(source, packer.ReadVarInt());
    }

    public static int Get(ItemStack source)
    {
        return source.GetTags().GetInt("Durability");
    }

    public static void Set(ItemStack source, int durability)
    {
        source.GetTags().SetInt("Durability", durability);
    }

}
