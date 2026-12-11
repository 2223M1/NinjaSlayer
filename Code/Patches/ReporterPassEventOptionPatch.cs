using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using NinjaSlayer.Relics;
using NinjaSlayer.Events;
using STS2RitsuLib.Patching.Models;

namespace NinjaSlayer.Code.Patches;

public sealed class ReporterPassEventOptionPatch : IPatchMethod
{
    internal const int CardsToUpgrade = 2;
    private const string RecordOptionKey = "NINJA_SLAYER_REPORTER_PASS_RECORD";
    private const string RelicLocPrefix = "NINJA_SLAYER_RELIC_NSTV_PRESS_PASS_RELIC";
    private static readonly MethodInfo SetEventFinished =
        AccessTools.Method(typeof(EventModel), "SetEventFinished", [typeof(LocString)])
        ?? throw new MissingMethodException(typeof(EventModel).FullName, "SetEventFinished");

    public static string PatchId => "ninjaslayer_reporter_pass_event_option";

    public static string Description => "Inject NSTVPressPassRelic record option into events.";

    public static bool IsCritical => true;

    public static ModPatchTarget[] GetTargets() =>
        [new(typeof(EventModel), "SetEventState", [typeof(LocString), typeof(IEnumerable<EventOption>)])];

    public static void Prefix(EventModel __instance, ref IEnumerable<EventOption> eventOptions)
    {
        if (__instance is TheArchitect || __instance.Owner?.GetRelic<NSTVPressPassRelic>() == null ||
            __instance.IsFinished || eventOptions == null)
        {
            return;
        }

        List<EventOption> options = eventOptions.ToList();
        if (options.Count == 0 || options.Any(option => option.TextKey == RecordOptionKey))
        {
            return;
        }

        options.Add(CreateRecordOption(__instance));
        eventOptions = options;
    }

    private static EventOption CreateRecordOption(EventModel eventModel)
    {
        return new EventOption(
            eventModel,
            () => Record(eventModel),
            new LocString("relics", $"{RelicLocPrefix}.record.title"),
            new LocString("relics", $"{RelicLocPrefix}.record.description"),
            RecordOptionKey,
            Array.Empty<IHoverTip>()
        );
    }

    private static async Task Record(EventModel eventModel)
    {
        eventModel.Owner?.GetRelic<NSTVPressPassRelic>()?.Flash();

        if (eventModel.Owner != null)
        {
            IEnumerable<CardModel> cards = PileType.Deck.GetPile(eventModel.Owner).Cards
                .Where(card => card?.IsUpgradable ?? false)
                .ToList()
                .StableShuffle(eventModel.Rng)
                .Take(CardsToUpgrade);

            foreach (CardModel card in cards)
            {
                CardCmd.Upgrade(card, CardPreviewStyle.EventLayout);
            }
        }

        SetEventFinished.Invoke(
            eventModel,
            [new LocString("relics", $"{RelicLocPrefix}.record.done")]);
        if (eventModel is TheMovingJungleEvent jungle)
            await jungle.CompleteRecordedChoice();
    }
}
