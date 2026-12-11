using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using NinjaSlayer.Cards;
using NinjaSlayer.Cards.Standard;
using NinjaSlayer.Code.Commands;
using NinjaSlayer.Content;
using NinjaSlayer.Events;
using NinjaSlayer.Orbs;
using NinjaSlayer.Potions;
using NinjaSlayer.Powers;
using NinjaSlayer.Relics;

namespace NinjaSlayer.OrbContractTests;

public partial class OrbContractRunner
{
    private static async Task VerifyCurrentCardInteractions()
    {
#if NINJASLAYER_CHANNEL_PREVIEW
        await VerifyHost113DamageEntries();
#endif
        Require(typeof(ShurikenOrb).Assembly.GetTypes().Count(type =>
            !type.IsAbstract && typeof(CardModel).IsAssignableFrom(type)) == 93,
            "The product assembly must contain only the 93 current card models.");
        foreach (var type in typeof(ShurikenOrb).Assembly.GetTypes().Where(type =>
            !type.IsAbstract && typeof(CardModel).IsAssignableFrom(type)))
        {
            var original = ModelDb.GetById<CardModel>(ModelDb.GetId(type)).ToMutable();
            var upgraded = (CardModel)original.MutableClone();
            if (upgraded.MaxUpgradeLevel == 0) continue;
            upgraded.UpgradeInternal();
            if (upgraded.EnergyCost.GetWithModifiers(CostModifiers.Local) < original.EnergyCost.GetWithModifiers(CostModifiers.Local))
                Require(!upgraded.Keywords.Except(original.Keywords).Any(keyword => keyword is CardKeyword.Innate or CardKeyword.Retain),
                    $"{original.Id}: a cost-reducing upgrade must not add Retain or Innate.");
        }
        GD.Print("PASS all current upgrades: no simultaneous cost reduction and added Retain/Innate");
        await VerifyBoardV118();
        await VerifyBoardV119();
        await VerifyRekindle();
        await VerifyOneMindOneBody();
        await VerifyOctober29Cards();
        await VerifyNovember9Cards();
        await VerifyTemporaryHpSemantics();
        await VerifyEventRelics();
        VerifyEventAppearanceRates();
        await VerifySushiEnchantment();
        await VerifyBoardFourthEdit();
        await VerifyMultiHitVigor();
        await VerifyNewCardInteractions();
        await VerifyAncientCardSources();
        await VerifyChadoGeneration();
        await VerifyOpeningChadoRetention();
        await VerifyStrongShurikenRetention();
        await VerifyGuardStanceAndCrossGuard();
        await VerifyNovember16Balance();
        await VerifyBlackFlameTurnEnd();
        await VerifyNarakuForms();
        VerifyNarakuEventEligibility();
        await VerifyNarakuMultiplayer();
        await VerifyNarakuSilenceRemoval();
    }

    private static async Task VerifyGuardStanceAndCrossGuard()
    {
        foreach (bool upgraded in new[] { false, true })
        {
            using var combat = new OrbCombat();
            var owner = combat.Player.Creature;
            var guard = AddCard<GuardStance>(combat, upgraded: upgraded);
            Require(guard.EnergyCost.GetWithModifiers(CostModifiers.Local) == 1,
                "Guard Stance costs one energy before and after upgrade.");
            await CardCmd.AutoPlay(Choice, guard, null);
            await PowerCmd.Apply<DexterityPower>(Choice, owner, 100, owner, null);
            await PowerCmd.Apply<FrailPower>(Choice, owner, 2, combat.Enemy, null);
            await PowerCmd.Apply<KaratePower>(Choice, owner, 4, owner, null);
            var other = MegaCrit.Sts2.Core.Entities.Players.Player.CreateForNewRun<MegaCrit.Sts2.Core.Models.Characters.Ironclad>(UnlockState.all, 2);
            combat.State.AddPlayer(other);
            other.ResetCombatState();
            await PowerCmd.Apply<GuardStancePower>(Choice, other.Creature, 7, other.Creature, null);
            await CreatureCmd.GainBlock(combat.Enemy, 100, ValueProp.Unpowered, null);
            await CreatureCmd.Damage(Choice, new[] { combat.Enemy, combat.AddEnemy() }, 1, ValueProp.Move, owner);
            int amount = upgraded ? 2 : 1;
            Require(owner.Block == amount && other.Creature.Block == 7 && owner.GetPowerAmount<KaratePower>() == 3,
                "Every Guard Stance holder gains their own fixed Block once per AOE Karate wave, including blocked hits.");
            await CardCmd.AutoPlay(Choice, AddCard<PalmThrust>(combat, upgraded: true), null);
            Require(owner.Block == 4 * amount && other.Creature.Block == 28 && !owner.HasPower<KaratePower>(),
                "Each multihit Karate trigger grants Block, including the last Karate stack.");
            await CreatureCmd.Damage(Choice, combat.Enemy, 1, ValueProp.Move, owner);
            await PowerCmd.Apply<KaratePower>(Choice, owner, 2, owner, null);
            await CreatureCmd.Damage(Choice, combat.Enemy, 0, ValueProp.Move, owner);
            await CreatureCmd.Damage(Choice, combat.Enemy, 1, ValueProp.Unpowered, owner);
            await AddStock(combat.Player, 1);
            await CardCmd.Discard(Choice, combat.Card());
            Require(owner.Block == 4 * amount && owner.GetPowerAmount<KaratePower>() == 2,
                "No Karate, zero damage, unpowered damage and stock Shuriken must not trigger Guard Stance.");
            await CardCmd.AutoPlay(Choice, AddCard<GuardStance>(combat, upgraded: !upgraded), null);
            await CreatureCmd.Damage(Choice, combat.Enemy, 1, ValueProp.Move, owner);
            Require(owner.Block == 4 * amount + 3 && other.Creature.Block == 35,
                "Each Guard Stance holder receives their own stacked amount when another creature's Karate triggers.");
            await PowerCmd.Remove<DexterityPower>(owner);
            await PowerCmd.Remove<FrailPower>(owner);
            await CardCmd.AutoPlay(Choice, AddCard<NinjaTaunt>(combat), combat.Enemy);
            decimal beforeEnemyAttack = owner.Block;
            await CreatureCmd.Damage(Choice, owner, 1, ValueProp.Move, combat.Enemy);
            Require(owner.Block == beforeEnemyAttack - 5 + 3 && other.Creature.Block == 42
                && combat.Enemy.GetPowerAmount<KaratePower>() == 3,
                "Enemy Karate granted by Ninja Taunt must reward every living Guard Stance holder after its damage resolves.");
            combat.Player.PlayerCombatState!.IncrementTurnNumber();
            Require(owner.GetPower<GuardStancePower>()!.ModifyHandDraw(combat.Player, 5) == 5,
                "Guard Stance does not retain Battle Ready's former stock-Shuriken draw bonus.");
        }
        foreach (bool upgraded in new[] { false, true })
        {
            using var combat = new OrbCombat();
            var card = AddCard<NinjaTaunt>(combat, upgraded: upgraded);
            var ordinary = AddCard<CrossGuard>(combat, upgraded: upgraded);
            var restored = CardModel.FromSerializable(card.ToSerializable());
            Require(new[] { card, card.CreateClone(), restored }.All(c => c.Keywords.Contains(CardKeyword.Retain)),
                "Ninja Taunt's native Retain survives upgrades, cloning and saves.");
            Require(new[] { ordinary, ordinary.CreateClone(), CardModel.FromSerializable(ordinary.ToSerializable()) }
                    .All(c => !c.Keywords.Contains(CardKeyword.Retain)),
                "Cross Guard no longer retains after upgrades, cloning or saves.");
            var context = new MegaCrit.Sts2.Core.GameActions.Multiplayer.HookPlayerChoiceContext(
                combat.Player, 1, MegaCrit.Sts2.Core.Entities.Multiplayer.GameActionType.Combat);
            for (int turn = 0; turn < 2; turn++)
            {
                object[] arguments = [AccessTools.Field(typeof(CombatManager), "_turnState").GetValue(CombatManager.Instance)!, combat.Player, context];
                await (Task)AccessTools.Method(typeof(CombatManager), "FlushPlayerHand").Invoke(CombatManager.Instance, arguments)!;
                Require(card.Pile?.Type == PileType.Hand && ordinary.Pile?.Type == PileType.Discard,
                    "Ninja Taunt stays in hand while Cross Guard is discarded by native end-turn hand flushes.");
            }
            await CardCmd.AutoPlay(Choice, ordinary, null);
            var next = AddCard<MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad>(combat);
            await CardCmd.AutoPlay(Choice, next, combat.Enemy);
            Require(combat.Player.Creature.Block == (upgraded ? 8 : 5) && next.Pile?.Type == PileType.Hand
                && !combat.Player.Creature.HasPower<CrossGuardPower>(),
                "Cross Guard grants 5/8 Block and returns the next played card to hand once.");
        }
        using (var combat = new OrbCombat())
        {
            var owner = combat.Player.Creature;
            await CardCmd.AutoPlay(Choice, AddCard<CrossGuard>(combat), null);
            var exhaust = AddCard<MegaCrit.Sts2.Core.Models.Cards.Adrenaline>(combat);
            await CardCmd.AutoPlay(Choice, exhaust, null);
            Require(exhaust.Pile?.Type == PileType.Hand && !owner.HasPower<CrossGuardPower>(),
                "Cross Guard returns the next Exhaust card through the native result-pile hook.");
            await CardCmd.AutoPlay(Choice, AddCard<CrossGuard>(combat), null);
            var powerCard = AddCard<MegaCrit.Sts2.Core.Models.Cards.Inflame>(combat);
            await CardCmd.AutoPlay(Choice, powerCard, null);
            Require(powerCard.Pile == null && owner.HasPower<StrengthPower>()
                && owner.GetPowerAmount<CrossGuardPower>() == 1,
                "Cross Guard skips Power cards without consuming its return.");
            var secondPower = AddCard<MegaCrit.Sts2.Core.Models.Cards.Inflame>(combat);
            await CardCmd.AutoPlay(Choice, secondPower, null);
            Require(secondPower.Pile == null && owner.GetPowerAmount<CrossGuardPower>() == 1,
                "Consecutive Power cards must leave Cross Guard pending.");
            var strike = AddCard<MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad>(combat);
            await CardCmd.AutoPlay(Choice, strike, combat.Enemy);
            Require(strike.Pile?.Type == PileType.Hand && !owner.HasPower<CrossGuardPower>(),
                "The next non-Power card consumes Cross Guard and returns to hand.");
            await CardCmd.AutoPlay(Choice, AddCard<CrossGuard>(combat), null);
            await EndGuardSide(combat.State, CombatSide.Player, owner);
            Require(!owner.HasPower<CrossGuardPower>(), "Unused Cross Guard expires at this turn's end.");
            await CardCmd.AutoPlay(Choice, exhaust, null);
            Require(exhaust.Pile?.Type == PileType.Exhaust, "Expired Cross Guard cannot return a later card.");
        }
        GD.Print("PASS Guard Stance base/upgrade, AOE, multihit, stacking, exclusions and ownership; Ninja Taunt native retention; Cross Guard 5/8 Block and return to hand");
    }

    private static async Task VerifyStrongShurikenRetention()
    {
        foreach (bool upgraded in new[] { false, true })
        {
            using var combat = new OrbCombat();
            var card = AddCard<StrongShuriken>(combat, upgraded: upgraded);
            var ordinary = combat.Card();
            var context = new MegaCrit.Sts2.Core.GameActions.Multiplayer.HookPlayerChoiceContext(
                combat.Player, 1, MegaCrit.Sts2.Core.Entities.Multiplayer.GameActionType.Combat);
            for (int turn = 0; turn < 2; turn++)
            {
                object[] arguments = [AccessTools.Field(typeof(CombatManager), "_turnState").GetValue(CombatManager.Instance)!, combat.Player, context];
                await (Task)AccessTools.Method(typeof(CombatManager), "FlushPlayerHand")
                    .Invoke(CombatManager.Instance, arguments)!;
                Require(card.Pile?.Type == PileType.Hand && ordinary.Pile?.Type == PileType.Discard,
                    "Native end-turn hand flush must keep Strong Shuriken and discard an ordinary card on consecutive turns.");
            }
            int damage = upgraded ? 10 : 6;
            await CardCmd.AutoPlay(Choice, card, combat.Enemy);
            Require(card.Pile?.Type == PileType.Exhaust && combat.Enemy.CurrentHp == 1000 - damage,
                "Retained Strong Shuriken must deal unchanged damage and exhaust when played.");
        }
        GD.Print("PASS Strong Shuriken base/upgrade survive two native hand flushes, deal unchanged damage and exhaust");
    }

    private static async Task VerifyAncientCardSources()
    {
        var player = MegaCrit.Sts2.Core.Entities.Players.Player.CreateForNewRun<NinjaSlayerCharacter>(UnlockState.all, 1);
        _ = RunState.CreateForTest([player]);
        var tome = (MegaCrit.Sts2.Core.Models.Relics.DustyTome)ModelDb.Relic<MegaCrit.Sts2.Core.Models.Relics.DustyTome>().ToMutable();
        for (int i = 0; i < 32; i++)
        {
            tome.SetupForPlayer(player);
            Require(tome.AncientCard == ModelDb.Card<OneMindOneBody>().Id,
                "Darv's Dusty Tome must select One Body One Soul, never Nancy's Zazen Drink.");
        }
        player.AddRelicInternal(tome);
        await tome.AfterObtained();
        Require(player.Deck.Cards.OfType<OneMindOneBody>().Single().IsUpgraded,
            "Dusty Tome must grant the native upgraded ancient card.");
        var drink = ModelDb.Relic<ZazenDrinkBandolierRelic>().ToMutable();
        player.AddRelicInternal(drink);
        await drink.AfterObtained();
        Require(player.Deck.Cards.OfType<ZazenDrink>().Count() == 1
            && player.Deck.Cards.OfType<MegaCrit.Sts2.Core.Models.Cards.PoorSleep>().Count() == 2,
            "Nancy must still grant one Zazen Drink and two Poor Sleep.");
        await VerifyNancyRelicsAndCardReworks();
        GD.Print("PASS Darv's One Body One Soul and Nancy's Zazen Drink use their native acquisition flows");
    }

    private static async Task VerifyNancyRelicsAndCardReworks()
    {
        var nancy = ModelDb.AncientEvent<NinjaSlayer.Ancients.NancyLee>();
        Require(nancy.AllPossibleOptions.Count() == 10,
            "Nancy Lee must offer the expanded 10-relic (3+3+4) pool.");

        foreach (bool upgraded in new[] { false, true })
        {
            using var combat = new OrbCombat();
            var zazen = AddCard<ZazenDrink>(combat, upgraded: upgraded);
            Require(zazen.EnergyCost.GetWithModifiers(CostModifiers.Local) == (upgraded ? 0 : 1)
                && zazen.Keywords.Contains(CardKeyword.Exhaust)
                && !zazen.Keywords.Contains(CardKeyword.Retain),
                "Zazen Drink costs 1/0 energy and exhausts.");
            var h1 = AddCard<DefendIronclad>(combat);
            var h2 = AddCard<Wound>(combat);
            for (int i = 0; i < 12; i++) AddCard<StrikeIronclad>(combat, PileType.Draw);
            await CardCmd.AutoPlay(Choice, zazen, null);
            Require(zazen.Pile?.Type == PileType.Exhaust && h1.Pile?.Type == PileType.Exhaust && h2.Pile?.Type == PileType.Exhaust
                && PileType.Hand.GetPile(combat.Player).Cards.Count == CardPile.MaxCardsInHand,
                "Zazen Drink must exhaust all other cards in hand, refill hand to max capacity and exhaust itself.");

            var regulate = AddCard<RegulateBreath>(combat, upgraded: upgraded);
            await CardCmd.AutoPlay(Choice, regulate, null);
            Require(combat.Player.Creature.Block == (upgraded ? 9 : 6),
                "Regulate Breath must grant 6/9 Block.");

            var catapult = AddCard<CatapultThrow>(combat, upgraded: upgraded);
            Require(catapult.EnergyCost.GetWithModifiers(CostModifiers.Local) == 2, "Catapult Throw starts at 2 energy.");
            var tea1 = AddCard<Chado>(combat);
            var tea2 = AddCard<Chado>(combat, PileType.Discard);
            await CardCmd.Exhaust(Choice, tea1);
            Require(catapult.EnergyCost.GetWithModifiers(CostModifiers.Local) == 1,
                "Exhausting an owned Chado must reduce Catapult Throw's cost by 1 until played.");
            await CardCmd.Exhaust(Choice, tea2);
            Require(catapult.EnergyCost.GetWithModifiers(CostModifiers.Local) == 0,
                "Exhausting a second owned Chado across any pile reduces Catapult Throw's cost to 0.");
            foreach (var old in PileType.Hand.GetPile(combat.Player).Cards.Where(c => c != catapult).ToArray())
                await CardPileCmd.RemoveFromCombat(old);
            int hpBefore = combat.Enemy.CurrentHp;
            await CardCmd.AutoPlay(Choice, catapult, combat.Enemy);
            Require(combat.Enemy.CurrentHp == hpBefore - (upgraded ? 14 : 13)
                && PileType.Hand.GetPile(combat.Player).Cards.Count == (upgraded ? 2 : 1)
                && catapult.EnergyCost.GetWithModifiers(CostModifiers.Local) == 2,
                "Playing Catapult Throw deals 13/14, draws 1/2, and resets its until-played cost reduction.");

            await AddStock(combat.Player, 3);
            var tornado = AddCard<HellTornado>(combat, upgraded: upgraded);
            await CardCmd.AutoPlay(Choice, tornado, null);
            Require(combat.Stock == 3 && combat.Player.Creature.GetPowerAmount<HellTornadoPower>() == 2
                && combat.Player.Creature.GetPowerAmount<SoarPower>() == 1,
                "Hell Tornado grants 1 Soar and 2 HellTornadoPower stacks without doubling Shuriken stock immediately.");
            int hpTornado = combat.Enemy.CurrentHp;
            await combat.Player.Creature.GetPower<HellTornadoPower>()!.AfterAutoPrePlayPhaseEnteredEarly(Choice, combat.Player);
            Require(combat.Enemy.CurrentHp == hpTornado - 36 && combat.Stock == 0,
                "Hell Tornado triggers Shuriken twice on the next turn start and clears stock.");
        }

        using (var combat = new OrbCombat())
        {
            var derringer = ModelDb.Relic<DerringerRelic>().ToMutable();
            combat.Player.AddRelicInternal(derringer);
            for (int i = 0; i < 6; i++) AddCard<StrikeIronclad>(combat, PileType.Draw);
            var c1 = AddCard<DefendIronclad>(combat);
            var c2 = AddCard<DefendIronclad>(combat);
            var c3 = AddCard<DefendIronclad>(combat);
            await CardCmd.Exhaust(Choice, c1);
            Require(!PileType.Hand.GetPile(combat.Player).Cards.OfType<StrikeIronclad>().Any(),
                "Derringer must not trigger on Exhaust.");
            await CardCmd.Discard(Choice, c2);
            Require(PileType.Hand.GetPile(combat.Player).Cards.OfType<StrikeIronclad>().Count() == 2,
                "Derringer must draw 2 cards on the first discard of the turn.");
            await CardCmd.Discard(Choice, c3);
            Require(PileType.Hand.GetPile(combat.Player).Cards.OfType<StrikeIronclad>().Count() == 2,
                "Derringer must trigger only once per turn.");
        }

        using (var combat = new OrbCombat())
        {
            var keyboard = (CarbonKeyboardRelic)ModelDb.Relic<CarbonKeyboardRelic>().ToMutable();
            combat.Player.AddRelicInternal(keyboard);
            await PlayerCmd.SetEnergy(10, combat.Player);
            for (int i = 0; i < 4; i++)
                await CardCmd.AutoPlay(Choice, AddCard<DefendIronclad>(combat), null);
            var reloaded = (CarbonKeyboardRelic)RelicModel.FromSerializable(keyboard.ToSerializable());
            Require(reloaded.CardsPlayed == 4, "Carbon Keyboard counter must persist across serialization.");
            int energyBefore = combat.Player.PlayerCombatState!.Energy;
            await CardCmd.AutoPlay(Choice, AddCard<DefendIronclad>(combat), null);
            Require(combat.Player.PlayerCombatState.Energy == energyBefore + 1 && keyboard.CardsPlayed == 0,
                "Carbon Keyboard must grant 1 energy on every 5th card played.");
        }
    }

    private static async Task VerifyChadoGeneration()
    {
        using var combat = new OrbCombat();
        await PowerCmd.Apply<PoisePower>(Choice, combat.Player.Creature, 3, combat.Player.Creature, null);
        await ChadoBreathCmd.Apply(Choice, combat.Player, 2);
        Chado tea = PileType.Hand.GetPile(combat.Player).Cards.OfType<Chado>().Single();
        Require(tea.DynamicVars.Energy.BaseValue == 2 && combat.Player.Creature.GetPowerAmount<KaratePower>() == 3,
            "First Chado Breathing must create one 2-energy Chado and trigger Karate Tea once.");
        await ChadoBreathCmd.Apply(Choice, combat.Player, 2);
        Require(tea.DynamicVars.Energy.BaseValue == 4 && combat.Player.Creature.GetPowerAmount<KaratePower>() == 3,
            "Increasing held Chado must preserve its identity and not trigger generation effects.");
        var retain = await PowerCmd.Apply<RetainChadoPower>(Choice, combat.Player.Creature, 1, combat.Player.Creature, null);
        CardModel strike = combat.Card();
        await retain!.BeforeFlush(Choice, combat.Player);
        Require(tea.ShouldRetainThisTurn && !strike.ShouldRetainThisTurn, "Chado retention affected another card.");
        GD.Print("PASS first/repeated Chado Breathing, generation hooks and Chado-only retention");
    }

    private static async Task VerifyOpeningChadoRetention()
    {
        foreach (bool upgraded in new[] { false, true })
        {
            using var combat = new OrbCombat();
            RelicModel relic = upgraded
                ? ModelDb.Relic<ChadoBreathingMasteryRelic>().ToMutable()
                : ModelDb.Relic<ChadoBreathingRelic>().ToMutable();
            combat.Player.AddRelicInternal(relic);
            await relic.BeforeHandDraw(combat.Player, Choice, combat.State);
            var opening = PileType.Hand.GetPile(combat.Player).Cards.OfType<Chado>().ToArray();
            Require(opening.Length == (upgraded ? 2 : 1)
                && opening.All(card => !card.Keywords.Contains(CardKeyword.Retain)
                    && card.DynamicVars.Energy.BaseValue == (upgraded ? 3 : 2)),
                "Starter breathes two with first-turn tea retention; ancient generates two retained tea then breathes two.");
            foreach (var tea in opening)
                await CardPileCmd.Add(tea, PileType.Discard);
            await ChadoBreathCmd.Apply(Choice, combat.Player, 2);
            var later = PileType.Hand.GetPile(combat.Player).Cards.OfType<Chado>().Single();
            Require(!later.Keywords.Contains(CardKeyword.Retain), "Later tea must not inherit the opening relic's Retain.");
            await CardPileCmd.Add(opening[0], PileType.Hand);
            await combat.Player.Creature.GetPower<RetainChadoPower>()!.BeforeFlush(Choice, combat.Player);
            Require(later.ShouldRetainThisTurn, "Tea generated later in the first turn must also be retained.");
            Require(!opening[0].Keywords.Contains(CardKeyword.Retain) && opening[0].ShouldRetainThisTurn, "Pile changes must preserve opening tea's keywords.");
            Require(opening[0].MutableClone() is CardModel copy && !copy.Keywords.Contains(CardKeyword.Retain),
                "Native copies must preserve opening tea's keywords.");
            combat.Player.PlayerCombatState!.IncrementTurnNumber();
            int count = PileType.Hand.GetPile(combat.Player).Cards.Count;
            await relic.BeforeHandDraw(combat.Player, Choice, combat.State);
            Require(PileType.Hand.GetPile(combat.Player).Cards.Count == count && later.DynamicVars.Energy.BaseValue == 2,
                "Opening relic effects must not repeat on later turns.");
        }
        GD.Print("PASS starter breath two; ancient retained tea, later ordinary tea, piles and copies");
    }

    private static async Task VerifyBlackFlameTurnEnd()
    {
        using var combat = new OrbCombat();
        await PowerCmd.Apply<DevourFlamePower>(Choice, combat.Player.Creature, 6, combat.Player.Creature, null);
        var flames = new[] { AddCard<BlackFlame>(combat), AddCard<BlackFlame>(combat) };
        foreach (var flame in flames)
        {
            await (Task)AccessTools.Method(typeof(CombatManager), "ResolveTurnEndCardEffects")
                .Invoke(CombatManager.Instance, [flame, Choice, Task.CompletedTask])!;
        }
        Require(combat.Player.Creature.GetPowerAmount<StrengthPower>() == 0
            && PileType.Exhaust.GetPile(combat.Player).Cards.Count == 2,
            "Native end-turn must exhaust each Black Flame once without the retired Strength reward.");
        Require(combat.Player.Creature.GetPowerAmount<NarakuLifePower>() == 8,
            "Black Flame must grant six Naraku Life after each exhaust and absorb the second flame's four self-damage.");
        GD.Print("PASS native Black Flame end-turn: one exhaust/reward per flame and Naraku absorption between flames");
    }

    private static async Task VerifyNarakuForms()
    {
        using var combat = new OrbCombat(ninjaSlayer: true);
        Require(NinjaSlayerFormState.GetPresentation(combat.Player.Creature).Kind == NinjaSlayerFormKind.Normal,
            "A new combat must start in normal form.");
        var potion = ModelDb.Potion<NinjaSlayer.Potions.ZbrAmpoulePotion>().ToMutable();
        potion.Owner = combat.Player;
        await (Task)AccessTools.Method(typeof(NinjaSlayer.Potions.ZbrAmpoulePotion), "OnUse").Invoke(potion, [Choice, combat.Player.Creature])!;
        Require(combat.Player.Creature.GetPowerAmount<KaratePower>() == 8
            && combat.Player.Creature.GetPowerAmount<NarakuLifePower>() == 0
            && combat.Player.Creature.GetPowerAmount<StrengthPower>() == 0
            && NinjaSlayerFormState.GetPresentation(combat.Player.Creature).Kind == NinjaSlayerFormKind.Normal,
            "ZBR Syringe must grant exactly 8 Karate without Naraku Life, Strength or transformation.");
        var matcha = ModelDb.Potion<NinjaSlayer.Potions.OrganicMatchaPotion>().ToMutable();
        matcha.Owner = combat.Player;
        await (Task)AccessTools.Method(typeof(NinjaSlayer.Potions.OrganicMatchaPotion), "OnUse").Invoke(matcha, [Choice, combat.Player.Creature])!;
        Require(PileType.Hand.GetPile(combat.Player).Cards.OfType<Chado>().Count() == 1,
            "Organic Matcha must perform Chado Breathing 3.");
        var smokeBomb = ModelDb.Potion<NinjaSlayer.Potions.NinpouSmokeBombPotion>().ToMutable();
        smokeBomb.Owner = combat.Player;
        await (Task)AccessTools.Method(typeof(NinjaSlayer.Potions.NinpouSmokeBombPotion), "OnUse").Invoke(smokeBomb, [Choice, combat.Player.Creature])!;
        Require(combat.Player.Creature.GetPowerAmount<EvasionPower>() == 1,
            "Ninpou Smoke Bomb must grant 1 Evasion.");
        var form = await PowerCmd.Apply<NarakuFormPower>(Choice, combat.Player.Creature, 1, combat.Player.Creature, null);
        Require(NinjaSlayerFormState.GetPresentation(combat.Player.Creature).Kind == NinjaSlayerFormKind.Naraku,
            "Naraku Form must select the half-Naraku presentation.");
        CardModel attack = combat.Card();
        Require(!form!.TryModifyEnergyCostInCombatLate(attack, 1, out _),
            "Naraku Form must preserve native attack costs.");
        await PowerCmd.Remove(form);
        Require(NinjaSlayerFormState.GetPresentation(combat.Player.Creature).Kind == NinjaSlayerFormKind.Normal,
            "Removing Naraku Form must restore normal presentation.");
        var relic = ModelDb.Relic<NarakuUnleashedRelic>().ToMutable();
        combat.Player.AddRelicInternal(relic);
        await relic.BeforeCombatStart();
        Require(combat.Player.Creature.GetPower<NarakuFormPower>() is null
            && NinjaSlayerFormState.GetPresentation(combat.Player.Creature).Kind == NinjaSlayerFormKind.FullyReleasedNaraku,
            "The event relic must grant full presentation without the ordinary card damage power.");
        GD.Print("PASS ZBR, half Naraku, form removal and fully released event relic");
    }

    private static async Task VerifyNarakuSilenceRemoval()
    {
        foreach (bool ninjaSlayer in new[] { true, false })
        foreach (string page in new[] { "INITIAL", "CALL_1", "CALL_2", "ACCEPT" })
        {
            using var combat = new OrbCombat(ninjaSlayer: ninjaSlayer);
            _ = RunState.CreateForTest([combat.Player]);
            var model = ModelDb.Event<NarakuEvent>().ToMutable();
            AccessTools.Property(typeof(EventModel), nameof(EventModel.Owner)).SetValue(model, combat.Player);
            var option = (MegaCrit.Sts2.Core.Events.EventOption)AccessTools.Method(typeof(NarakuEvent), "CreateSilenceOption")
                .Invoke(model, [page])!;
            CardModel removed = combat.Player.Deck.Cards.First();
            int count = combat.Player.Deck.Cards.Count;
            int hp = combat.Player.Creature.CurrentHp;
            using var selector = UseCardSelector(new SelectCards(options =>
            {
                Require(options.Contains(removed), "Silencing Naraku must offer the permanent deck for removal.");
                return [removed];
            }));
            await ((Func<Task>)AccessTools.Property(typeof(MegaCrit.Sts2.Core.Events.EventOption), "OnChosen")
                .GetValue(option)!)();
            Require(model.IsFinished && combat.Player.Deck.Cards.Count == count - 1
                && !combat.Player.Deck.Cards.Contains(removed) && combat.Player.Creature.CurrentHp == hp
                && !combat.Player.Relics.OfType<NarakuUnleashedRelic>().Any(),
                $"{page}: Silence must remove exactly the selected deck card, then end without damage or the acceptance relic.");
        }
        GD.Print("PASS Naraku Silence: permanent chosen-card removal and event completion on all four pages.");
    }

    private static void VerifyNarakuEventEligibility()
    {
        var player = MegaCrit.Sts2.Core.Entities.Players.Player.CreateForNewRun<NinjaSlayerCharacter>(UnlockState.all, 1);
        var run = RunState.CreateForTest([player]);
        var model = ModelDb.Event<NarakuEvent>();
        Require(model.IsAllowed(run), "The starter deck qualifies for Naraku without any themed cards.");
        foreach (CardModel canonical in ModelDb.CardPool<NinjaSlayerCardPool>().AllCards)
        {
            CardModel card = canonical.ToMutable();
            card.Owner = player;
            player.Deck.AddInternal(card, -1, silent: true);
            Require(model.IsAllowed(run), $"Naraku eligibility must not depend on owning {card.Id}.");
            player.Deck.RemoveInternal(card, silent: true);
        }
        var other = MegaCrit.Sts2.Core.Entities.Players.Player.CreateForNewRun<MegaCrit.Sts2.Core.Models.Characters.Ironclad>(UnlockState.all, 2);
        Require(!model.IsAllowed(RunState.CreateForTest([other])), "Naraku remains limited to Ninja Slayer.");
        var duoNinja = MegaCrit.Sts2.Core.Entities.Players.Player.CreateForNewRun<NinjaSlayerCharacter>(UnlockState.all, 1);
        var duoOther = MegaCrit.Sts2.Core.Entities.Players.Player.CreateForNewRun<MegaCrit.Sts2.Core.Models.Characters.Ironclad>(UnlockState.all, 2);
        Require(model.IsAllowed(RunState.CreateForTest([duoNinja, duoOther])), "Mixed multiplayer parties with Ninja Slayer can encounter Naraku.");
        Require(!model.IsShared, "Naraku uses independent native player choices, not shared voting.");
        GD.Print("PASS Naraku event: starter and all card pools qualify, mixed multiplayer parties and independent choices enabled");
    }

    private static async Task VerifyNarakuMultiplayer()
    {
        using var combat = new OrbCombat(ninjaSlayer: true);
        var other = MegaCrit.Sts2.Core.Entities.Players.Player.CreateForNewRun<MegaCrit.Sts2.Core.Models.Characters.Ironclad>(UnlockState.all, 2);
        _ = RunState.CreateForTest([combat.Player, other]);
        combat.State.AddPlayer(other);
        other.ResetCombatState();
        other.Creature.SetCurrentHpInternal(10);
        var ninjaEvent = ModelDb.Event<NarakuEvent>().ToMutable();
        var otherEvent = ModelDb.Event<NarakuEvent>().ToMutable();
        await ninjaEvent.BeginEvent(combat.Player, null, false);
        await otherEvent.BeginEvent(other, null, false);
        await otherEvent.CurrentOptions.Single(option => option.TextKey.EndsWith(".ACCEPT_NARAKU")).Chosen();
        Require(otherEvent.IsFinished && !ninjaEvent.IsFinished
            && other.GetRelic<NarakuUnleashedRelic>() is not null
            && combat.Player.GetRelic<NarakuUnleashedRelic>() is null,
            "A non-Ninja teammate can independently accept Naraku without completing or granting rewards to the Ninja's event.");
        int hp = combat.Player.Creature.CurrentHp;
        for (int call = 0; call < 3; call++)
            await ninjaEvent.CurrentOptions.Single(option => option.TextKey.EndsWith(".CALL_NARAKU")).Chosen();
        Require(combat.Player.Creature.CurrentHp == hp - 18 && other.Creature.CurrentHp == 10,
            "Each player's call damage and event progression stay independent.");
        await ninjaEvent.CurrentOptions.Single(option => option.TextKey.EndsWith(".ACCEPT_NARAKU")).Chosen();
        var ninjaRelic = combat.Player.GetRelic<NarakuUnleashedRelic>()!;
        var otherRelic = other.GetRelic<NarakuUnleashedRelic>()!;
        await ninjaRelic.BeforeCombatStart();
        await otherRelic.BeforeCombatStart();
        await otherRelic.AfterPlayerTurnStart(Choice, other);
        Require(combat.Player.Creature.GetPowerAmount<NarakuLifePower>() == 30
            && other.Creature.GetPowerAmount<NarakuLifePower>() == 30
            && PileType.Hand.GetPile(other).Cards.OfType<BlackFlame>().Count() == 1
            && NinjaSlayerFormState.GetPresentation(combat.Player.Creature).Kind == NinjaSlayerFormKind.FullyReleasedNaraku
            && NinjaSlayerFormState.GetPresentation(other.Creature).Kind == NinjaSlayerFormKind.FullyReleasedNaraku
            && NinjaSlayerCombatAudioSet.For(other.Creature).FastAttack == NinjaSlayerCombatAudioSet.Naraku.FastAttack,
            "Both owners receive life, Black Flame, Naraku presentation and audio.");
        AddCard<StrikeIronclad>(combat);
        var ninjaSkill = AddCard<DefendIronclad>(combat);
        var otherAttack = combat.State.CreateCard<StrikeIronclad>(other);
        var otherSkill = combat.State.CreateCard<DefendIronclad>(other);
        await CardPileCmd.Add(otherAttack, PileType.Hand);
        await CardPileCmd.Add(otherSkill, PileType.Hand);
        Require(!Hook.ShouldPlay(combat.State, ninjaSkill, out _, AutoPlayType.None)
            && !Hook.ShouldPlay(combat.State, otherSkill, out _, AutoPlayType.None),
            "Both characters receive their own attack-priority restriction.");
        await Hook.AfterShuffle(combat.State, Choice, other);
        Require(!Hook.ShouldPlay(combat.State, ninjaSkill, out _, AutoPlayType.None)
            && Hook.ShouldPlay(combat.State, otherSkill, out _, AutoPlayType.None),
            "Only the shuffling owner's attack-priority restriction ends.");
        GD.Print("PASS Naraku mixed multiplayer: independent native event choices, call damage, rewards, full effects and Naraku appearance");
    }
}
