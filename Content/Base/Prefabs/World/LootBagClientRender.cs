#nullable enable

using Godot;
using ZCraft.Content.Base.Items.Components;

namespace ZCraft.Content.Base.Prefabs.World;

[Tool]
public partial class LootBagClientRender : Node3D
{
	private const float IconSize = .133f;

	private Sprite3D? _sprite;
	private Texture2D? _itemIcon;
	private Color _iconTint = Colors.White;

	[Export]
	public Texture2D? ItemIcon
	{
		get => _itemIcon;
		set
		{
			_itemIcon = value;
			RefreshIcon();
		}
	}

	[Export]
	public Color IconTint
	{
		get => _iconTint;
		set
		{
			_iconTint = value;
			RefreshIcon();
		}
	}

	public override void _Ready()
	{
		_sprite = GetNode<Sprite3D>("Icon");
		RefreshIcon();
	}

	private void RefreshIcon()
	{
		if (_sprite == null)
			return;

		_sprite.Texture = _itemIcon;
		_sprite.Modulate = _iconTint;

		var size = _itemIcon?.GetSize() ?? Vector2.Zero;
		float longestSide = Mathf.Max(size.X, size.Y);
		_sprite.Visible = size.X > 0 && size.Y > 0;
		if (_sprite.Visible)
			_sprite.PixelSize = IconSize / longestSide;
	}
}
