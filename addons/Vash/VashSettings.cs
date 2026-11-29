using Godot;

namespace Vash;

[GlobalClass]
public partial class VashSettings : Resource
{
    [Export] public Godot.Collections.Array<VashCommandPack> CommandPacks { get; set; } = [];
    
}