using System;
using System.Collections.Generic;
using Godot;
using ZCraft.Content.Base.Source.Environment;
using ZCraft.Source.Networking;
using ZCraft.Source.Serialization;
using ZCraft.Source.World;
using ZCraft.Source.World.Audio;
using ZCraft.Source.World.Interaction;

namespace ZCraft.Content.Base.Prefabs.Environment.Nature;

public partial class OreBoulderClient : StaticBody3D, ILevelObject
{
    [Export] private MineableAreaComponent _mineable;
    [Export] private PackedScene _particles;
    [Export] private Godot.Collections.Array<AudioStream> _audio = new();

    public override void _EnterTree()
    {
        _mineable.ClientImpact += OnClientImpact;
    }

    public override void _ExitTree()
    {
        _mineable.ClientImpact -= OnClientImpact;
    }

    private void OnClientImpact(DamageContext context)
    {
        Particles.Impacts.SurfaceImpactVfx vfx = _particles.Instantiate<Particles.Impacts.SurfaceImpactVfx>();
        GetParent().AddChild(vfx);
        vfx.GlobalPosition = context.CollisionPoint;

        AudioStreamPlayer3DAutoFree audioPlayer = new();
        audioPlayer.MaxDistance = 20;
        audioPlayer.Stream = _audio.PickRandom();
        GetParent().AddChild(audioPlayer);
        audioPlayer.GlobalPosition = context.CollisionPoint;
        audioPlayer.Play();
    }

    public void LevelObjectCreate(Level level, NetworkId id, NetworkRegion network)
    {
    }

    public void LevelObjectDestroy(Level level)
    {
    }

    public void SnapshotLoad(TagCompound tagCompound)
    {
    }

    public void SnapshotNetworkRead(BytePacker packer)
    {
    }

    public void SnapshotNetworkWrite(BytePacker packer)
    {
    }

    public void SnapshotSave(TagCompound tagCompound)
    {
    }
}
