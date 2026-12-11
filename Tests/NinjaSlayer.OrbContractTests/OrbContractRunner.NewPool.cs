using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using NinjaSlayer.Cards.Standard;
using NinjaSlayer.Code.Commands;
using NinjaSlayer.Powers;

namespace NinjaSlayer.OrbContractTests;

public partial class OrbContractRunner
{
    private static async Task VerifyNewCardInteractions()
    {
        MegaCrit.Sts2.Core.Context.LocalContext.NetId = 1;
        MegaCrit.Sts2.Core.Saves.SaveManager.Instance.InitSettingsDataForTest();
        MegaCrit.Sts2.Core.Saves.SaveManager.Instance.InitPrefsDataForTest();
        await VerifyCardPresentation();
        AccessTools.Property(typeof(MegaCrit.Sts2.Core.Runs.RunManager), "NetService").SetValue(
            MegaCrit.Sts2.Core.Runs.RunManager.Instance, new MegaCrit.Sts2.Core.Multiplayer.NetSingleplayerGameService());
        await VerifyScryAndSly();
        await VerifyMotherUnixBeforeDraw();
        await VerifyBalanceV0216();
        await VerifyBalanceV0217();
        await VerifyBoardV115();
        await VerifyStatusCards();
        await VerifyTeaAndChop();
        await VerifyTileBreakingPunch();
        await VerifyTemporaryStats();
        await VerifyDamageSourceMatrix();
        await VerifyNativeAimVolleys();
        await VerifyTurnAndSelectionEffects();
    }

    private static async Task VerifyCardPresentation()
    {
        MegaCrit.Sts2.Core.Localization.LocManager.Initialize();
        string localizationRoot = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../../NinjaSlayer/localization"));
        foreach (string language in new[] { "eng", "zhs" })
        {
            MegaCrit.Sts2.Core.Localization.LocManager.Instance.SetLanguage(language);
            foreach (string table in new[] { "cards", "powers", "card_keywords", "characters", "relics", "static_hover_tips" })
                MegaCrit.Sts2.Core.Localization.LocManager.Instance.GetTable(table).MergeWith(
                    System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(
                        System.IO.File.ReadAllText(Path.Combine(localizationRoot, language, table + ".json")))!);
            using var combat = new OrbCombat();
            foreach (Type type in typeof(ReadAhead).Assembly.GetTypes().Where(type => !type.IsAbstract && typeof(CardModel).IsAssignableFrom(type)))
            {
                CardModel card = ModelDb.GetById<CardModel>(ModelDb.GetId(type)).ToMutable();
                card.Owner = combat.Player;
                _ = card.GetDescriptionForPile(PileType.None);
                if (_hasPresentationResources) VerifyHoverTipText(card);
                if (!card.IsUpgradable) continue;
                card.UpgradeInternal();
                _ = card.GetDescriptionForPile(PileType.None);
                if (_hasPresentationResources) VerifyHoverTipText(card);
            }
            if (_hasPresentationResources)
            {
                VerifyCharacterText();
                VerifyHoverTips(combat);
            }
            await VerifyDynamicCardNumbers();
        }
        VerifyArchitectDialogueText();
        GD.Print("PASS bilingual base/upgraded card descriptions");
        if (_hasPresentationResources)
            GD.Print("PASS mechanism tips, generated previews and native event text");
    }

    private static async Task VerifyDynamicCardNumbers()
    {
        foreach (bool upgraded in new[] { false, true })
        {
            using (var normal = new OrbCombat())
            {
                int hp = normal.Enemy.CurrentHp;
                await CardCmd.AutoPlay(Choice, AddCard<MotionAndStillness>(normal, upgraded: upgraded), normal.Enemy);
                Require(normal.Enemy.CurrentHp == hp - (upgraded ? 12 : 8), "Motion and Stillness damage must match its card face.");
            }
            using (var showcase = new OrbCombat())
            {
                var kick = AddCard<HalfMoonCompassKick>(showcase, upgraded: upgraded);
                string HitCounter(PileType pile) => System.Text.RegularExpressions.Regex.Replace(
                    kick.GetDescriptionForPile(pile), @"\[[^\]]*\]", "").Split('\n')[^1].Trim();
                Require(HitCounter(PileType.Hand) is "(Hits 1 time)" or "（命中1次）", $"Half-Moon initial counter: {HitCounter(PileType.Hand)}");
                AddCard<Chado>(showcase);
                using var selection = UseCardSelector(new SelectCards(options => options.OfType<Chado>().Take(1)));
                await CardCmd.AutoPlay(Choice, kick, null);
                Require(HitCounter(PileType.Discard) is "(Hits 2 times)" or "（命中2次）", $"Half-Moon discard counter: {HitCounter(PileType.Discard)}");
            }
            using var combat = new OrbCombat();
            var palm = AddCard<PalmThrust>(combat, upgraded: upgraded);
            var adjustment = AddCard<MotionAndStillness>(combat, upgraded: upgraded);
            var judge = AddCard<ReadAhead>(combat, upgraded: upgraded);
            var storm = AddCard<StormFist>(combat, upgraded: upgraded);
            AddCard<Chado>(combat, PileType.Exhaust);

            void Expect(CardModel card, int expected, bool block = false)
            {
                card.UpdateDynamicVarPreview(CardPreviewMode.Normal, combat.Enemy, card.DynamicVars);
                string text = System.Text.RegularExpressions.Regex.Replace(
                    card.GetDescriptionForPile(PileType.Hand, combat.Enemy), @"\[[^\]]*\]", "");
                string pattern = block ? @"(?:获得|Gain\s+)(\d+)" : @"(?:造成|Deal\s+)(\d+)";
                var match = System.Text.RegularExpressions.Regex.Match(text, pattern);
                Require(match.Success && int.Parse(match.Groups[1].Value) == expected,
                    $"{card.Id} must display {expected} {(block ? "block" : "damage")}, upgraded={upgraded}: {text}");
            }

            await PowerCmd.Apply<StrengthPower>(Choice, combat.Player.Creature, 3, combat.Player.Creature, null);
            await PowerCmd.Apply<DexterityPower>(Choice, combat.Player.Creature, 2, combat.Player.Creature, null);
            Expect(palm, 9);
            Expect(adjustment, upgraded ? 15 : 11);
            Expect(judge, 6, block: true);
            Expect(storm, upgraded ? 9 : 8);

            await PowerCmd.Apply<StrengthPower>(Choice, combat.Player.Creature, -5, combat.Player.Creature, null);
            await PowerCmd.Apply<DexterityPower>(Choice, combat.Player.Creature, -4, combat.Player.Creature, null);
            Expect(palm, 4);
            Expect(adjustment, upgraded ? 10 : 6);
            Expect(judge, 2, block: true);
            Expect(storm, upgraded ? 4 : 3);

            await PowerCmd.Apply<WeakPower>(Choice, combat.Player.Creature, 1, combat.Enemy, null);
            await PowerCmd.Apply<FrailPower>(Choice, combat.Player.Creature, 1, combat.Enemy, null);
            await PowerCmd.Apply<VulnerablePower>(Choice, combat.Enemy, 1, combat.Player.Creature, null);
            Expect(palm, 4);
            Expect(adjustment, upgraded ? 11 : 6);
            Expect(judge, 1, block: true);
            Expect(storm, upgraded ? 4 : 3);

        }
        GD.Print("PASS native card-number previews: positive/negative Strength and Dexterity, Weak, Vulnerable, Frail and upgrades");
    }

    private static T AddCard<T>(OrbCombat combat, PileType pile = PileType.Hand, bool upgraded = false) where T : CardModel
    {
        T card = combat.State.CreateCard<T>(combat.Player);
        if (upgraded) card.UpgradeInternal();
        pile.GetPile(combat.Player).AddInternal(card, -1, silent: true);
        return card;
    }

    private static async Task VerifyScryAndSly()
    {
        foreach (var (drawCount, discardCount, amount) in new[] { (0, 3, 2), (1, 3, 4), (0, 0, 2), (0, 3, 0) })
        {
            using var combat = new OrbCombat();
            var drawCards = Enumerable.Range(0, drawCount).Select(_ => AddCard<DefendIronclad>(combat, PileType.Draw)).ToArray();
            var discardCards = Enumerable.Range(0, discardCount).Select(_ => AddCard<DefendIronclad>(combat, PileType.Discard)).ToArray();
            int selections = 0;
            using var selector = UseCardSelector(new SelectCards(options =>
            {
                selections++;
                Require(options.SequenceEqual(PileType.Draw.GetPile(combat.Player).Cards.Take(amount)),
                    "Scry must read the actual post-shuffle top cards.");
                Require(options.All(c => (drawCount > 0 ? drawCards : discardCards).Contains(c)),
                    "Scry must only shuffle when the draw pile starts empty.");
                return [];
            }));
            var result = await ScryCmd.Execute(Choice, combat.Player, amount);
            int expected = amount > 0 ? Math.Min(amount, drawCount > 0 ? drawCount : discardCount) : 0;
            Require(result.Viewed == expected && selections == (expected > 0 ? 1 : 0)
                && PileType.Hand.GetPile(combat.Player).IsEmpty
                && PileType.Discard.GetPile(combat.Player).Cards.Count == (amount > 0 && drawCount == 0 ? 0 : discardCount),
                "Empty Scry must shuffle once without drawing; short/nonpositive/fully empty Scry must not refill.");
        }
        using (var combat = new OrbCombat())
        {
            AddCard<DefendIronclad>(combat, PileType.Discard);
            await AddStock(combat.Player, 3);
            await PowerCmd.Apply<BladeCyclePower>(Choice, combat.Player.Creature, 2, combat.Player.Creature, null);
            int hp = combat.Enemy.CurrentHp;
            int evoked = _evoked;
            using var selector = UseCardSelector(new SelectCards(_ =>
            {
                Require(_evoked == evoked + 3 && combat.Enemy.CurrentHp == hp - 18 && combat.Stock == 1,
                    "Scry must await native shuffle attacks and stock loss before selecting.");
                return [];
            }));
            Require((await ScryCmd.Execute(Choice, combat.Player, 2)).Viewed == 1, "Shuffled Scry lost its card.");
        }
        GD.Print("PASS empty-draw Scry: native reshuffle, post-shuffle order/effects, no actual draw, short pile and empty/nonpositive boundaries.");
        foreach (var (selected, exhaust) in new[] { (0, false), (1, false), (3, false), (3, true) })
        {
            using var combat = new OrbCombat();
            var cards = Enumerable.Range(0, 3).Select(_ => AddCard<DefendIronclad>(combat, PileType.Draw)).ToArray();
            var draw = PileType.Draw.GetPile(combat.Player);
            int removed = 0;
            int finished = 0;
            int contentsChanged = 0;
            draw.CardRemoved += _ => removed++;
            draw.CardRemoveFinished += () => finished++;
            draw.ContentsChanged += () => contentsChanged++;
            using var selector = UseCardSelector(new SelectCards(_ => cards.Take(selected).ToArray()));
            await ScryCmd.Execute(Choice, combat.Player, 3, exhaust);
            Require(draw.Cards.Count == 3 - selected && removed == selected && finished == selected
                && contentsChanged == selected,
                $"Scry must notify native draw-pile views once per removed card: selected={selected}, exhaust={exhaust}, removed={removed}, finished={finished}, changed={contentsChanged}.");
        }
        using (var combat = new OrbCombat())
        {
            var judge = AddCard<ReadAhead>(combat);
            var sly = AddCard<Assess>(combat, PileType.Draw);
            sly.AddKeyword(CardKeyword.Sly);
            var discarded = AddCard<DefendIronclad>(combat, PileType.Draw);
            var nested = AddCard<DefendIronclad>(combat, PileType.Draw);
            int drawRemoved = 0;
            PileType.Draw.GetPile(combat.Player).CardRemoveFinished += () => drawRemoved++;
            await AddStock(combat.Player, 3);
            int selection = 0;
            using var selector = UseCardSelector(new SelectCards(options =>
            {
                selection++;
                if (selection == 1) return [sly, discarded];
                Require(selection == 2 && discarded.Pile?.Type == PileType.Discard,
                    "Sly autoplay must wait for the entire outer discard batch.");
                Require(options.SequenceEqual([nested]), "Nested Scry must inspect the new draw-pile top.");
                return [nested];
            }));
            await CardCmd.AutoPlay(Choice, judge, null);
            Require(selection == 2 && combat.Stock == 0 && combat.Enemy.CurrentHp == 982,
                "Scry/Sly must dispatch three discards without creating stock.");
            Require(drawRemoved == 3, "Nested Scry must update the native draw-pile counter for all three removals.");
            Require(combat.Player.Creature.Block == 8 && combat.Player.Creature.GetPowerAmount<StretchPower>() == 5
                && combat.Player.Creature.GetPower<EvokeObserver>()!.Discarded == 3,
                "ReadAhead gains eight block; Stretch gained during its play remains for the next card, and discard powers see all three discards.");
        }
        using (var combat = new OrbCombat())
        {
            var sly = AddCard<Assess>(combat, PileType.Draw);
            sly.AddKeyword(CardKeyword.Sly);
            var second = AddCard<DefendIronclad>(combat, PileType.Draw);
            int selections = 0;
            using var selector = UseCardSelector(new SelectCards(options =>
            {
                selections++;
                Require(options.SequenceEqual(selections == 1 ? [sly, second] : new CardModel[] { second }),
                    "Nested empty-pile Scry must reshuffle the completed outer discard, excluding the playing Sly card.");
                return options.ToArray();
            }));
            await PowerCmd.Apply<WatchfulBladesPower>(Choice, combat.Player.Creature, 1, combat.Player.Creature, null);
            await ScryCmd.Execute(Choice, combat.Player, 2);
            Require(selections == 2 && combat.Stock == 2 && second.Pile?.Type == PileType.Discard && sly.Pile?.Type == PileType.Discard,
                "Both outer and shuffled nested Scry must finish their discards before rewarding stock.");
        }
        using (var combat = new OrbCombat())
        {
            var sly = AddCard<ShurikenCreation>(combat, PileType.Draw);
            using var selector = UseCardSelector(new SelectCards(_ => [sly]));
            ScryResult result = await ScryCmd.Execute(Choice, combat.Player, 1, exhaustDiscarded: true);
            Require(result.ExhaustedCards == 1 && combat.Stock == 0 && sly.Pile?.Type == PileType.Exhaust,
                "Exhausting a Scry selection must not activate Sly or discard effects.");
        }
        GD.Print("PASS native hand discard, Scry/Sly batching, nested selection, local discard count and exhaust exclusion");
    }

    private static async Task VerifyMotherUnixBeforeDraw()
    {
        foreach (int turn in new[] { 1, 2 })
        foreach (string scenario in new[] { "keep", "discard", "nested", "short", "empty" })
        {
            using var combat = new OrbCombat();
            combat.Player.AddRelicInternal(ModelDb.Relic<NinjaSlayer.Relics.MotherUNIXAccessKeyRelic>().ToMutable());
            if (turn == 2) combat.Player.PlayerCombatState!.IncrementTurnNumber();
            int count = scenario == "empty" ? 0 : scenario == "short" ? 2 : 10;
            var cards = new List<CardModel>();
            for (int i = 0; i < count; i++)
                cards.Add(scenario == "nested" && i == 0
                    ? AddCard<ShurikenCreation>(combat, PileType.Draw)
                    : AddCard<DefendIronclad>(combat, PileType.Draw));

            int selections = 0;
            using var selector = UseCardSelector(new SelectCards(options =>
            {
                selections++;
                Require(PileType.Hand.GetPile(combat.Player).IsEmpty,
                    "Mother UNIX and nested Sly must finish selecting before the normal hand is drawn.");
                if (selections == 1)
                {
                    Require(options.SequenceEqual(cards.Take(3)), "Mother UNIX must inspect the undrawn top three cards.");
                    return scenario is "discard" or "nested" ? cards.Take(2) : [];
                }
                throw new InvalidOperationException("Shuriken Creation must not open another Scry choice.");
            }));

            var other = MegaCrit.Sts2.Core.Entities.Players.Player.CreateForNewRun<MegaCrit.Sts2.Core.Models.Characters.Ironclad>(
                MegaCrit.Sts2.Core.Unlocks.UnlockState.all, 2);
            other.InitializeSeed("mother-unix-other");
            combat.State.AddPlayer(other);
            other.ResetCombatState();
            await Hook.BeforeHandDraw(combat.State, other, Choice);
            Require(selections == 0, "Mother UNIX must not request a choice on another player's turn.");

            var context = new HookPlayerChoiceContext(combat.Player, 1,
                MegaCrit.Sts2.Core.Entities.Multiplayer.GameActionType.CombatPlayPhaseOnly);
            object[] args = [AccessTools.Field(typeof(CombatManager), "_turnState").GetValue(CombatManager.Instance)!, combat.Player, context];
            await (Task)AccessTools.Method(typeof(CombatManager), "SetupPlayerTurn").Invoke(CombatManager.Instance, args)!;
            int removed = scenario is "nested" or "discard" ? 2 : 0;
            Require(PileType.Hand.GetPile(combat.Player).Cards.SequenceEqual(cards.Skip(removed).Take(5)),
                $"Turn {turn}, {scenario}: native hand draw must use the post-Scry pile.");
            Require(selections == (scenario == "empty" ? 0 : 1),
                "Mother UNIX must not Scry again after the hand draw.");
            Require(combat.Stock == (scenario == "nested" ? 3 : 0), "Nested Sly must finish its effect exactly once.");
        }
        GD.Print("PASS Mother UNIX native turn setup: pre-draw Scry, first/later turn, owner-only, keep/discard/nested Sly, short/empty pile");
    }

    private static async Task VerifyStatusCards()
    {
        using (var combat = new OrbCombat())
        {
            var uke = AddCard<GreatUkemi>(combat);
            var tea = AddCard<Chado>(combat, PileType.Draw);
            tea.IncreaseEnergy(3);
            var wound = AddCard<Wound>(combat, PileType.Hand);
            var flame = AddCard<BlackFlame>(combat, PileType.Discard);
            await PowerCmd.Apply<DevourFlamePower>(Choice, combat.Player.Creature, 4, combat.Player.Creature, null);
            int before = combat.Player.PlayerCombatState!.Energy;
            await CardCmd.AutoPlay(Choice, uke, null);
            Require(new CardModel[] { uke, tea, wound, flame }.All(card => card.Pile?.Type == PileType.Exhaust),
                "Great Uke must exhaust Status cards from all three piles and itself.");
            Require(combat.Player.PlayerCombatState.Energy == before + 4
                && combat.Player.Creature.GetPowerAmount<BufferPower>() == 1
                && combat.Player.Creature.GetPowerAmount<StrengthPower>() == 0,
                "Great Uke must play Chado, skip Wound and exhaust Black Flame without the retired Strength reward.");
        }
        using (var combat = new OrbCombat())
        {
            var recovery = AddCard<Rekindle>(combat);
            var first = AddCard<DefendIronclad>(combat);
            var second = AddCard<DefendIronclad>(combat);
            var wound = AddCard<Wound>(combat);
            combat.Player.Creature.SetCurrentHpInternal(30);
            await PowerCmd.Apply<DevourFlamePower>(Choice, combat.Player.Creature, 4, combat.Player.Creature, null);
            using var selector = UseCardSelector(new SelectCards(_ => [first]));
            await CardCmd.AutoPlay(Choice, recovery, null);
            Require(combat.Player.Creature.CurrentHp == 30 && combat.Player.Creature.GetPowerAmount<NarakuLifePower>() == 0
                && recovery.Pile?.Type == PileType.Discard,
                "Rekindle must discard without triggering Devour Flame or granting life itself.");
            Require(wound.Pile?.Type == PileType.Hand && second.Pile?.Type == PileType.Hand
                && PileType.Hand.GetPile(combat.Player).Cards.OfType<BlackFlame>().Count() == 1,
                "Recovery must transform exactly one selected card.");
            await CardCmd.AutoPlay(Choice, AddCard<StrikeIronclad>(combat), combat.Enemy);
            Require(combat.Player.Creature.GetPowerAmount<NarakuLifePower>() == 2,
                "Rekindle must grant two Naraku Life when the transformed Black Flame triggers.");
            await CardCmd.AutoPlay(Choice, second, null);
            Require(combat.Player.Creature.GetPowerAmount<NarakuLifePower>() == 2,
                "Rekindle must not grant Naraku Life for a subsequent Skill.");
            await Hook.AfterSideTurnEnd(combat.State, CombatSide.Player, [combat.Player.Creature]);
            Require(!combat.Player.Creature.HasPower<RekindlePower>(), "Recovery must expire this turn.");
        }
        using (var combat = new OrbCombat())
        {
            AddCard<Chado>(combat, PileType.Draw);
            AddCard<Wound>(combat, PileType.Draw);
            AddCard<DefendIronclad>(combat, PileType.Draw);
            await PowerCmd.Apply<TurningPointPower>(Choice, combat.Player.Creature, 1, combat.Player.Creature, null);
            await CardPileCmd.Draw(Choice, 1, combat.Player);
            Require(PileType.Hand.GetPile(combat.Player).Cards.Count == 3, "Drawing Chado then Wound must chain two bonus draws and stop on Defend.");
        }
        GD.Print("PASS status autoplay/exhaust, recovery transformation, turn expiry and TurningPoint draw isolation");
    }

    private static async Task VerifyTeaAndChop()
    {
        foreach (bool upgraded in new[] { false, true })
        {
            using var combat = new OrbCombat();
            var gather = AddCard<GatherKi>(combat, upgraded: upgraded);
            Require(gather.EnergyCost.GetWithModifiers(CostModifiers.Local) == (upgraded ? 0 : 1)
                && !gather.Keywords.Contains(CardKeyword.Retain),
                "Gather Ki costs 1/0 energy and does not retain.");
            var d1 = AddCard<DefendIronclad>(combat, PileType.Discard);
            var d2 = AddCard<StrikeIronclad>(combat, PileType.Discard);
            var untouched = AddCard<Wound>(combat, PileType.Discard);
            using var selector = UseCardSelector(new SelectCards(_ => [d1, d2]));
            await CardCmd.AutoPlay(Choice, gather, null);
            Require(PileType.Discard.GetPile(combat.Player).Cards.OfType<Chado>().Count() == 2
                && untouched.Pile?.Type == PileType.Discard
                && d1.Pile == null && d2.Pile == null,
                "Gather Ki must transform the two selected discard-pile cards into Chado in the discard pile.");
        }
        foreach (bool upgraded in new[] { false, true })
        {
            using var combat = new OrbCombat();
            int duration = upgraded ? 2 : 1;
            await CardCmd.AutoPlay(Choice, AddCard<Sip>(combat, upgraded: upgraded), null);
            var tea = PileType.Hand.GetPile(combat.Player).Cards.OfType<Chado>().Single();
            Require(tea.DynamicVars.Energy.IntValue == 1, "Sip must breathe once immediately.");
            for (int turn = 1; turn <= duration + 1; turn++)
            {
                await Hook.AfterPlayerTurnStart(combat.State, Choice, combat.Player);
                Require(tea.DynamicVars.Energy.IntValue == 1 + Math.Min(turn, duration)
                    && combat.Player.Creature.HasPower<SipPower>() == (turn < duration),
                    "Sip must breathe once on each of the next 1/2 turn starts and then expire.");
            }
        }
        using (var combat = new OrbCombat())
        {
            var storm = AddCard<StormFist>(combat);
            await PlayerCmd.SetEnergy(10, combat.Player);
            Require(storm.CanPlay(), "Storm Fist must be playable without Chado.");
            foreach (var pile in new[] { PileType.Draw, PileType.Hand, PileType.Discard, PileType.Exhaust }) AddCard<Chado>(combat, pile);
            Require(storm.CanPlay(), "Chado must not change Storm Fist playability.");
            await CardCmd.AutoPlay(Choice, storm, combat.Enemy);
            Require(combat.Enemy.CurrentHp == 980 && storm.Pile?.Type == PileType.Exhaust && PileType.Exhaust.GetPile(combat.Player).Cards.OfType<Chado>().Count() == 1,
                "Storm Fist leaves tea untouched, deals four hits of 5 and exhausts.");
        }
        foreach (bool upgraded in new[] { false, true })
        foreach (var pile in new[] { PileType.Draw, PileType.Hand, PileType.Discard, PileType.Exhaust })
        {
            using var combat = new OrbCombat();
            var storm = AddCard<StormFist>(combat, pile, upgraded);
            int initial = upgraded ? 6 : 5;
            int growth = upgraded ? 3 : 2;
            await Hook.AfterSideTurnEnd(combat.State, CombatSide.Enemy, [combat.Enemy]);
            Require(storm.DynamicVars.Damage.BaseValue == initial, "Enemy turn must not grow Storm Fist.");
            await Hook.AfterSideTurnEnd(combat.State, CombatSide.Player, [combat.Player.Creature]);
            var copy = (StormFist)storm.MutableClone();
            await Hook.AfterSideTurnEnd(combat.State, CombatSide.Player, [combat.Player.Creature]);
            Require(storm.DynamicVars.Damage.BaseValue == initial + 2 * growth
                && copy.DynamicVars.Damage.BaseValue == initial + growth,
                "Storm must grow in every combat pile and copies must own their accumulated damage.");
            if (upgraded)
            {
                storm.DowngradeInternal();
                copy.DowngradeInternal();
                Require(storm.DynamicVars.Damage.BaseValue == 5 + 2 * growth
                    && copy.DynamicVars.Damage.BaseValue == 5 + growth,
                    "Downgrading must preserve combat growth on originals and copies.");
            }
            var fresh = AddCard<StormFist>(combat, upgraded: upgraded);
            Require(fresh.DynamicVars.Damage.BaseValue == initial, "Fresh Storm must not inherit another card's growth.");
            await CardPileCmd.Add(storm, PileType.Hand);
            decimal damage = storm.DynamicVars.Damage.BaseValue;
            await CardCmd.AutoPlay(Choice, storm, combat.Enemy);
            Require(combat.Enemy.CurrentHp == 1000 - damage * 4 && storm.Pile?.Type == PileType.Exhaust,
                "Storm must deal its accumulated damage four times and use native Exhaust.");
        }
        GD.Print("PASS Storm combat growth: all piles, owner turn, cloning, downgrade and native Exhaust.");
        GD.Print("PASS accumulated Chado, Sip Tea duration, Storm Fist playability/damage");
    }

    private static async Task VerifyTemporaryStats()
    {
        using var combat = new OrbCombat();
        await PowerCmd.Apply<FocusPower>(Choice, combat.Player.Creature, 2, combat.Player.Creature, null);
        await PowerCmd.Apply<StrengthPower>(Choice, combat.Player.Creature, 3, combat.Player.Creature, null);
        await CardCmd.AutoPlay(Choice, AddCard<Onslaught>(combat), null);
        await CreatureCmd.GainBlock(combat.Enemy, 100, ValueProp.Unpowered, null);
        await CardCmd.AutoPlay(Choice, AddCard<StrongShuriken>(combat), combat.Enemy);
        Require(combat.Enemy.Block == 89 && combat.Player.Creature.GetPowerAmount<StrengthPower>() == 3
            && combat.Player.Creature.GetPowerAmount<FocusPower>() == 2, "Strong Shuriken must gain Focus damage and an attack card must not trigger Press the Advantage.");
        await AddStock(combat.Player, 1);
        await CardCmd.Discard(Choice, AddCard<AlabamaDrop>(combat));
        Require(combat.Player.Creature.GetPowerAmount<StrengthPower>() == 5 && combat.Player.Creature.GetPowerAmount<FocusPower>() == 2,
            "Orb damage caused by discarding an Attack must count once, not as both attack and stock damage.");
        await CreatureCmd.Damage(Choice, combat.Enemy, 1, ValueProp.Unpowered, combat.Player.Creature);
        await CreatureCmd.Damage(Choice, combat.Player.Creature, 1, ValueProp.Unpowered, combat.Player.Creature);
        Require(combat.Player.Creature.GetPowerAmount<StrengthPower>() == 5, "Independent unpowered damage and self damage must not grant stats.");
        await Hook.AfterSideTurnEnd(combat.State, CombatSide.Player, [combat.Player.Creature]);
        Require(combat.Player.Creature.GetPowerAmount<StrengthPower>() == 3 && combat.Player.Creature.GetPowerAmount<FocusPower>() == 2,
            "Onslaught must remove only temporary gains at turn end.");
        GD.Print("PASS Focus-enhanced token, blocked attack, stock damage source separation and temporary-stat cleanup");
    }

    private static async Task VerifyDamageSourceMatrix()
    {
        using var combat = new OrbCombat();
        combat.AddEnemy();
        await CardCmd.AutoPlay(Choice, AddCard<Onslaught>(combat), null);
        await AddStock(combat.Player, 3);
        await CardCmd.AutoPlay(Choice, AddCard<Dualcast>(combat), null);
        Require(combat.Player.Creature.GetPowerAmount<StrengthPower>() == 12
            && combat.Player.Creature.GetPowerAmount<FocusPower>() == 0,
            "Three stock evoked twice must grant twelve temporary Strength, regardless of the random target.");
        await PowerCmd.Apply<KaratePower>(Choice, combat.Player.Creature, 3, combat.Player.Creature, null);
        AddCard<BlackFlame>(combat);
        await CardCmd.AutoPlay(Choice, AddCard<StrikeIronclad>(combat), combat.Enemy);
        Require(combat.Player.Creature.GetPowerAmount<StrengthPower>() == 12
            && combat.Player.Creature.GetPowerAmount<FocusPower>() == 0,
            "An attack with Karate and Black Flame must not grant orb-only Strength.");
        GD.Print("PASS multi-target multi-evoke stat counts and actual Karate/Black Flame source exclusion");
    }

    private static async Task VerifyTurnAndSelectionEffects()
    {
        foreach (bool upgraded in new[] { false, true })
        {
            using var combat = new OrbCombat();
            var untouched = combat.AddEnemy();
            var owner = combat.Player.Creature;
            await PowerCmd.Apply<StrengthPower>(Choice, owner, 3, owner, null);
            await PowerCmd.Apply<VigorPower>(Choice, owner, 7, owner, null);
            var card = AddCard<Flurry>(combat, upgraded: upgraded);
            await CardCmd.AutoPlay(Choice, card, combat.Enemy);
            Require(combat.Enemy.CurrentHp == 1000 - 3 * (upgraded ? 15 : 14) && untouched.CurrentHp == 1000
                && owner.GetPowerAmount<KaratePower>() == (upgraded ? 5 : 4) && !owner.HasPower<VigorPower>()
                && !owner.HasPower<EndurancePower>(), "Flurry must resolve three selected-target hits before granting Karate, with native Strength/Vigor and no delayed power.");
            await Hook.AfterSideTurnEnd(combat.State, CombatSide.Player, [owner]);
            Require(owner.GetPowerAmount<KaratePower>() == (upgraded ? 5 : 4), "Flurry must not grant a second turn-end reward.");
        }
        using (var combat = new OrbCombat())
        {
            var copy = AddCard<FurinKazan>(combat, upgraded: true);
            var first = AddCard<StrikeIronclad>(combat, upgraded: true);
            var second = AddCard<DefendIronclad>(combat);
            using var selector = UseCardSelector(new SelectCards(_ => [first, second]));
            await CardCmd.AutoPlay(Choice, copy, null);
            var clones = PileType.Draw.GetPile(combat.Player).Cards;
            Require(clones.Count == 2 && clones[0].Id == first.Id && clones[0].IsUpgraded
                && clones[1].Id == second.Id && first.Pile?.Type == PileType.Hand && second.Pile?.Type == PileType.Hand,
                "Upgraded Chado Furin Kazan must place two independent copies on draw top in selection order.");
        }
        using (var combat = new OrbCombat())
        {
            var retained = AddCard<DefendIronclad>(combat);
            var card = AddCard<Assess>(combat);
            using var selector = UseCardSelector(new SelectCards(_ => []));
            await CardCmd.AutoPlay(Choice, card, null);
            Require(!retained.ShouldRetainThisTurn && combat.Player.Creature.Block == 0
                && combat.Player.Creature.GetPowerAmount<StretchPower>() == 5, "Assess grants Stretch without Retain.");
            retained.EndOfTurnCleanup();
            Require(!retained.ShouldRetainThisTurn, "Assess must not add Retain after cleanup.");
        }
        using (var combat = new OrbCombat())
        {
            var storm = AddCard<ShurikenStorm>(combat, upgraded: true);
            AddCard<DefendIronclad>(combat);
            AddCard<DefendIronclad>(combat);
            await CardCmd.AutoPlay(Choice, storm, null);
            Require(combat.Stock == 2 && combat.Enemy.CurrentHp == 1000 && storm.Pile?.Type == PileType.Discard,
                "Shuriken Storm must discard before granting stock; zero initial stock must not fire.");
        }
        using (var combat = new OrbCombat())
        {
            var second = combat.AddEnemy();
            var tea = AddCard<Chado>(combat);
            using var selector = UseCardSelector(new SelectCards(_ => [tea]));
            await CardCmd.AutoPlay(Choice, AddCard<TomoeThrow>(combat, upgraded: true), combat.Enemy);
            Require(combat.Enemy.GetPowerAmount<WeakPower>() == 3 && !second.HasPower<WeakPower>()
                && combat.Player.Creature.Block == 14 && tea.Pile?.Type == PileType.Exhaust,
                "Tomoe Throw must consume tea, grant fourteen Block and weaken only its selected target.");
        }
        GD.Print("PASS Flurry three hits, post-attack Karate and no delayed reward, two-card copying, retention, Shuriken Storm and selected-target Weak");
    }

    private sealed class SelectCards(Func<CardModel[], IEnumerable<CardModel>> select) : ICardSelector
    {
        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            CardModel[] available = options.ToArray();
            CardModel[] selected = select(available).ToArray();
            Require(selected.Length >= minSelect && selected.Length <= maxSelect && selected.All(available.Contains), "Invalid scripted card choice.");
            return Task.FromResult<IEnumerable<CardModel>>(selected);
        }
        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> alternatives) =>
            throw new InvalidOperationException("No reward choice is expected in card contracts.");
    }
}
