using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using NinjaSlayer.Relics;
using STS2RitsuLib.Patching.Models;

namespace NinjaSlayer.Code.Patches;

public sealed class LanCableCardRemovalPatch : IPatchMethod
{
    public static string PatchId => "ninjaslayer_lan_cable_card_removal_restock";

    public static string Description =>
        "Keep merchant card removal available indefinitely when the player owns LanCableRelic.";

    public static bool IsCritical => true;

    public static ModPatchTarget[] GetTargets() =>
        [new(typeof(MerchantCardRemovalEntry), nameof(MerchantCardRemovalEntry.SetUsed), Type.EmptyTypes)];

    public static bool Prefix(Player ____player) =>
        ____player.GetRelic<LanCableRelic>() == null
        || !Hook.ShouldAllowMerchantCardRemoval(____player.RunState, ____player);
}
