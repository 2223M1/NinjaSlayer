using Godot;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Runs;
using NinjaSlayer.Content;
using NinjaSlayer.Relics;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace NinjaSlayer.Ancients;

[RegisterActAncient(typeof(Glory))]
public sealed class NancyLee : ModAncientEventTemplate
{
    public override bool IsAllowed(IRunState runState) =>
        NinjaSlayerContentAccess.HasNinjaSlayer(runState);

    public override Color ButtonColor => new(0.05f, 0.02f, 0.08f, 0.65f);
    public override Color DialogueColor => new("5B1B3C");

    public override EventAssetProfile AssetProfile => new(
        BackgroundScenePath: "res://NinjaSlayer/scenes/ancients/nancy_lee.tscn"
    );

    public override AncientEventPresentationAssetProfile AncientPresentationAssetProfile => new(
        MapIconPath: "res://NinjaSlayer/images/ancients/NancyLeeMapIcon.png",
        MapIconOutlinePath: "res://NinjaSlayer/images/ancients/NancyLeeMapIcon_outline.png",
        RunHistoryIconPath: "res://NinjaSlayer/images/ancients/NancyLeeRunHistoryIcon.png",
        RunHistoryIconOutlinePath: "res://NinjaSlayer/images/ancients/NancyLeeRunHistoryIcon_outline.png"
    );

    private IReadOnlyList<EventOption> Pool1 => [
        CreateModRelicOption<IrcTerminalRelic>(),
        CreateModRelicOption<MotherUNIXAccessKeyRelic>(),
        CreateModRelicOption<CarbonKeyboardRelic>()
    ];

    private IReadOnlyList<EventOption> Pool2 => [
        CreateModRelicOption<DataCassetteRelic>(),
        CreateModRelicOption<NSTVPressPassRelic>(),
        CreateModRelicOption<ZazenDrinkBandolierRelic>()
    ];

    private IReadOnlyList<EventOption> Pool3 => [
        CreateModRelicOption<NancysElectronicSunglassesRelic>(),
        CreateModRelicOption<AdhesiveEMPMineRelic>(),
        CreateModRelicOption<DerringerRelic>(),
        CreateModRelicOption<LanCableRelic>()
    ];

    public override IEnumerable<EventOption> AllPossibleOptions => [.. Pool1, .. Pool2, .. Pool3];

    protected override AncientDialogueSet DefineDialogues() => new()
    {
        FirstVisitEverDialogue = new AncientDialogue("", "", ""),
        CharacterDialogues = [],
        AgnosticDialogues =
        [
            new AncientDialogue("", "", ""),
            new AncientDialogue("", "", "")
        ]
    };

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() => [
        Rng.NextItem(Pool1)!,
        Rng.NextItem(Pool2)!,
        Rng.NextItem(Pool3)!
    ];
}
