using System;
using Godot;

namespace Vash;

public static class VashParser
{
    public static string Shell = "";
    public static bool Execute(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return true;

        input = input.Trim();

        if (input[0] == '!')
            return ExecuteBash(input[1..].TrimStart());

        if (!ParseCommandLine(input, out var argv, out int argc))
            return false;

        if (argc == 0)
            return true;

        string name = argv[0];
        string[] args = new string[argc - 1];
        Array.Copy(argv, 1, args, 0, argc - 1);

        var cmd = VashCommandRegistry.Get(name);
        if (cmd == null)
        {
            VashOutput.Println($"[color=red]Unknown command: '{name}'. Type 'help'.[/color]");
            return true;
        }

        try
        {
            cmd.Execute(args, argc - 1);
        }
        catch (Exception e)
        {
            VashOutput.Println($"[color=red][{name}] {e.GetType().Name}: {e.Message}[/color]");
            GD.PushError(e.ToString());
        }

        return true;
    }

    public static bool ParseCommandLine(string input, out string[] argv, out int argc)
    {
        var args = new System.Collections.Generic.List<string>();
        argc = 0;
        argv = Array.Empty<string>();

        if (string.IsNullOrEmpty(input))
            return true;

        var current = new System.Text.StringBuilder();
        bool inToken = false;
        bool inQuotes = false;
        char quoteChar = '\0';
        bool escaped = false;

        foreach (char ch in input)
        {
            if (escaped)
            {
                current.Append(ch);
                inToken = true;
                escaped = false;
                continue;
            }

            if (inQuotes)
            {
                if (ch == '\\') escaped = true;
                else if (ch == quoteChar) inQuotes = false;
                else current.Append(ch);
            }
            else
            {
                if (ch == '\\') { escaped = true; inToken = true; }
                else if (ch == '"' || ch == '\'') { inQuotes = true; quoteChar = ch; inToken = true; }
                else if (char.IsWhiteSpace(ch))
                {
                    if (inToken)
                    {
                        args.Add(current.ToString());
                        current.Clear();
                        inToken = false;
                    }
                }
                else { current.Append(ch); inToken = true; }
            }
        }

        if (inQuotes || escaped)
            return false;

        if (inToken)
            args.Add(current.ToString());

        argv = args.ToArray();
        argc = argv.Length;
        return true;
    }

    private static bool ExecuteBash(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            VashOutput.Println("[color=red]Shell: empty command after '!'.[/color]");
            return false;
        }

#if !DEBUG
        VashOutput.Println("[color=red]Shell commands are disabled in release builds.[/color]");
        return false;
#else
        // ненавижу
        bool isWindows = OS.GetName() == "Windows";
        string flag = isWindows ? "/c" : "-c";
        string shell = Shell;
        if (shell == "")
        {
            shell = isWindows ? "powershell" : "/bin/bash";
        }

        string finalCommand = isWindows 
            ? $"[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; {command}" 
            : command;

        var output = new Godot.Collections.Array();
        int exit = OS.Execute(shell, new[] { flag, finalCommand }, output, readStderr: true, openConsole: false);

        foreach (var line in output)
            VashOutput.Println(line.AsString());

        if (exit != 0)
            VashOutput.Println($"[color=red][shell] exit code: {exit}[/color]");

        return exit == 0;
#endif
    }
}