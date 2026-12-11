using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Unlocks;
using NinjaSlayer.Cards.Standard;
using NinjaSlayer.Code.Commands;
using NinjaSlayer.Powers;

namespace NinjaSlayer.OrbContractTests;

public partial class OrbContractRunner
{
    private static async Task VerifyRelease113Cards()
    {
        if (!_hasPresentationResources)
        {
            string localizationRoot = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../../NinjaSlayer/localization"));
            string lang = MegaCrit.Sts2.Core.Localization.LocManager.Instance.Language;
            MegaCrit.Sts2.Core.Localization.LocManager.Instance.GetTable("cards").MergeWith(
                System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(
                    System.IO.File.ReadAllText(Path.Combine(localizationRoot, lang, "cards.json")))!);
        }
        foreach (bool upgraded in new[] { false, true })
        {
            using var combat = new OrbCombat(ninjaSlayer: true);
            await CardCmd.AutoPlay(Choice, AddCard<Macaco>(combat, upgraded: upgraded), null);
            Require(PileType.Discard.GetPile(combat.Player).Cards.OfType<BlackFlame>().Count() == 2
                && !PileType.Hand.GetPile(combat.Player).Cards.OfType<BlackFlame>().Any(),
                "Macaco must generate both Black Flames in the discard pile.");
            var owner = combat.Player.Creature;
            int hp = owner.CurrentHp;
            await CreatureCmd.GainBlock(owner, 4, MegaCrit.Sts2.Core.ValueProps.ValueProp.Unpowered, null);
            int layers = upgraded ? 2 : 1;
            for (int i = 0; i < layers; i++)
                await CreatureCmd.Damage(Choice, owner, 10, MegaCrit.Sts2.Core.ValueProps.ValueProp.Move, combat.Enemy);
            Require(owner.CurrentHp == hp && owner.Block == 4 && !owner.HasPower<EvasionPower>(),
                "Macaco must evade each owned layer without losing HP or Block.");
            await CreatureCmd.Damage(Choice, owner, 10, MegaCrit.Sts2.Core.ValueProps.ValueProp.Move, combat.Enemy);
            Require(owner.CurrentHp == hp - 6 && owner.Block == 0, "Macaco incorrectly evaded after its last layer.");
        }
        GD.Print("PASS Macaco base/upgrade: isolated damage commands outside a monster move consume one layer and protect HP/Block.");
        foreach (bool upgraded in new[] { false, true })
        foreach (int stock in new[] { 0, 1, 3 })
        {
            using var combat = new OrbCombat();
            var jump = AddCard<SpiralJump>(combat, upgraded: upgraded);
            await PowerCmd.Apply<FocusPower>(Choice, combat.Player.Creature, 2, combat.Player.Creature, null);
            if (stock > 0) await AddStock(combat.Player, stock);
            await CardCmd.AutoPlay(Choice, jump, null);
            Require(combat.Enemy.CurrentHp == 1000 - (upgraded ? 12 : 8) - stock * 8 && combat.Stock == 0,
                "Spiral Jump must attack before consuming the existing stock once; empty stock is not replenished.");
            var moon = AddCard<Moonsault>(combat, upgraded: upgraded);
            Require(moon.EnergyCost.GetWithModifiers(CostModifiers.Local) == 1 && !moon.Keywords.Contains(CardKeyword.Retain),
                "Moonsault costs one energy and does not retain.");
            int count = upgraded ? 3 : 2;
            var handCards = Enumerable.Range(0, count + 1).Select(_ => AddCard<DefendIronclad>(combat)).ToArray();
            var preDiscard = Enumerable.Range(0, count + 1).Select(_ => AddCard<StrikeIronclad>(combat, PileType.Discard)).ToArray();
            int selections = 0;
            using var selector = UseCardSelector(new SelectCards(options =>
            {
                if (selections++ == 0)
                {
                    Require(handCards.All(options.Contains), "Moonsault first selects hand cards to discard.");
                    return handCards.Take(count);
                }
                Require(preDiscard.All(options.Contains) && !handCards.Any(options.Contains),
                    "Moonsault must offer only pre-existing discard cards, excluding newly discarded cards.");
                return preDiscard.Take(count);
            }));
            await CardCmd.AutoPlay(Choice, moon, null);
            Require(handCards.Take(count).All(c => c.Pile?.Type == PileType.Discard)
                && preDiscard.Take(count).All(c => c.Pile?.Type == PileType.Hand),
                "Moonsault must discard 2/3 hand cards and move 2/3 pre-existing discard cards into Hand.");
        }
        foreach (bool upgraded in new[] { false, true })
        foreach (PileType destination in new[] { PileType.Hand, PileType.Draw, PileType.Discard })
        {
            using var combat = new OrbCombat();
            await CardCmd.AutoPlay(Choice, AddCard<TurningPoint>(combat, upgraded: upgraded), null);
            await CardCmd.AutoPlay(Choice, AddCard<TurningPoint>(combat), null);
            await PowerCmd.Apply<DevourFlamePower>(Choice, combat.Player.Creature, 2, combat.Player.Creature, null);
            int draw = upgraded ? 3 : 2;
            for (int i = 0; i < draw * 3 + 2; i++) AddCard<StrikeIronclad>(combat, PileType.Draw);
            foreach (CardModel status in new CardModel[] { combat.State.CreateCard<Chado>(combat.Player),
                         combat.State.CreateCard<BlackFlame>(combat.Player), combat.State.CreateCard<Wound>(combat.Player) })
            {
                await CardPileCmd.AddGeneratedCardToCombat(status, destination, combat.Player);
                Require(!PileType.Hand.GetPile(combat.Player).Cards.OfType<StrikeIronclad>().Any(),
                    $"Generating a Status in {destination} must not trigger Turning Point.");
                if (status.Pile?.Type == PileType.Draw) await CardPileCmd.Add(status, PileType.Discard);
                await CardPileCmd.Add(status, PileType.Draw, CardPilePosition.Top);
                await CardPileCmd.Draw(Choice, 1, combat.Player);
                Require(PileType.Hand.GetPile(combat.Player).Cards.OfType<StrikeIronclad>().Count() == draw,
                    $"Stacked Turning Point must draw {draw} when {status.Id} is drawn (upgraded={upgraded}).");
                foreach (var old in PileType.Hand.GetPile(combat.Player).Cards.ToArray())
                    await CardPileCmd.RemoveFromCombat(old);
            }
            Require(combat.Player.Creature.GetPowerAmount<NarakuLifePower>() == 0,
                "Devour Flame must not trigger from Turning Point's draws.");
        }
        using (var combat = new OrbCombat())
        {
            await PowerCmd.Apply<TurningPointPower>(Choice, combat.Player.Creature, 1, combat.Player.Creature, null);
            for (int i = 0; i < 5; i++) AddCard<StrikeIronclad>(combat, PileType.Draw);
            var other = Player.CreateForNewRun<Ironclad>(UnlockState.all, 2);
            other.InitializeSeed("resilience-other");
            combat.State.AddPlayer(other);
            other.ResetCombatState();
            var otherStatus = combat.State.CreateCard<Wound>(other);
            await CardPileCmd.Add(otherStatus, PileType.Draw);
            await CardPileCmd.Add(combat.State.CreateCard<DefendIronclad>(other), PileType.Draw, CardPilePosition.Bottom);
            await CardPileCmd.Draw(Choice, 1, other);
            Require(PileType.Hand.GetPile(other).Cards.SequenceEqual([otherStatus])
                && !PileType.Hand.GetPile(combat.Player).Cards.Any(), "A teammate's Status draw must not trigger either hand.");
            foreach (Player? creator in new Player?[] { other, null })
                await CardPileCmd.AddGeneratedCardToCombat(combat.State.CreateCard<Wound>(combat.Player), PileType.Discard, creator);
            var oldStatus = AddCard<Wound>(combat, PileType.Discard);
            await CardPileCmd.Add(oldStatus, PileType.Hand);
            Require(PileType.Hand.GetPile(combat.Player).Cards.Count == 1,
                "Other/null creators and existing Status movement must not draw.");
            await NinjaSlayerCardCmd.AddGeneratedCard<DefendIronclad>(combat.Player, PileType.Discard);
            Require(PileType.Hand.GetPile(combat.Player).Cards.Count == 1,
                "Generating an owned non-Status card must not draw.");
            while (PileType.Hand.GetPile(combat.Player).Cards.Count < CardPile.MaxCardsInHand) AddCard<DefendIronclad>(combat);
            int drawCount = PileType.Draw.GetPile(combat.Player).Cards.Count;
            await NinjaSlayerCardCmd.AddGeneratedCard<Wound>(combat.Player, PileType.Hand);
            Require(PileType.Draw.GetPile(combat.Player).Cards.Count == drawCount
                && PileType.Discard.GetPile(combat.Player).Cards.OfType<Wound>().Any(),
                "Full-hand generation retains native overflow and cannot overdraw.");
            other.PlayerCombatState!.AfterCombatEnd();
        }
        GD.Print("PASS 1.0.13 cards: Spiral eight/twelve and one volley, Moonsault one/zero retained double volley, drawn Status, stacking, owner isolation and full hand.");
    }
}
