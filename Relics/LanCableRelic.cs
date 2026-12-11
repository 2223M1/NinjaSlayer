using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace NinjaSlayer.Relics;

public sealed class LanCableRelic : NinjaSlayerRelicTemplate
{
    private const int FixedCardRemovalGold = 75;
    private int _lastFreePurchaseTotalFloor = -1;

    public override RelicRarity Rarity => RelicRarity.Ancient;
    public override bool IsAllowedInShops => false;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DynamicVar("Gold", FixedCardRemovalGold)];

    [SavedProperty]
    public int LastFreePurchaseTotalFloor
    {
        get => _lastFreePurchaseTotalFloor;
        set
        {
            AssertMutable();
            _lastFreePurchaseTotalFloor = value;
        }
    }

    private bool HasFreePurchaseInCurrentShop =>
        Owner?.RunState is { CurrentRoom: MerchantRoom } runState
        && LastFreePurchaseTotalFloor != runState.TotalFloor;

    public override decimal ModifyMerchantPrice(Player player, MerchantEntry entry, decimal cost)
    {
        if (player != Owner)
        {
            return cost;
        }

        if (HasFreePurchaseInCurrentShop)
        {
            return 0m;
        }

        return entry is MerchantCardRemovalEntry ? DynamicVars["Gold"].BaseValue : cost;
    }

    public override Task AfterItemPurchased(Player player, MerchantEntry itemPurchased, int goldSpent)
    {
        if (player == Owner && HasFreePurchaseInCurrentShop)
        {
            Flash();
            LastFreePurchaseTotalFloor = Owner.RunState.TotalFloor;
        }

        return Task.CompletedTask;
    }
}
