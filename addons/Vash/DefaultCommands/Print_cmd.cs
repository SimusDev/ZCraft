using Godot;
using System;

namespace Vash.DefaultCommands;
public partial class Print_cmd : VashCommandExecution
{
    public override void OnExecuted(VashCommandContext context)
    {
        //if (context.Args.Count)
        VashOutput.Println(context.Args[0]);
    }

}
