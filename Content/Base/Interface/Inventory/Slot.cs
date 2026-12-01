using Godot;
using ZCraft.Content.Base.Items.Components;
using ZCraft.Source.World.Item;

namespace ZCraft.Source.Content.Base.Interface.Inventory;

public partial class Slot : Control
{
	[Export] private TextureRect _iconTexture;
	[Export] private Label _quantityLabel;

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

	#nullable disable
}
