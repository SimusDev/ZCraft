using System;
using Godot;
using ZCraft.Source.Networking;
using ZCraft.Source.World.Item;

namespace ZCraft.Source.Content.Military;

public static class MilitaryAudio
{
    public static void Init(Military content)
    {
        MilitaryEvents.GunFireEvent += OnGunFireEvent;
    }


    // утечки холодильника xD но кЛИЕНТ всегда месячные 🤔
    private static void OnGunFireEvent(GunFireEvent @event)
    {
        if (NetworkManager.IsServer) return;

        if (@event.FirearmWeaponBehavior.FireAudio == null) return;

        if (@event.EntityRoot is Node3D node3d)
        {
            AudioStreamPlayer3D player = new()
            {
                Stream = @event.FirearmWeaponBehavior.FireAudio
            };
            @event.Level.AddChild(player);
            player.GlobalTransform = node3d.GlobalTransform;
            player.Play();
        }
    }
}
