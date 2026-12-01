using Godot;
using ZCraft.Source.Entity.Movement;
using ZCraft.Source.Networking;
using ZCraft.Source.UI;

namespace ZCraft.Source.World.Player
{
    [GlobalClass]
    public partial class PlayerCameraControl : Node3D
    {
        [Export] private Node3D _body;
        [Export] private Camera3D _camera;
        [Export] private LivingEntityMovementComponent _movement;
        [Export] private float _crouchEyeDrop;
        [Export] private float _lyingEyeDrop;
        [Export] private float _sensitivity = 1.0f;
        [Export] private float _minPitchDegrees { get; set; } = -89f;
        [Export] private float _maxPitchDegrees { get; set; } = 89f;

        private bool _captured = false;

        private bool _wasAuth = false;
        private float _standingHeight;
        private float _bodyYaw;

        public override void _Ready()
        {
            SetPhysicsProcess(false);
            if (NetworkManager.IsServer)
            {
                SetProcessInput(false);
                return;
            }
            
            bool isAuth = IsMultiplayerAuthority();
            _wasAuth = isAuth;
            
            SetProcessInput(isAuth);

            if (!isAuth)
                return;
            
            _bodyYaw = _body.Rotation.Y;
            _camera.MakeCurrent();
            if (_movement != null)
            {
                _standingHeight = Position.Y;
                _movement.BodyStateChanged += UpdateEyeHeight;
                UpdateEyeHeight();
            }

            UpdateCapturing();
            InterfaceStack.Get().ActiveChanged += UpdateCapturing;
        }

        public override void _ExitTree()
        {
            if (!_wasAuth)
                return;

            if (_movement != null)
            {
                _movement.LocalBodyYaw = null;
                _movement.BodyStateChanged -= UpdateEyeHeight;
            }
            InterfaceStack.Get().ActiveChanged -= UpdateCapturing;
            _wasAuth = false;
        }

        private void UpdateEyeHeight()
        {
            float drop = _movement.GetBodyState() switch
            {
                LivingEntityMovementComponent.BodyState.Crouching => _crouchEyeDrop,
                LivingEntityMovementComponent.BodyState.Lying => _lyingEyeDrop,
                _ => 0f,
            };
            Position = new Vector3(Position.X, _standingHeight - drop, Position.Z);
        }

        public void UpdateCapturing()
        {
            bool anyInterfaceActive = InterfaceStack.Get().IsAnyActive;
            SetProcessInput(!anyInterfaceActive);

            if (anyInterfaceActive)
            {
                Input.MouseMode = Input.MouseModeEnum.Visible;
            }

            else
            {
                Input.MouseMode = Input.MouseModeEnum.Captured;
            }
        }

        public override void _Input(InputEvent @event)
        {
            if (@event is not InputEventMouseMotion mouse)
                return;

            float sensitivity = _sensitivity * 0.0045f;
            if (mouse.Relative.X != 0)
            {
                _bodyYaw = Mathf.Wrap(_bodyYaw - mouse.Relative.X * sensitivity, -Mathf.Pi, Mathf.Pi);
                if (_movement != null)
                    _movement.LocalBodyYaw = _bodyYaw;
                else
                    SetPhysicsProcess(true);
            }

            Vector3 eyeRotation = _camera.Rotation;
            eyeRotation.X = Mathf.Clamp(eyeRotation.X - mouse.Relative.Y * sensitivity,
                Mathf.DegToRad(_minPitchDegrees), Mathf.DegToRad(_maxPitchDegrees));
            _camera.Rotation = eyeRotation;
        }

        public override void _PhysicsProcess(double delta)
        {
            Vector3 rotation = _body.Rotation;
            rotation.Y = _bodyYaw;
            _body.Rotation = rotation;
            SetPhysicsProcess(false);
        }

    }
}
