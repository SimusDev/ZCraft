using Godot;

namespace Vash;

public partial class VashBootstrap : Godot.Node
{
    private const string SettingsPath = "res://addons/Vash/settings.tres";

    public override void _Ready()
    {
        var settings = GD.Load<VashSettings>(SettingsPath);
        if (settings == null)
        {
            VashOutput.Println($"[color=red]Settings not found: {SettingsPath}[/color]");
            return;
        }

        VashParser.Shell = settings.Shell;

        VashCommandRegistry.Clear();

        int count = 0;
        foreach (var pack in settings.CommandPacks)
        {
            if (pack == null) continue;
            count += VashCommandRegistry.Register(pack);
        }

        VashOutput.Println($"[color=green]Registered {count} commands from {settings.CommandPacks.Count} packs.[/color]");
    }

    public override void _ExitTree()
    {
        VashCommandRegistry.Clear();
    }
}