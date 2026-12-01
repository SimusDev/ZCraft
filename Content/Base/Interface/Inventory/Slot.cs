using Godot;
using ZCraft.Content.Base.Items.Components;
using ZCraft.Source.World.Item;

namespace ZCraft.Source.Content.Base.Interface.Inventory;

public partial class Slot : Panel
{
	[Export] private TextureRect _iconTexture;
	[Export] private Label _quantityLabel;

	private Color _defaultSelfModulate;
	private Color _selectedSelfModulate;

    public override void _EnterTree()
	{
		_defaultSelfModulate = SelfModulate;
		_selectedSelfModulate = new Color(1, 1, 1, 1);
	}

	#nullable enable
	public void UpdateRender(ItemStack? itemStack)
	{
		_quantityLabel.Visible = itemStack != null;

		if (itemStack == null)
		{
			_iconTexture.Texture = null;
			return;
		}

		_quantityLabel.Text = itemStack.GetQuantity().ToString();

		Item item = itemStack.ResolveItem();
		var comps = item.GetClientComponents<UIIconLayerClientItemComponent>();
		if (comps == null)
			return;
		
		foreach(UIIconLayerClientItemComponent comp in comps)
		{
			_iconTexture.Texture = comp.Texture;
			_iconTexture.Modulate = comp.Color;
		}

	}

	public void SetSelected(bool value)
	{
		if (value)
			SelfModulate = _selectedSelfModulate;
		else
			SelfModulate = _defaultSelfModulate;
	}

	#nullable disable
}
