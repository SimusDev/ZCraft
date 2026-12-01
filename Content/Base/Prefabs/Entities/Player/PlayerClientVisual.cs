using System;
using Godot;
using ZCraft.Content.Base.Items.Events;
using ZCraft.Content.Base.Prefabs.Entities.Player.VisualsBase;
using ZCraft.Source.Entity;
using ZCraft.Source.Entity.Movement;
using ZCraft.Source.World;

namespace ZCraft.Content.Base.Prefabs.Entities.Player;

public partial class PlayerClientVisual : Node3D, ITickable
{
    [Export] private LivingEntityMovementComponent _movement;
    [Export] private ItemHolderComponent _itemHolder;
    [Export] private BlockCharacter _blockCharacter;

    private AnimationPlayer _animationPlayer;
    private UpperBodyPoseLayer _upperBody;
    
    public override void _Ready()
    {
        Visible = !IsMultiplayerAuthority();
        _animationPlayer = _blockCharacter.GetAnimationPlayer();
        _upperBody = _blockCharacter.GetUpperBodyPoseLayer();
        OnCharacterBodyStateChanged();
        OnCharacterMotionStateChanged();
    }

    public override void _EnterTree()
    {
        Ticker.Registry.Add(this);
        _movement.BodyStateChanged += OnCharacterBodyStateChanged;
        _movement.MotionStateChanged += OnCharacterMotionStateChanged;
        SubscribeToEvents();
    }

    public override void _ExitTree()
    {
        Ticker.Registry.Remove(this);
        _movement.BodyStateChanged -= OnCharacterBodyStateChanged;
        _movement.MotionStateChanged -= OnCharacterMotionStateChanged;
        UnsubscribeFromEvents();
    }

    private void SubscribeToEvents()
    {
        BaseEvents.OnMeleeWeaponAttackEvent += OnMeleeWeaponAttackEvent;
    }

    private void UnsubscribeFromEvents()
    {
        BaseEvents.OnMeleeWeaponAttackEvent -= OnMeleeWeaponAttackEvent;
    }

    private void OnMeleeWeaponAttackEvent(MeleeWeaponAttackEvent @event)
    {
        if (@event.ItemHolder != _itemHolder)
            return;
        
        _upperBody.PlayClip("axe_swing");
    }

    private void OnCharacterMotionStateChanged()
    {
        LivingEntityMovementComponent.MotionState state = _movement.GetMotionState();
        switch(state)
        {
            case LivingEntityMovementComponent.MotionState.Idle:
                _animationPlayer.Play("idle");
                break;
            case LivingEntityMovementComponent.MotionState.Walking:
                _animationPlayer.Play("walk");
                break;
            case LivingEntityMovementComponent.MotionState.Running:
                _animationPlayer.Play("run");
                break;
            
        }
    }

    private void OnCharacterBodyStateChanged()
    {
        LivingEntityMovementComponent.BodyState state = _movement.GetBodyState();
    }


    public void OnTick(double delta)
    {
        
    }
}
