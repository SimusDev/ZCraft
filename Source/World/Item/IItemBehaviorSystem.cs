using Godot;

namespace ZCraft.Source.World.Item;

public interface IItemBehaviorSystem
{
    void OnReady(ItemBehaviorContext context);
    void OnDestroy(ItemBehaviorContext context);
    void OnInput(ItemBehaviorContext context, InputEvent @event);
    void OnTick(ItemBehaviorContext context, double delta);
    void OnFixedTick(ItemBehaviorContext context, double delta);

}
