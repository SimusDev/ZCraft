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
        UpdateCharacterMotionAnims();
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

    private void OnCharacterBodyStateChanged()
    {
        UpdateCharacterMotionAnims();
    }

    private void OnCharacterMotionStateChanged()
    {
        UpdateCharacterMotionAnims();
    }

    // ХАРДКОД by simumbel🤣😂😂😁

    private void UpdateCharacterMotionAnims()
    {
        LivingEntityMovementComponent.MotionState state = _movement.GetMotionState();
        LivingEntityMovementComponent.BodyState bodyState = _movement.GetBodyState();

        switch(state)
        {
            case LivingEntityMovementComponent.MotionState.Idle:
                string animToPlay = "idle";
                
                if (bodyState == LivingEntityMovementComponent.BodyState.Crouching)
                    animToPlay = "crouch_idle";
                else if(bodyState == LivingEntityMovementComponent.BodyState.Lying)
                    animToPlay = "prone_idle";
                
                _animationPlayer.Play(animToPlay);
                break;
            case LivingEntityMovementComponent.MotionState.Walking:
                string walkAnim = "walk";

                _animationPlayer.Play(walkAnim);
                break;
            case LivingEntityMovementComponent.MotionState.Running:
                _animationPlayer.Play("run");
                break;
            case LivingEntityMovementComponent.MotionState.Crouching:
                _animationPlayer.Play("crouch_walk");
                break;
            case LivingEntityMovementComponent.MotionState.Lying:
                _animationPlayer.Play("prone_crawl");
                break;
            
        }

        //GD.Print($"Motion: {state}, Body: {bodyState}");
    }




    public void OnTick(double delta)
    {
        
    }
}
