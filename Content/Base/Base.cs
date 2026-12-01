using Godot;
using System;
using ZCraft.Content.Base.Events;
using ZCraft.Content.Base.Items.Behaivor;
using ZCraft.Content.Base.Items.Components;
using ZCraft.Source.Content.Base.Interface;
using ZCraft.Source.Networking;
using ZCraft.Source.World.Item;
using ZCraft.Source.World.Item.ClientComponents;
using ZCraft.Source.World.Player;

namespace ZCraft.Source.Content.Base;
public partial class Base : Content
{

    private PlayerUI _playerUIPackedScene;
    private PlayerUI _playerUI;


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

        RegisterToolAxe("Wood", 100, LoadGDResource<Texture2D>("Items/Textures/Tools/Axe/Wood.tres"), null);
        RegisterToolAxe("Stone", 300, LoadGDResource<Texture2D>("Items/Textures/Tools/Axe/Stone.tres"), null);
        RegisterToolAxe("Iron", 750, LoadGDResource<Texture2D>("Items/Textures/Tools/Axe/Iron.tres"), null);

        ZCraftWorld.GameWorldReadyEvent += OnGameWorldReady;

        PlayerEvents.LocalPlayerSpawned += OnLocalPlayerSpawned;
        PlayerEvents.LocalPlayerDespawned += OnLocalPlayerDespawned;
    }

    private void OnGameWorldReady(ZCraftWorld world)
    {
        if (NetworkManager.IsServer)
            return;
        
        _playerUI = LoadGDResource<PackedScene>("Interface/PlayerUI.tscn").Instantiate<PlayerUI>();
        world.AddChild(_playerUI);
    }

    private void OnLocalPlayerDespawned(PlayerComponent component)
    {
        
    }

    private void OnLocalPlayerSpawned(PlayerComponent component)
    {
        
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

    public Item RegisterToolAxe(string id, int durability, Texture2D icon, PackedScene viewModel)
    {
        string Id = $"Axe:{id}";
        Item item = new();
        item.Stackable = false;
        Registry.Items.Add(item, Id);
        UIIconLayerClientItemComponent iconLayer = new();
        iconLayer.Texture = icon;
        item.AddClientComponent(iconLayer);
        item.Behaviors.Add(new MeleeWeaponBehavior());
        DurabilityItemComponent durabilityComp = new();
        durabilityComp.Durability = durability;
        item.AddComponent(durabilityComp);
        return item;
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
