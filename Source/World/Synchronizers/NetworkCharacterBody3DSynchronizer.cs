using System;
using Godot;
using ZCraft.Source.Serialization;

namespace ZCraft.Source.World.Synchronizers;

[GlobalClass]
public partial class NetworkCharacterBody3DSynchronizer : NetworkPropertySynchronizer
{
    [Export] private CharacterBody3D body;

    protected override void SerializeProperties(BytePacker packer)
    {
        packer.WriteVector3(body.Velocity);
    }

    protected override void DeserializeProperties(BytePacker packer)
    {
        body.Velocity = packer.ReadVector3();
    }
}
