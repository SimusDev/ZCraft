#nullable enable

using Godot;

namespace ZCraft.Content.Base.Prefabs.Particles.Impacts;

public partial class SurfaceImpactVfx : Node3D
{
	[Signal] public delegate void FinishedEventHandler();

	[Export] public bool Autoplay { get; set; } = true;
	[Export] public bool FreeOnFinish { get; set; } = true;

	private CpuParticles3D _debris = null!;
	private CpuParticles3D _dust = null!;
	private bool _autoplayPending;
	private bool _playing;
	private bool _debrisFinished;
	private bool _dustFinished;

	public override void _Ready()
	{
		_debris = GetNode<CpuParticles3D>("Debris");
		_dust = GetNode<CpuParticles3D>("Dust");
		_debris.Finished += () => OnLayerFinished(_debris);
		_dust.Finished += () => OnLayerFinished(_dust);

		if (Autoplay)
		{
			_autoplayPending = true;
			CallDeferred(MethodName.PlayIfPending);
		}
	}

	public void PlayAt(Vector3 hitPosition, Vector3 hitNormal)
	{
		Vector3 normal = hitNormal.IsFinite() && hitNormal.LengthSquared() > .0001f
			? hitNormal.Normalized() : Vector3.Up;
		Vector3 reference = Mathf.Abs(normal.Dot(Vector3.Forward)) > .98f
			? Vector3.Right : Vector3.Forward;
		Vector3 right = normal.Cross(reference).Normalized();
		GlobalTransform = new Transform3D(new Basis(right, normal, right.Cross(normal)), hitPosition + normal * .025f);
		Play();
	}

	public void Play()
	{
		_autoplayPending = false;
		_playing = true;
		_debrisFinished = false;
		_dustFinished = false;
		_debris.Restart();
		_dust.Restart();
	}

	private void PlayIfPending()
	{
		if (_autoplayPending)
			Play();
	}

	private void OnLayerFinished(CpuParticles3D layer)
	{
		if (!_playing)
			return;

		if (layer == _debris)
			_debrisFinished = true;
		else
			_dustFinished = true;

		if (!_debrisFinished || !_dustFinished)
			return;

		_playing = false;
		EmitSignal(SignalName.Finished);
		if (FreeOnFinish && !_playing)
			QueueFree();
	}
}
