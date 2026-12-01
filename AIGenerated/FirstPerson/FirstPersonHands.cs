#nullable enable

using Godot;
using ZCraft.Content.Base.Prefabs.Entities.Player.VisualsBase;

namespace ZCraft.AIGenerated;

[Tool]
public partial class FirstPersonHands : Node3D
{
	private Texture2D? _texture;
	private BlockCharacter.ArmStyle _arms;
	private MeshInstance3D? _mesh;
	private StandardMaterial3D? _skin;
	private StandardMaterial3D? _sleeves;

	[Export]
	public Texture2D? SkinTexture
	{
		get => _texture;
		set => ApplySkin(value, _arms);
	}

	[Export]
	public BlockCharacter.ArmStyle Arms
	{
		get => _arms;
		set => ApplySkin(_texture, value);
	}

	[ExportGroup("Rig Resources")]
	[Export] private ArrayMesh ClassicMesh { get; set; } = null!;
	[Export] private ArrayMesh SlimMesh { get; set; } = null!;
	[Export] private ArrayMesh LegacyMesh { get; set; } = null!;
	[Export] private Texture2D DefaultClassicSkin { get; set; } = null!;
	[Export] private Texture2D DefaultSlimSkin { get; set; } = null!;

	public AnimationPlayer Animator => GetNode<AnimationPlayer>("AnimationPlayer");
	public Marker3D RightGrip => GetNode<Marker3D>("RightGrip");

	public override void _Ready()
	{
		_mesh = GetNode<MeshInstance3D>("Skeleton3D/Arms");
		_skin = CreateMaterial(BaseMaterial3D.TransparencyEnum.Disabled);
		_sleeves = CreateMaterial(BaseMaterial3D.TransparencyEnum.AlphaScissor);
		RefreshSkin();
	}

	public bool ApplySkin(Texture2D? texture, BlockCharacter.ArmStyle arms)
	{
		if (texture != null && !IsSkinSize(texture.GetWidth(), texture.GetHeight()))
		{
			GD.PushWarning("FirstPersonHands поддерживает скины 64×64, 128×128 и 64×32.");
			return false;
		}

		_texture = texture;
		_arms = arms;
		RefreshSkin();
		return true;
	}

	private void RefreshSkin()
	{
		if (_mesh == null || _skin == null || _sleeves == null)
			return;

		bool slim = _arms == BlockCharacter.ArmStyle.Slim;
		Texture2D texture = _texture ?? (slim ? DefaultSlimSkin : DefaultClassicSkin);
		bool legacy = texture.GetHeight() == 32;
		_mesh.Mesh = legacy ? LegacyMesh : slim ? SlimMesh : ClassicMesh;
		_skin.AlbedoTexture = texture;
		_mesh.SetSurfaceOverrideMaterial(0, _skin);
		if (!legacy)
		{
			_sleeves.AlbedoTexture = texture;
			_mesh.SetSurfaceOverrideMaterial(1, _sleeves);
		}
	}

	private static bool IsSkinSize(int width, int height) =>
		(width == 64 && (height == 64 || height == 32)) || (width == 128 && height == 128);

	private static StandardMaterial3D CreateMaterial(BaseMaterial3D.TransparencyEnum transparency) => new()
	{
		Transparency = transparency,
		AlphaScissorThreshold = 0.5f,
		TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
		Roughness = 0.94f
	};
}
