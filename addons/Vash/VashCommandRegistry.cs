using Godot;
using System;
using System.Collections.Generic;

namespace Vash;

public static class VashCommandRegistry 
{
    private static readonly Dictionary<string, VashCommand> _idCmd
        = new(StringComparer.OrdinalIgnoreCase);
    
    public static Dictionary<string, VashCommand> Commands => _idCmd;
    private static int _count = 0;
    public static int Count => _count;

    public static bool Register(VashCommand command)
    {
        if (command.Id == null || command == null) return false;

        if (_idCmd.ContainsKey(command.Id))
        {
            VashOutput.Println($"VashCommandRegistry: '{command.Id}' is already registered.");
            return false;
        }

        _idCmd[command.Id] = command;
        _count++;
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
        if (id == null) return false;
        if (_idCmd.Remove(id))
        {
            _count--;
            return true;
        }
        return false;

    }

    public static void Clear()
    {
        _idCmd.Clear();
        _count = 0;
    }
}
