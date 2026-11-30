#nullable enable

using Godot;

namespace ZCraft.Source.Content.Base.Interface.Survival;

[Tool]
public partial class SurvivalMeter : Range
{
	private const float IconSize = 14;
	private const float BarStart = 22;
	private const float BarHeight = 6;
	private static readonly Color TrackColor = new("323b34");

	private Texture2D? _icon;
	private Color _accent = new("be6554");

	[Export]
	public Texture2D? Icon
	{
		get => _icon;
		set
		{
			_icon = value;
			QueueRedraw();
		}
	}

	[Export]
	public Color Accent
	{
		get => _accent;
		set
		{
			_accent = value;
			QueueRedraw();
		}
	}

	public override void _Ready()
	{
		ValueChanged += OnValueChanged;
		Changed += QueueRedraw;
		Resized += QueueRedraw;
	}

	private void OnValueChanged(double value) => QueueRedraw();

	public override void _Draw()
	{
		if (Icon != null)
			DrawTextureRect(Icon, new Rect2(0, Mathf.Floor((Size.Y - IconSize) * .5f), IconSize, IconSize), false);

		var bar = new Rect2(BarStart, Mathf.Floor((Size.Y - BarHeight) * .5f),
			Mathf.Max(0, Mathf.Floor(Size.X) - BarStart), BarHeight);
		DrawRect(bar, TrackColor);

		double ratio = MaxValue > MinValue ? Ratio : 0;
		if (double.IsFinite(ratio) && ratio > 0)
		{
			bar.Size = new Vector2(Mathf.Round(bar.Size.X * (float)System.Math.Min(ratio, 1)), BarHeight);
			DrawRect(bar, Accent);
		}
	}
}
