using Godot;
using System;

namespace Vash;

public readonly struct VashCommandContext(VashCommand command, string[] args)
{
    public readonly VashCommand Command = command;
    public readonly string[] Args = args;
}

[GlobalClass]
public abstract partial class VashCommandExecution : RefCounted
{
    public abstract void OnExecuted(VashCommandContext context);
}
