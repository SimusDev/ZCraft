using Godot;
using System;

namespace Vash.DefaultCommands;
public partial class Help_cmd : VashCommandExecution
{
    public override void OnExecuted(VashCommandContext context)
    {
        VashOutput.Println("[color=white]potom:)[/color]");
    }

}
