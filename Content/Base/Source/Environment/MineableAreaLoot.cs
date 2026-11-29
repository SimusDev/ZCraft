using Godot;

namespace ZCraft.Content.Base.Source.Environment;

[GlobalClass]
public partial class MineableAreaLoot : Resource
{
    [Export] public string ItemId;
    [Export] public int StackSize = 1;
}
