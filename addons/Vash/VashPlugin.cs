#if TOOLS
using Godot;

namespace Vash;

[Tool]
public partial class VashPlugin : EditorPlugin
{
    private const string AutoloadName = "Vash";
    private const string AutoloadPath = "res://addons/Vash/Singletons/vash_bootstrap.tscn";

    public override void _EnterTree()
    {
        if (!ProjectSettings.HasSetting($"autoload/{AutoloadName}"))
        {
            AddAutoloadSingleton(AutoloadName, AutoloadPath);
            VashOutput.Println($"Autoload '{AutoloadName}' registered.");
        }
    }

    public override void _ExitTree()
    {
        if (ProjectSettings.HasSetting($"autoload/{AutoloadName}"))
        {
            RemoveAutoloadSingleton(AutoloadName);
            VashOutput.Println($"Autoload '{AutoloadName}' removed.");
        }
    }
}
#endif