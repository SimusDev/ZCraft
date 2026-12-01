#nullable enable

using System;
using Godot;
using ZCraft.Source.UI;

namespace ZCraft.Source.Entity.Movement;

[GlobalClass]
public partial class PlayerMovementComponent : Node
{
    [Export] public LivingEntityMovementComponent? Movement;
    [Export] public Node3D? DirectionReference;

    public const string MovementInputActionForward = "move_forward";
    public const string MovementInputActionBack = "move_backward";
    public const string MovementInputActionLeft = "move_left";
    public const string MovementInputActionRight = "move_right";
    public const string MovementInputActionLie = "lie_down";
    public const string MovementInputActionCrouch = "crouch";
    public const string MovementInputActionJump = "jump";
    public const string MovementInputActionSprint = "sprint";

    private Func<LivingEntityMovementComponent.MovementInput>? _provider;

    public override void _EnterTree()
    {
        if (Movement == null)
            return;

        _provider = ReadInput;
        Movement.InputProvider = _provider;
    }

    public override void _ExitTree()
    {
        if (Movement != null && Movement.InputProvider == _provider)
            Movement.InputProvider = null;
    }

    private LivingEntityMovementComponent.MovementInput ReadInput()
    {
        if (!IsMultiplayerAuthority() || Movement?.Body is not CharacterBody3D body ||
            InterfaceStack.Get()?.IsAnyActive == true)
            return default;

        Vector2 axes = Input.GetVector(MovementInputActionLeft, MovementInputActionRight,
            MovementInputActionForward, MovementInputActionBack);
        Basis basis = (DirectionReference ?? body).GlobalBasis.Orthonormalized();
        Vector3 forward = -basis.Z;
        Vector3 right = basis.X;
        Vector3 up = body.UpDirection;
        bool floating = body.MotionMode == CharacterBody3D.MotionModeEnum.Floating;
        if (!floating)
        {
            forward = forward.Slide(up);
            if (forward.LengthSquared() < .0001f)
                forward = basis.Y.Slide(up);
            forward = forward.Normalized();
            right = forward.Cross(up);
        }

        Vector3 direction = right * axes.X - forward * axes.Y;
        if (floating)
            direction += up * Input.GetAxis("move_down", "move_up");

        bool lying = InputMap.HasAction(MovementInputActionLie) && Input.IsActionPressed(MovementInputActionLie);
        var posture = lying ? LivingEntityMovementComponent.BodyState.Lying
            : Input.IsActionPressed(MovementInputActionCrouch) ? LivingEntityMovementComponent.BodyState.Crouching
            : LivingEntityMovementComponent.BodyState.Idle;
        return new LivingEntityMovementComponent.MovementInput(direction, Input.IsActionPressed(MovementInputActionSprint),
            posture, Input.IsActionJustPressed(MovementInputActionJump));
    }
}
