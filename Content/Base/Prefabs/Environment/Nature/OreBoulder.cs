using System;
using Godot;
using ZCraft.Source.Networking;
using ZCraft.Source.Serialization;
using ZCraft.Source.World;

namespace ZCraft.Content.Base.Prefabs.Environment.Nature;

public partial class OreBoulder : StaticBody3D, ILevelObject
{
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
