using Godot;
using System;

namespace Vash;

public readonly struct VashCommandContext(VashCommand command, string[] argv, int argc)
{
    public readonly VashCommand Command = command;
    public readonly string[] Argv = argv;
    public readonly int Argc = argc;
}

[GlobalClass]
public abstract partial class VashCommandExecution : RefCounted
{
    public abstract void OnExecuted(VashCommandContext context);
}
