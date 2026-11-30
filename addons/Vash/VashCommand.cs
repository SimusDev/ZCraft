using Godot;

namespace Vash;

[GlobalClass]
public partial class VashCommand : Resource
{
    [Export] public string Id;
    [Export] public string Description;
    [Export] public string Usage;
    [Export] public Script ExecutionScript;

    public void Execute(string[] argv, int argc)
    {
        if (ExecutionScript == null)
        {
            VashOutput.Println($"[color=red]'{Id}': no Execution script assigned.[/color]");
            return;
        }

        if (!ExecutionScript.CanInstantiate())
        {
            VashOutput.Println($"[color=red]'{Id}': Execution script cannot be instantiated.[/color]");
            return;
        }

        var instance = ExecutionScript.Call("new");
        if (instance.VariantType == Variant.Type.Nil)
        {
            VashOutput.Println($"[color=red]'{Id}': could not instantiate execution.[/color]");
            return;
        }

        if (instance.As<GodotObject>() is not VashCommandExecution exec)
        {
            VashOutput.Println($"[color=red]'{Id}': script is not a VashCommandExecution.[/color]");
            return;
        }

        exec.OnExecuted(new VashCommandContext(this, argv, argc));
    }
}