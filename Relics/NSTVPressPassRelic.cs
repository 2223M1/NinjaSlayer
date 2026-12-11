using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using NinjaSlayer.Code.Patches;

namespace NinjaSlayer.Relics;

public sealed class NSTVPressPassRelic : NinjaSlayerRelicTemplate
{
    public override RelicRarity Rarity => RelicRarity.Ancient;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new CardsVar(ReporterPassEventOptionPatch.CardsToUpgrade)];
}
