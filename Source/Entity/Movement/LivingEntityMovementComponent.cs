#nullable enable

using System;
using Godot;
using ZCraft.Source.Networking;
using ZCraft.Source.Serialization;
using ZCraft.Source.World;

namespace ZCraft.Source.Entity.Movement;

[GlobalClass]
public partial class LivingEntityMovementComponent : Node, ILevelObject, IFixedTickable, INetworkReplicationObject
{
    private const int HistorySize = 64;
    private const int ServerInputWindow = 8;
    private const int RedundantInputs = 4;
    private const double InputTimeout = .25;
    private const int CommandBytes = 8 + 12 + 1;
    private const float BodyYawStep = Mathf.Pi / short.MaxValue;
    private const int StateBytes = 8 + 8 + 12 + 16 + 12 + 1 + 1 + 1;

    [Export] private CharacterBody3D? _body;
    [Export] public float Gravity = 9.8f;
    [Export] public float Speed = 3.8f;
    [Export] public float RunSpeedMultiplier = 1.8f;
    [Export] public float CrouchSpeedMultiplier = 0.8f;
    [Export] public float LyingSpeedMultiplier = 0.6f;
    [Export] public float JumpSpeed = 4.5f;

    [ExportGroup("Posture Colliders")]
    [Export] private CollisionShape3D? _standingCollider;
    [Export] private CollisionShape3D? _crouchingCollider;
    [Export] private CollisionShape3D? _lyingCollider;

    [ExportGroup("Replication")]
    [Export(PropertyHint.Range, "1,40,1")] public int SnapshotRate = 20;
    [Export(PropertyHint.Range, "0.1,20,0.1,or_greater")] public float TeleportDistance = 3;

    public enum BodyState : byte { Idle, Crouching, Lying }
    public enum MotionState : byte { Idle, Walking, Running, Crouching, Lying }

    public readonly record struct MovementInput(Vector3 Direction, bool Run = false,
        BodyState Posture = BodyState.Idle, bool Jump = false)
    {
        public float? BodyYaw { get; init; }
    }

    private enum Packet : byte { Input, State, InputWithYaw }
    private readonly record struct Command(ulong Sequence, MovementInput Input);
    private readonly record struct BodyFrame(Vector3 Position, Quaternion Rotation, Vector3 Velocity,
        BodyState Posture, MotionState Motion, bool Grounded);
    private readonly record struct Prediction(Command Command, BodyFrame Result);
    private readonly record struct State(ulong Tick, ulong Acknowledged, BodyFrame Frame);

    public Action? BodyStateChanged;
    public Action? MotionStateChanged;

    // Опрашивается один раз за локальный тик. При коррекции повторяются сохранённые команды.
    public Func<MovementInput>? InputProvider { get; set; }
    internal float? LocalBodyYaw { get; set; }
    public CharacterBody3D? Body => _body ?? GetParent() as CharacterBody3D;
    public BodyState GetBodyState() => _bodyState;
    public MotionState GetMotionState() => _motionState;
    public bool IsGrounded => _grounded;

    private Prediction[]? _predictions;
    private Command[]? _serverInputs;
    private NetworkRegion? _network;
    private MovementInput _localInput;
    private MovementInput _lastRemoteInput;
    private bool _jumpRequested;
    private BodyState _bodyState;
    private MotionState _motionState;
    private bool _grounded;
    private bool _collidersInitialized;
    private int _inputAuthority;
    private ulong _localSequence;
    private ulong _latestInput;
    private ulong _acknowledged;
    private double _timeWithoutInput;
    private ulong _serverTick;
    private ulong? _lastSnapshotTick;
    private double _snapshotTime;
    private State? _pendingSnapshot;
    private BodyFrame _remoteFrom;
    private BodyFrame _remoteTarget;
    private bool _hasRemoteTarget;
    private double _remoteElapsed;
    private double _remoteDuration;

    public void SetMovementInput(Vector3 worldDirection, bool run = false, BodyState posture = BodyState.Idle)
    {
        _localInput = new MovementInput(worldDirection, run, posture);
    }

    public void RequestJump() => _jumpRequested = true;

    public override void _EnterTree() => Ticker.FixedRegistry.Add(this);

    public override void _Ready()
    {
        _body ??= GetParent() as CharacterBody3D;
        if (_body == null)
        {
            GD.PushError($"{GetPath()}: у компонента движения не задан CharacterBody3D.");
            return;
        }

        // Дополнительные формы должны принадлежать этому же телу. Остальные формы тела не меняем.
        _standingCollider = ValidateCollider(_standingCollider);
        _crouchingCollider = ValidateCollider(_crouchingCollider);
        _lyingCollider = ValidateCollider(_lyingCollider);
        if (_standingCollider == null && (_crouchingCollider != null || _lyingCollider != null))
        {
            GD.PushWarning($"{GetPath()}: для переключения поз укажи Standing Collider.");
            _crouchingCollider = _lyingCollider = null;
        }
    }

    public override void _ExitTree()
    {
        Ticker.FixedRegistry.Remove(this);
        DetachNetwork();
    }

    public void OnFixedTick(double delta)
    {
        if (!IsInstanceValid(_body) || !IsNodeReady())
            return;

        if (!_collidersInitialized)
        {
            SetColliders(_bodyState);
            _collidersInitialized = true;
        }

        BodyState oldBody = _bodyState;
        MotionState oldMotion = _motionState;
        RefreshInputAuthority();

        if (_network == null)
        {
            Simulate(ReadLocalInput(), (float)delta);
        }
        else if (NetworkManager.IsServer)
        {
            MovementInput input = _inputAuthority == NetworkManager.ServerId ? ReadLocalInput() : ReadRemoteInput(delta);
            Simulate(input, (float)delta);
            _serverTick++;
            _snapshotTime += delta;
            double interval = SnapshotInterval;
            if (_snapshotTime >= interval)
            {
                _snapshotTime %= interval;
                BroadcastState();
            }
        }
        else if (IsMultiplayerAuthority())
        {
            _predictions ??= new Prediction[HistorySize];
            if (_pendingSnapshot is State state)
            {
                _pendingSnapshot = null;
                Reconcile(state, (float)delta);
            }

            var command = new Command(++_localSequence, ReadLocalInput());
            Simulate(command.Input, (float)delta);
            _predictions[Slot(command.Sequence)] = new Prediction(command, CaptureFrame());
            SendInputs();
        }
        else
        {
            InterpolateRemote(delta);
        }

        if (oldBody != _bodyState)
            BodyStateChanged?.Invoke();
        if (oldMotion != _motionState)
            MotionStateChanged?.Invoke();
    }

    private MovementInput ReadLocalInput()
    {
        float? yaw = NormalizeBodyYaw(LocalBodyYaw);
        // Направление движения вычисляется уже относительно нового поворота тела.
        ApplyBodyYaw(_body!, yaw);
        MovementInput input = InputProvider?.Invoke() ?? _localInput;
        input = input with { Jump = input.Jump || _jumpRequested };
        _jumpRequested = false;
        Vector3 direction = input.Direction.IsFinite() ? input.Direction.LimitLength() : Vector3.Zero;
        BodyState posture = input.Posture <= BodyState.Lying ? input.Posture : BodyState.Idle;
        return input with { Direction = direction, Posture = posture, BodyYaw = yaw ?? NormalizeBodyYaw(input.BodyYaw) };
    }

    private void Simulate(MovementInput input, float delta)
    {
        if (_body is not CharacterBody3D body)
            return;

        ApplyBodyYaw(body, input.BodyYaw);
        TryChangePosture(input.Posture);
        bool floating = body.MotionMode == CharacterBody3D.MotionModeEnum.Floating;
        Vector3 up = body.UpDirection;
        Vector3 direction = floating ? input.Direction : input.Direction.Slide(up);
        bool running = input.Run && _bodyState == BodyState.Idle;
        float speed = _bodyState switch
        {
            BodyState.Crouching => Speed * CrouchSpeedMultiplier,
            BodyState.Lying => Speed * LyingSpeedMultiplier,
            _ => running ? Speed * RunSpeedMultiplier : Speed,
        };

        Vector3 velocity = direction * Mathf.Max(0, speed);
        if (!floating)
        {
            float vertical = input.Jump && _grounded && _bodyState == BodyState.Idle
                ? Mathf.Max(0, JumpSpeed)
                : body.Velocity.Dot(up) - Mathf.Max(0, Gravity) * delta;
            velocity += up * vertical;
        }
        body.Velocity = velocity;
        body.MoveAndSlide();
        _grounded = body.IsOnFloor();

        Vector3 travel = body.GetRealVelocity();
        if (!floating)
            travel = travel.Slide(up);
        _motionState = direction.LengthSquared() < .0001f || travel.LengthSquared() < .0001f
            ? MotionState.Idle
            : _bodyState switch
            {
                BodyState.Crouching => MotionState.Crouching,
                BodyState.Lying => MotionState.Lying,
                _ => running ? MotionState.Running : MotionState.Walking,
            };
    }

    private static void ApplyBodyYaw(CharacterBody3D body, float? yaw)
    {
        if (yaw is not float angle)
            return;

        Vector3 rotation = body.Rotation;
        if (Mathf.IsEqualApprox(rotation.Y, angle))
            return;

        rotation.Y = angle;
        body.Rotation = rotation;
    }

    private static float? NormalizeBodyYaw(float? yaw) => yaw is float angle && float.IsFinite(angle)
        ? EncodeBodyYaw(angle) * BodyYawStep : null;

    private static short EncodeBodyYaw(float yaw) =>
        (short)Mathf.RoundToInt(Mathf.Wrap(yaw, -Mathf.Pi, Mathf.Pi) / BodyYawStep);

    private CollisionShape3D? ValidateCollider(CollisionShape3D? collider)
    {
        if (collider == null || collider.GetParent() == _body && collider.Shape != null)
            return collider;
        GD.PushWarning($"{GetPath()}: {collider.Name} должен быть дочерним CollisionShape3D тела с заданной формой.");
        return null;
    }

    private CollisionShape3D? GetCollider(BodyState posture) => posture switch
    {
        BodyState.Crouching => _crouchingCollider ?? _standingCollider,
        BodyState.Lying => _lyingCollider ?? _standingCollider,
        _ => _standingCollider,
    };

    private void TryChangePosture(BodyState requested)
    {
        if (requested == _bodyState)
            return;

        CharacterBody3D body = _body!;
        CollisionShape3D? collider = GetCollider(requested);
        if (collider != null && collider != GetCollider(_bodyState))
        {
            var transform = collider.GlobalTransform;
            if (body.MotionMode == CharacterBody3D.MotionModeEnum.Grounded)
                transform.Origin += body.UpDirection * Mathf.Max(.002f, body.SafeMargin);
            var excluded = new Godot.Collections.Array<Rid> { body.GetRid() };
            foreach (PhysicsBody3D exception in body.GetCollisionExceptions())
                excluded.Add(exception.GetRid());
            using var query = new PhysicsShapeQueryParameters3D
            {
                Shape = collider.Shape,
                Transform = transform,
                CollisionMask = body.CollisionMask,
                Exclude = excluded,
            };
            if (body.GetWorld3D().DirectSpaceState.IntersectShape(query, 1).Count != 0)
                return;
        }

        _bodyState = requested;
        SetColliders(requested);
    }

    // Вызывается только в физическом тике. При повторе команд новая форма нужна до MoveAndSlide.
    private void SetColliders(BodyState posture)
    {
        CollisionShape3D? active = GetCollider(posture);
        if (_standingCollider != null)
            _standingCollider.Disabled = active != _standingCollider;
        if (_crouchingCollider != null)
            _crouchingCollider.Disabled = active != _crouchingCollider;
        if (_lyingCollider != null)
            _lyingCollider.Disabled = active != _lyingCollider;
    }

    private void RefreshInputAuthority()
    {
        int authority = GetMultiplayerAuthority();
        if (_inputAuthority == authority)
            return;

        _inputAuthority = authority;
        _acknowledged = _latestInput = _localSequence = 0;
        _lastRemoteInput = default;
        _timeWithoutInput = InputTimeout;
        _hasRemoteTarget = false;
        if (_serverInputs != null)
            Array.Clear(_serverInputs);
        if (_predictions != null)
            Array.Clear(_predictions);
    }

    private MovementInput ReadRemoteInput(double delta)
    {
        if (_latestInput > _acknowledged)
        {
            ulong oldest = _latestInput >= ServerInputWindow ? _latestInput - ServerInputWindow + 1 : 1;
            ulong first = Math.Max(oldest, _acknowledged + 1);
            int count = (int)(_latestInput - first + 1);
            for (int i = 0; i < count; i++)
            {
                ulong sequence = first + (ulong)i;
                Command command = _serverInputs![(int)(sequence % ServerInputWindow)];
                if (command.Sequence != sequence)
                    continue;

                _acknowledged = sequence;
                _timeWithoutInput = 0;
                _lastRemoteInput = command.Input with { Jump = false };
                return command.Input;
            }
        }

        _timeWithoutInput += delta;
        return _timeWithoutInput < InputTimeout
            ? _lastRemoteInput
            : new MovementInput(Vector3.Zero, Posture: _bodyState);
    }

    private void SendInputs()
    {
        Prediction[] history = _predictions!;
        var packer = BytePackerPool.Rent();
        try
        {
            byte count = 1;
            bool withYaw = history[Slot(_localSequence)].Command.Input.BodyYaw.HasValue;
            while (count < RedundantInputs && (ulong)count < _localSequence)
            {
                ulong previous = _localSequence - count;
                Command previousCommand = history[Slot(previous)].Command;
                if (previousCommand.Sequence != previous)
                    break;
                withYaw |= previousCommand.Input.BodyYaw.HasValue;
                count++;
            }
            packer.WriteByte((byte)(withYaw ? Packet.InputWithYaw : Packet.Input));
            packer.WriteByte(count);
            for (int i = count - 1; i >= 0; i--)
            {
                ulong sequence = _localSequence - (ulong)i;
                Command command = history[Slot(sequence)].Command;
                packer.WriteULong(sequence);
                packer.WriteVector3(command.Input.Direction);
                packer.WriteByte((byte)((byte)command.Input.Posture |
                    (command.Input.Run ? 4 : 0) | (command.Input.Jump ? 8 : 0)));
                if (withYaw)
                    packer.WriteShort(command.Input.BodyYaw is float yaw ? EncodeBodyYaw(yaw) : short.MinValue);
            }
            _network!.ClientSend(this, packer, NetworkManager.NetChannel.Unreliable);
        }
        finally
        {
            BytePackerPool.Return(packer);
        }
    }

    private void ReadInputs(BytePacker packer, bool withYaw)
    {
        if (packer.Remaining < 1)
            return;

        int count = packer.ReadByte();
        int commandBytes = CommandBytes + (withYaw ? sizeof(short) : 0);
        if (count < 1 || count > RedundantInputs || packer.Remaining != count * commandBytes)
            return;

        Command[] queue = _serverInputs ??= new Command[ServerInputWindow];
        for (int i = 0; i < count; i++)
        {
            ulong sequence = packer.ReadULong();
            Vector3 direction = packer.ReadVector3();
            byte flags = packer.ReadByte();
            short yaw = withYaw ? packer.ReadShort() : short.MinValue;
            int posture = flags & 3;
            if (sequence <= _acknowledged || flags > 15 || posture > (int)BodyState.Lying ||
                !direction.IsFinite() || direction.LengthSquared() > 1.01f ||
                _latestInput > sequence && _latestInput - sequence >= ServerInputWindow)
                continue;

            int slot = (int)(sequence % ServerInputWindow);
            if (queue[slot].Sequence >= sequence)
                continue;

            var input = new MovementInput(direction.LimitLength(), (flags & 4) != 0, (BodyState)posture, (flags & 8) != 0)
            {
                BodyYaw = yaw == short.MinValue ? null : yaw * BodyYawStep,
            };
            queue[slot] = new Command(sequence, input);
            _latestInput = Math.Max(_latestInput, sequence);
        }
    }

    public void OnNetworkMessage(int fromPeer, BytePacker packer)
    {
        if (_network == null || packer.Remaining < 1)
            return;

        var type = (Packet)packer.ReadByte();
        if (NetworkManager.IsServer)
        {
            if ((type is Packet.Input or Packet.InputWithYaw) &&
                fromPeer != NetworkManager.ServerId && fromPeer == GetMultiplayerAuthority())
            {
                RefreshInputAuthority();
                ReadInputs(packer, type == Packet.InputWithYaw);
            }
        }
        else if (type == Packet.State && fromPeer == NetworkManager.ServerId && packer.Remaining == StateBytes)
        {
            QueueSnapshot(ReadState(packer));
        }
    }

    private void QueueSnapshot(State state)
    {
        BodyFrame frame = state.Frame;
        if (_lastSnapshotTick is ulong last && state.Tick <= last ||
            _pendingSnapshot is State pending && state.Tick <= pending.Tick ||
            !frame.Position.IsFinite() || !frame.Rotation.IsFinite() ||
            frame.Rotation.LengthSquared() is < .99f or > 1.01f ||
            !frame.Velocity.IsFinite() || frame.Posture > BodyState.Lying || frame.Motion > MotionState.Lying)
            return;

        _pendingSnapshot = state;
    }

    private void BroadcastState()
    {
        var packer = BytePackerPool.Rent();
        try
        {
            packer.WriteByte((byte)Packet.State);
            WriteState(packer);
            _network!.ServerBroadcast(this, packer, NetworkManager.NetChannel.Unreliable);
        }
        finally
        {
            BytePackerPool.Return(packer);
        }
    }

    private void Reconcile(State state, float delta)
    {
        Prediction[] history = _predictions!;
        _lastSnapshotTick = state.Tick;
        BodyFrame frame = state.Frame;
        Vector3 before = _body!.GlobalPosition;
        ulong count = _localSequence >= state.Acknowledged ? _localSequence - state.Acknowledged : 0;
        Prediction confirmed = history[Slot(state.Acknowledged)];
        if (state.Acknowledged != 0 && confirmed.Command.Sequence == state.Acknowledged &&
            FramesMatch(confirmed.Result, frame))
            return;

        ApplyFrame(frame);
        if (count < HistorySize &&
            (count == 0 || history[Slot(state.Acknowledged + 1)].Command.Sequence == state.Acknowledged + 1))
        {
            for (ulong i = 1; i <= count; i++)
            {
                ulong sequence = state.Acknowledged + i;
                int slot = Slot(sequence);
                Command command = history[slot].Command;
                if (command.Sequence != sequence)
                    break;
                Simulate(command.Input, delta);
                history[slot] = new Prediction(command, CaptureFrame());
            }
        }
        _localSequence = Math.Max(_localSequence, state.Acknowledged);

        if (before.DistanceTo(_body.GlobalPosition) >= TeleportDistance)
            _body.ResetPhysicsInterpolation();
    }

    private void InterpolateRemote(double delta)
    {
        if (_pendingSnapshot is State state)
        {
            _pendingSnapshot = null;
            BodyFrame frame = state.Frame;
            if (!_hasRemoteTarget || _body!.GlobalPosition.DistanceTo(frame.Position) >= TeleportDistance)
            {
                ApplyFrame(frame);
                _body!.ResetPhysicsInterpolation();
                _remoteFrom = frame;
            }
            else
            {
                _remoteFrom = CaptureFrame();
                ApplyFrameProperties(frame);
            }
            _hasRemoteTarget = true;
            _remoteTarget = frame;
            _remoteDuration = SnapshotInterval * 1.5;
            _remoteElapsed = 0;
            _lastSnapshotTick = state.Tick;
        }

        if (!_hasRemoteTarget)
            return;

        _remoteElapsed = Math.Min(_remoteElapsed + delta, _remoteDuration);
        float weight = (float)(_remoteElapsed / _remoteDuration);
        ApplyTransform(_remoteFrom.Position.Lerp(_remoteTarget.Position, weight),
            _remoteFrom.Rotation.Slerp(_remoteTarget.Rotation, weight).Normalized());
    }

    private static bool FramesMatch(BodyFrame a, BodyFrame b) =>
        a.Position.DistanceSquaredTo(b.Position) < .02f * .02f &&
        a.Velocity.DistanceSquaredTo(b.Velocity) < .1f * .1f &&
        Mathf.Abs(a.Rotation.Dot(b.Rotation)) > .9999f &&
        a.Posture == b.Posture && a.Motion == b.Motion && a.Grounded == b.Grounded;

    private BodyFrame CaptureFrame()
    {
        CharacterBody3D body = _body!;
        return new BodyFrame(body.GlobalPosition, body.GlobalBasis.Orthonormalized().GetRotationQuaternion(),
            body.Velocity, _bodyState, _motionState, _grounded);
    }

    private void ApplyFrame(BodyFrame frame)
    {
        ApplyTransform(frame.Position, frame.Rotation);
        ApplyFrameProperties(frame);
    }

    private void ApplyTransform(Vector3 position, Quaternion rotation)
    {
        CharacterBody3D body = _body!;
        Basis basis = new Basis(rotation).ScaledLocal(body.GlobalBasis.Scale);
        body.GlobalTransform = new Transform3D(basis, position);
    }

    private void ApplyFrameProperties(BodyFrame frame)
    {
        _body!.Velocity = frame.Velocity;
        if (_bodyState != frame.Posture)
            SetColliders(frame.Posture);
        _bodyState = frame.Posture;
        _motionState = frame.Motion;
        _grounded = frame.Grounded;
    }

    private void WriteState(BytePacker packer)
    {
        BodyFrame frame = _body == null ? new BodyFrame(Vector3.Zero, Quaternion.Identity,
            Vector3.Zero, BodyState.Idle, MotionState.Idle, false) : CaptureFrame();
        packer.WriteULong(_serverTick);
        packer.WriteULong(_acknowledged);
        packer.WriteVector3(frame.Position);
        packer.WriteQuaternion(frame.Rotation);
        packer.WriteVector3(frame.Velocity);
        packer.WriteByte((byte)frame.Posture);
        packer.WriteByte((byte)frame.Motion);
        packer.WriteBool(frame.Grounded);
    }

    private static State ReadState(BytePacker packer) => new(packer.ReadULong(), packer.ReadULong(),
        new BodyFrame(packer.ReadVector3(), packer.ReadQuaternion(), packer.ReadVector3(),
            (BodyState)packer.ReadByte(), (MotionState)packer.ReadByte(), packer.ReadBool()));

    private double SnapshotInterval => 1.0 / Math.Clamp(SnapshotRate, 1, 40);
    private static int Slot(ulong sequence) => (int)(sequence % HistorySize);

    public void LevelObjectCreate(Level level, NetworkId id, NetworkRegion network)
    {
        _network = network;
        _inputAuthority = 0;
        _serverTick = 0;
        _lastSnapshotTick = null;
        _snapshotTime = 0;
        _pendingSnapshot = null;
        NetworkReplicator.AddObject(this, id);
    }

    public void LevelObjectDestroy(Level level) => DetachNetwork();

    private void DetachNetwork()
    {
        if (_network != null)
            NetworkReplicator.RemoveObject(this);
        _network = null;
        _pendingSnapshot = null;
    }

    public void SnapshotNetworkWrite(BytePacker packer) => WriteState(packer);
    public void SnapshotNetworkRead(BytePacker packer) => QueueSnapshot(ReadState(packer));
    public void SnapshotSave(TagCompound tagCompound) {}
    public void SnapshotLoad(TagCompound tagCompound) {}
}
