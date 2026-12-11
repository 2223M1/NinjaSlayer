using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using NinjaSlayer.Content;
using NinjaSlayer.Relics;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Scaffolding.Content.Patches;

namespace NinjaSlayer.Powers;

[RegisterPower]
public sealed class SteelGrapplingClawStrengthDownPower : TemporaryStrengthPower, IModPowerAssetOverrides
{
    public PowerAssetProfile AssetProfile => NinjaSlayerPowerAssets.Named(nameof(GrapplingHookStrengthDownPower));
    public string? CustomIconPath => AssetProfile.IconPath;
    public string? CustomBigIconPath => AssetProfile.BigIconPath;

    public override AbstractModel OriginModel => ModelDb.Relic<SteelGrapplingClawRelic>();

    protected override bool IsPositive => false;
}
