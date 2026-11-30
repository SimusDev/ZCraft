using System;
using ZCraft.Source.Content.Base.Interface;
using ZCraft.Source.World.Player;

namespace ZCraft.Content.Base.Events;

public static class PlayerEvents
{
    public static Action<PlayerComponent> PlayerSpawned;
    public static Action<PlayerComponent> PlayerDespawned;
    public static Action<PlayerComponent> LocalPlayerSpawned;
    public static Action<PlayerComponent> LocalPlayerDespawned;
    public static Action<PlayerUI> PlayerUIReady;
    public static Action<PlayerUI> PlayerUIExitTree;
}
