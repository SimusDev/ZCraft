using System;
using System.Collections.Generic;
using Godot;
using ZCraft.Source.Networking;
using ZCraft.Source.Serialization;

namespace ZCraft.Source.World;

public class LevelUniqueTree
{
    private Level _level;
    public ulong RootUniqueId { get; }
    public NetworkRegion NetworkRegion { get; private set; }
    public Dictionary<ILevelObject, ulong> LevelObjectsId { get; } = new();
    public List<ILevelObject> LevelObjects { get; } = new();

    public LevelUniqueTree(Level level, ulong rootUniqueId)
    {
        _level = level;
        RootUniqueId = rootUniqueId;
    }

    public void CreateServer(Node tree, NetworkRegion networkRegion)
    {
        NetworkRegion = networkRegion;
        CollectObjects(tree);
        foreach (var obj in LevelObjects)
            Attach(obj, ZCraftWorld.GenerateUniqueId());
    }

    public void CreateClient(Node tree, NetworkRegion networkRegion)
    {
        NetworkRegion = networkRegion;
        CollectObjects(tree);
    }

    private void CollectObjects(Node node)
    {
        for (int i = 0; i < node.GetChildCount(); i++)
            CollectObjects(node.GetChild(i));
        if (node is ILevelObject obj)
            LevelObjects.Add(obj);
    }

    private void Attach(ILevelObject obj, ulong uid)
    {
        obj.LevelObjectCreate(_level, new NetworkId(uid), NetworkRegion);
        LevelObjectsId.Add(obj, uid);
        NetworkReplicator.AttachVisibility(obj, NetworkRegion);
    }

    public void Destroy()
    {
        foreach (var obj in LevelObjectsId.Keys)
        {
            NetworkReplicator.DetachVisibility(obj);
            obj.LevelObjectDestroy(_level);
        }
        LevelObjectsId.Clear();
        LevelObjects.Clear();
        _level = null;
        NetworkRegion = null;
    }

    public void SnapshotSerialize(BytePacker packer)
    {
        packer.WriteVarInt(LevelObjects.Count);
        foreach (var obj in LevelObjects)
        {
            packer.WriteULong(LevelObjectsId[obj]);
            obj.SnapshotNetworkWrite(packer);
        }
    }

    public void SnapshotDeserialize(Node tree, BytePacker packer)
    {
        int count = packer.ReadVarInt();
        if (count < 0 || count > LevelObjects.Count)
            throw new InvalidOperationException($"Состав сетевых компонентов не совпадает для {tree.SceneFilePath}.");

        // У клиентского префаба могут быть свои компоненты после серверных.
        for (int i = 0; i < count; i++)
        {
            var obj = LevelObjects[i];
            Attach(obj, packer.ReadULong());
            obj.SnapshotNetworkRead(packer);
        }
    }
}
