using Godot;
using System;
using System.Linq;
using System.Text;

namespace Vash.DefaultCommands;
public partial class Help_cmd : VashCommandExecution
{
    public override void OnExecuted(VashCommandContext context)
    {
        var commands = VashCommandRegistry.Commands.OrderBy(c => c.Key).ToList();
        if (!commands.Any()) return;

        int padWidth = commands.Max(c => c.Key.Length) + 4;
        var sb = new StringBuilder();

        sb.AppendLine("[color=white]Usage: <command> [options][/color]");
        sb.AppendLine();
        sb.AppendLine("[color=orange]Commands:[/color]");

        foreach (var (name, cmd) in commands)
        {
            string paddedName = name.PadRight(padWidth);
            sb.AppendLine($"  [color=green]{paddedName}[/color][color=gray]{cmd.Description}[/color]");

            if (!string.IsNullOrWhiteSpace(cmd.Usage))
            {
                string indent = new(' ', padWidth + 2);
                string formattedUsage = cmd.Usage.Replace("\n", $"\n{indent}");
                sb.AppendLine($"{indent}[color=darkgray]usage: {formattedUsage}[/color]");
            }
        }

        VashOutput.Println(sb.ToString().TrimEnd());
    }

}
