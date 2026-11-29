using Godot;
using System;
using ZCraft.Content.Base.Items.Behaivor;
using ZCraft.Source.Networking;
using ZCraft.Source.World.Item;
using ZCraft.Source.World.Item.ClientComponents;

namespace ZCraft.Source.Content.Base;
public partial class Base : Content
{
    public override void OnRegistryStep()
    {
        PackedScene serverPlayer = LoadGDResource<PackedScene>("ServerPlayer.tscn");
        PackedScene clientPlayer = LoadGDResource<PackedScene>("ClientPlayer.tscn");
        
        NetworkReplicator.AddClientPackedScene(
            "res://Resources/Scenes/World/Items/DroppedItemServer.tscn",
            "res://Resources/Scenes/World/Items/DroppedItemClient.tscn"
        );

        NetworkReplicator.AddClientPackedScene(serverPlayer, clientPlayer);
        NetworkReplicator.AddClientPackedScene(LoadGDResource<PackedScene>("Prefabs/Environment/Nature/OreBoulder.tscn"),
            LoadGDResource<PackedScene>("Prefabs/Environment/Nature/OreBoulderClient.tscn"));

        RegisterHumanMainHand();

        RegisterOreAndIngot("Copper");
        RegisterOreAndIngot("Iron");
        RegisterOreAndIngot("Tin");
        RegisterOreAndIngot("Gold");
        RegisterOreAndIngot("Lead");
    }

    public void RegisterHumanMainHand()
    {
        Item item = new();
        var renderer = new FirstPersonPrefabRendererClientItemComponent();
        renderer.Prefab = LoadGDResource<PackedScene>("Prefabs/FirstPerson/HumanFirstPersonMainHand.tscn");
        item.AddClientComponent(renderer);
        var behavior = new MeleeWeaponBehavior();
        behavior.AttackCooldownSeconds = 0.4;
        behavior.Damage = 5;
        item.Behaviors.Add(behavior);
        Registry.Items.Add(item, "HumanMainHand");
    }

    public void RegisterOreAndIngot(string id)
    {
        RegisterOre(id);
        RegisterIngot(id);
    }

    public void RegisterOre(string id)
    {
        Item oreItem = new();
        Registry.Items.Add(oreItem, id + ":Ore");
    }

    public void RegisterIngot(string id)
    {
        Item ingotItem = new();
        Registry.Items.Add(ingotItem, id + ":Ingot");
    }
}
