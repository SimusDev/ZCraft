using System;
using Godot;
using ZCraft.Content.Base.Events;
using ZCraft.Source.Networking;
using ZCraft.Source.Scenes;
using ZCraft.Source.Serialization;
using ZCraft.Source.UI;
using ZCraft.Source.World.Environment.Explosion;

namespace ZCraft.Source.World.Player;

[GlobalClass]
public partial class PlayerComponent : Node, ILevelObject, INetworkReplicationObject
{
	[Export] public Node RootNode;

    private static PlayerComponent _local;

    enum PacketType {}

    public Level Level;

    #nullable enable
    public static PlayerComponent? GetLocal() => _local;
    #nullable disable

	public override void _Ready()
    {
        PlayerEvents.PlayerSpawned?.Invoke(this);

        if (NetworkManager.IsServer)
        {
            SetProcessInput(false);
            return;
        }

        bool isAuth = IsMultiplayerAuthority();
        SetProcessInput(isAuth);
        SetProcess(isAuth);

        if (isAuth)
        {
            _local = this;
            PlayerEvents.LocalPlayerSpawned?.Invoke(this);
        }
    }

    public override void _ExitTree()
    {
        if (IsMultiplayerAuthority())
        {
            PlayerEvents.LocalPlayerDespawned?.Invoke(this);
            _local = null;
        }

        PlayerEvents.PlayerDespawned?.Invoke(this);
    }

    public override void _Process(double delta)
    {
        if (Input.IsActionJustPressed("mainmenu_hotkey"))
        {
            MainMenu menu = MainMenu.Get();

            if (menu != null)
            {
                CanvasLayer canvas = menu.GetParent<CanvasLayer>();

                if (canvas.Visible)
                {
                    canvas.Hide();
                }
                else
                {
                    canvas.Show();
                }
            }
        }
    }
	public void LevelObjectCreate(Level level, NetworkId id, NetworkRegion network)
    {
        Level = level;
        NetworkReplicator.AddObject(this, id);
    }

	public void LevelObjectDestroy(Level level)
    {
        Level = null;
        NetworkReplicator.RemoveObject(this);
    }

	public void SnapshotLoad(TagCompound tagCompound) {}
	public void SnapshotSave(TagCompound tagCompound) {}

	public void SnapshotNetworkRead(BytePacker packer)
	{
		int auth = packer.ReadInt();
        SetMultiplayerAuthority(auth, false);
		RootNode.SetMultiplayerAuthority(auth);
	}

	public void SnapshotNetworkWrite(BytePacker packer)
	{
		packer.WriteInt(RootNode.GetMultiplayerAuthority());
	}

    public override void _Input(InputEvent @event)
    {

    }

    public void OnNetworkMessage(int fromPeer, BytePacker packer)
    {

    }
}
