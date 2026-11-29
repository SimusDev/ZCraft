using System;
using System.Diagnostics;
using Godot;
using ZCraft.Source.World.Item;
using ZCraft.Source.World.Player;

namespace ZCraft.Source.World.Interaction;

public class DamageContext
{
    private object _source;
    private ItemStack _itemStack;
    private float _points = 0f;
    public object Source => _source;
    public float Points => _points;
    public Vector3 _collisionPoint;

    public Vector3 CollisionPoint => _collisionPoint;

    public ItemStack ItemStack => _itemStack;

    public bool IsServer => Networking.NetworkManager.IsServer;    

    public DamageContext(object source, float points)
    {
        _source = source;
        _points = points;
    }

    public DamageContext(object source)
    {
        _source = source;
    }

    public DamageContext SetPoints(float points)
    {
        _points = points; 
        return this;
    }

    public DamageContext SetCollisionPoint(Vector3 pos)
    {
        _collisionPoint = pos;
        return this;
    }

    public DamageContext WithItemStack(ItemStack itemStack)
    {
        _itemStack = itemStack;
        return this;
    }
}
