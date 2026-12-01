#nullable enable

using Godot;
using ZCraft.Content.Base.Prefabs.Entities.Player.VisualsBase;

namespace ZCraft.AIGenerated;

public partial class FirstPersonPreview : Node3D
{
	private static readonly StringName[] Clips = ["axe_swing", "sword_swing", "pickaxe_swing", "drill_use", "chainsaw_use"];
	private static readonly string[] ToolNames = ["Железный топор", "Железный меч", "Железная кирка", "Электробур", "Электропила"];
	private static readonly float[] ToolScales = [.74f, .67f, .72f, .66f, .66f];

	[Export] private PackedScene[] Tools { get; set; } = [];

	private FirstPersonHands _hands = null!;
	private Label _current = null!;
	private Node3D? _tool;
	private int _selected;

	public override void _Ready()
	{
		_hands = GetNode<FirstPersonHands>("Viewmodel/Frame/Viewport/Hands");
		_current = GetNode<Label>("Interface/Panel/Padding/Rows/Selected");
		_hands.Animator.AnimationFinished += clip =>
		{
			if (clip == Clips[_selected] && _selected < 3)
				_hands.Animator.Play("idle", .06);
		};
		ShowTool(0);
		_hands.Animator.Play("idle");
	}

	public void SelectTool(int index)
	{
		ShowTool(index);
		Replay();
	}

	public void Replay()
	{
		_hands.Animator.Stop();
		_hands.Animator.Play(Clips[_selected]);
		_hands.Animator.Advance(0);
	}

	public void SelectArms(int style) => _hands.Arms = (BlockCharacter.ArmStyle)style;

	private void ShowTool(int index)
	{
		_selected = index;
		if (_tool != null)
		{
			_tool.GetParent().RemoveChild(_tool);
			_tool.QueueFree();
		}
		_tool = Tools[index].Instantiate<Node3D>();
		var marker = _tool.GetNode<Marker3D>("Grip");
		float scale = ToolScales[index];
		var transform = new Transform3D(Basis.Identity.Scaled(Vector3.One * scale), Vector3.Zero);
		_tool.Transform = transform * marker.Transform.AffineInverse();
		_hands.RightGrip.AddChild(_tool);
		_current.Text = ToolNames[index];
	}
}
