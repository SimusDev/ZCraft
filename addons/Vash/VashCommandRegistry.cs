using Godot;
using System;
using System.Collections.Generic;

namespace Vash;

public static class VashCommandRegistry 
{
    private static readonly Dictionary<string, VashCommand> _idCmd
        = new(StringComparer.OrdinalIgnoreCase);

    public static bool Register(VashCommand command)
    {
        if (command.Id == null || command == null) return false;

        if (_idCmd.ContainsKey(command.Id))
        {
            VashOutput.Println($"VashCommandRegistry: '{command.Id}' is already registered.");
            return false;
        }

        _idCmd[command.Id] = command;
        return true;
    }

    public static int Register(VashCommandPack pack)
    {
        if (pack?.Commands == null) return 0;
        int count = 0;
        foreach (var cmd in pack.Commands)
            if (cmd != null && Register(cmd)) count++;
        return count;
    }

    public static VashCommand Get(string id)
    {
        if (_idCmd.TryGetValue(id, out VashCommand value))
            return value;
        return null;
    }

    public static bool Unregister(string id)
    {
        return id != null && _idCmd.Remove(id);
    }

    public static void Clear()
    {
        _idCmd.Clear();
    }
}
