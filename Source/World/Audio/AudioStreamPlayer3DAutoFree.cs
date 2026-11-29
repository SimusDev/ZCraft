using System;
using Godot;

namespace ZCraft.Source.World.Audio;

public partial class AudioStreamPlayer3DAutoFree : AudioStreamPlayer3D
{
    public override void _EnterTree()
    {
        Finished += OnFinished;
    }

    public override void _ExitTree()
    {
        Finished -= OnFinished;
    }

    private void OnFinished()
    {
        QueueFree();
    }
}
