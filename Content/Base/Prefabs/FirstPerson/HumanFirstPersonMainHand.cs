using System;
using Godot;
using ZCraft.Content.Base.Items.Events;
using ZCraft.Source;
using ZCraft.Source.Entity;

namespace ZCraft.Content.Base.Prefabs.FirstPerson;

public partial class HumanFirstPersonMainHand : Node3D
{
	private FirstPersonHUDRenderer _renderer;
	public override void _EnterTree()
	{
		_renderer = NodeComposition.FindNodeAboveByType<FirstPersonHUDRenderer>(this);
		BaseEvents.OnMeleeWeaponAttackEvent += OnMeleeWeaponAttackEvent;
	}

	public override void _ExitTree()
	{
		BaseEvents.OnMeleeWeaponAttackEvent -= OnMeleeWeaponAttackEvent;
	}

	private void OnMeleeWeaponAttackEvent(MeleeWeaponAttackEvent @event)
	{
		if (@event.ItemHolder == _renderer.ItemHolder)
		{
			
		}
	}

	
}
