using Godot;
using System;

namespace Vash.DefaultCommands;
public partial class Print_cmd : VashCommandExecution
{
    public override void OnExecuted(VashCommandContext context)
    {
        if (context.Argc == 0) return;

        string resultText = "";
        for (int i = 0; i < context.Argc; i++)
        {
            resultText += context.Argv[i] + " ";
        }
        
        VashOutput.Print(resultText + "\n");
    }

}
