using Godot;

namespace ZCraft.Source.World.Item;

public interface IItemBehaviorSystem
{
    void OnReady(ItemBehaviorContext context, Networking.NetworkId networkId);
    void OnDestroy(ItemBehaviorContext context, Networking.NetworkId networkId);
    void OnInput(ItemBehaviorContext context, InputEvent @event);
    void OnTick(ItemBehaviorContext context, double delta);
    void OnFixedTick(ItemBehaviorContext context, double delta);

}
