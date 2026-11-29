using Godot;

namespace Vash;

[GlobalClass]
public partial class VashCommandPack : Resource
{
    [Export] public string Id { get; set; } = "VashCommandPack";
    [Export] public Godot.Collections.Array<VashCommand> Commands { get; set; } = [];
}