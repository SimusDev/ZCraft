using ZCraft.Source.Entity;
using ZCraft.Source.Networking;

namespace ZCraft.Source.World.Item;

public class ItemBehaviorContext
{
    public ItemHolderComponent ItemHolder => _itemHolder; // 🙌
    public Level Level => _level;
    public NetworkRegion Network => _network;
    public int NetworkAuthority => _itemHolder.GetMultiplayerAuthority();
    public Godot.Node EntityRoot => _itemHolder.EntityRoot;

    public ItemStack ItemStack => _itemHolder.GetHeldItemStack();

    public bool IsServer => NetworkManager.IsServer; 

    private ItemHolderComponent _itemHolder;
    private Level _level;
    private NetworkRegion _network;
    public bool Active = true;

    public ItemBehaviorContext(ItemHolderComponent itemHolder, Level level,  NetworkRegion network)
    {
        _itemHolder = itemHolder;
        _level = level;
        _network = network;
    }

}
