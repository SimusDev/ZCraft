using Godot;
using System;
using ZCraft.Content.Base.Events;

namespace ZCraft.Source.Content.Base.Interface;

public partial class PlayerUI : CanvasLayer
{
	private static PlayerUI _instance;
	#nullable enable
	public static PlayerUI? Get() => _instance;

    public override void _EnterTree()
	{
		_instance = this;
	}

    public override void _ExitTree()
	{
		PlayerEvents.PlayerUIExitTree?.Invoke(this);
	}

    public override void _Ready()
	{
		PlayerEvents.PlayerUIReady?.Invoke(this);
	}

	#nullable disable
}
