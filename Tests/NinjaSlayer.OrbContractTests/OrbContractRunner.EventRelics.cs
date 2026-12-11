using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using NinjaSlayer.Cards.Standard;
using NinjaSlayer.Content;
using NinjaSlayer.Encounters;
using NinjaSlayer.Events;
using NinjaSlayer.Powers;
using NinjaSlayer.Relics;

namespace NinjaSlayer.OrbContractTests;

public partial class OrbContractRunner
{
    private static async Task VerifyEventRelics()
    {
        // 1. Verify vanilla STS2 character relic & potion pool parity (8 character relics: 1/1/2/3/1; 3 character potions: 1/1/1).
        var charRelics = ModelDb.RelicPool<NinjaSlayerRelicPool>().AllRelics
            .Where(r => r.Rarity is RelicRarity.Starter or RelicRarity.Common or RelicRarity.Uncommon or RelicRarity.Rare or RelicRarity.Shop)
            .ToList();
        Require(charRelics.Count == 8
            && charRelics.Count(r => r.Rarity == RelicRarity.Starter) == 1
            && charRelics.Count(r => r.Rarity == RelicRarity.Common) == 1
            && charRelics.Count(r => r.Rarity == RelicRarity.Uncommon) == 2
            && charRelics.Count(r => r.Rarity == RelicRarity.Rare) == 3
            && charRelics.Count(r => r.Rarity == RelicRarity.Shop) == 1
            && ModelDb.Relic<DogushaToolPouchRelic>().Rarity == RelicRarity.Shop,
            "Character relic pool must match vanilla 8-relic distribution (1 Starter, 1 Common, 2 Uncommon, 3 Rare, 1 Shop).");

        var charPotions = ModelDb.PotionPool<NinjaSlayerPotionPool>().AllPotions.ToList();
        Require(charPotions.Count == 3
            && charPotions.Count(p => p.Rarity == PotionRarity.Common) == 1
            && charPotions.Count(p => p.Rarity == PotionRarity.Uncommon) == 1
            && charPotions.Count(p => p.Rarity == PotionRarity.Rare) == 1,
            "Character potion pool must match vanilla 3-potion distribution (1 Common, 1 Uncommon, 1 Rare).");

        // 2. Bio-Ingot (BioBambooSplintRelic): 3 Regen at combat start (Turn 1 only).
        using (var combat = new OrbCombat())
        {
            var bioIngot = (BioBambooSplintRelic)ModelDb.Relic<BioBambooSplintRelic>().ToMutable();
            combat.Player.AddRelicInternal(bioIngot);
            Require(bioIngot.Rarity == RelicRarity.Event && ModelDb.Relic<BeppinShardRelic>().Rarity == RelicRarity.Event,
                "Both duel relics must remain event-only.");
            await bioIngot.AfterSideTurnStart(combat.Player.Creature.Side, [combat.Player.Creature], combat.State);
            Require(combat.Player.Creature.GetPowerAmount<RegenPower>() == 3, "Bio-Ingot must grant 3 Regen at combat start.");
            combat.Player.PlayerCombatState!.IncrementTurnNumber();
            combat.Player.PlayerCombatState!.IncrementTurnNumber();
            await bioIngot.AfterSideTurnStart(combat.Player.Creature.Side, [combat.Player.Creature], combat.State);
            Require(combat.Player.Creature.GetPowerAmount<RegenPower>() == 3, "Bio-Ingot must not trigger again after Turn 1.");
        }

        // 3. Beppin Shard (BeppinShardRelic): First Attack each combat hits one additional time (1->2, 2->3).
        using (var combat = new OrbCombat())
        {
            var fragment = (BeppinShardRelic)ModelDb.Relic<BeppinShardRelic>().ToMutable();
            combat.Player.AddRelicInternal(fragment);
            await fragment.BeforeCombatStart();
            int startHp = combat.Enemy.CurrentHp;
            await CardCmd.AutoPlay(Choice, AddCard<DefendIronclad>(combat), null);
            await CardCmd.AutoPlay(Choice, combat.Card(), combat.Enemy);
            Require(combat.Enemy.CurrentHp == startHp - 12, "Beppin Shard must make a 1-hit Strike hit twice (12 damage).");
            await CardCmd.AutoPlay(Choice, combat.Card(), combat.Enemy);
            Require(combat.Enemy.CurrentHp == startHp - 18, "Second Attack in the same combat must not gain an extra hit.");
            await fragment.AfterCombatEnd(null!);
            await fragment.BeforeCombatStart();
            int nextStartHp = combat.Enemy.CurrentHp;
            await CardCmd.AutoPlay(Choice, AddCard<TwinStrike>(combat), combat.Enemy);
            Require(combat.Enemy.CurrentHp == nextStartHp - 15, "Beppin Shard must reset next combat and turn 2-hit Twin Strike into 3 hits (15 damage).");
        }

        // 4. Verify 4 new character relics: BambooChasenRelic, SteelGrapplingClawRelic, BlackIronBracersRelic, FurinKazanScrollRelic.
        using (var combat = new OrbCombat())
        {
            var chasen = (BambooChasenRelic)ModelDb.Relic<BambooChasenRelic>().ToMutable();
            var claw = (SteelGrapplingClawRelic)ModelDb.Relic<SteelGrapplingClawRelic>().ToMutable();
            var bracers = (BlackIronBracersRelic)ModelDb.Relic<BlackIronBracersRelic>().ToMutable();
            var scroll = (FurinKazanScrollRelic)ModelDb.Relic<FurinKazanScrollRelic>().ToMutable();
            combat.Player.AddRelicInternal(chasen);
            combat.Player.AddRelicInternal(claw);
            combat.Player.AddRelicInternal(bracers);
            combat.Player.AddRelicInternal(scroll);

            await claw.BeforeSideTurnStart(Choice, combat.Player.Creature.Side, [combat.Player.Creature], combat.State);
            Require(combat.Enemy.GetPowerAmount<StrengthPower>() == -6, "Steel Grappling Claw must reduce ALL enemies' Strength by 6 on Turn 1.");

            var chado = combat.State.CreateCard<Chado>(combat.Player);
            await CardPileCmd.Add(chado, PileType.Hand);
            await PlayerCmd.SetEnergy(5, combat.Player);
            for (int i = 0; i < 4; i++)
                await CardPileCmd.Add(combat.State.CreateCard<DefendIronclad>(combat.Player), PileType.Draw);

            await CardCmd.AutoPlay(Choice, combat.Card(), combat.Enemy);
            await CardCmd.AutoPlay(Choice, AddCard<DefendIronclad>(combat), null);
            int blockBeforeChado = combat.Player.Creature.Block;
            int handBeforeChado = PileType.Hand.GetPile(combat.Player).Cards.Count;
            await CardCmd.AutoPlay(Choice, chado, null);
            Require(combat.Player.Creature.Block == blockBeforeChado + 4,
                "Bamboo Chasen must grant 4 Block when Chado exhausts.");
            Require(PileType.Hand.GetPile(combat.Player).Cards.Count == handBeforeChado - 1 + 2,
                "Furin Kazan Scroll must draw 2 cards after playing Attack, Skill, and Status in the same turn.");

            await CreatureCmd.Damage(Choice, combat.Player.Creature, 4, ValueProp.Move, combat.Enemy);
            Require(combat.Player.Creature.GetPowerAmount<KaratePower>() == 4,
                "Black-Iron Bracers must grant 4 Karate the first time an enemy attack is fully blocked.");
            await CreatureCmd.Damage(Choice, combat.Player.Creature, 2, ValueProp.Move, combat.Enemy);
            Require(combat.Player.Creature.GetPowerAmount<KaratePower>() == 4,
                "Black-Iron Bracers must only trigger once per turn.");
        }

        // 5. Preserve temporary-HP vs native Centennial Puzzle life-loss regression matrix.
        foreach (string scenario in new[] { "real", "self", "absorbed", "depleted", "overflow", "blocked", "buffer", "evasion", "zero" })
        {
            using var combat = new OrbCombat();
            var player = combat.Player.Creature;
            var puzzle = (CentennialPuzzle)ModelDb.Relic<CentennialPuzzle>().ToMutable();
            combat.Player.AddRelicInternal(puzzle);
            for (int i = 0; i < 8; i++)
                await CardPileCmd.Add(combat.State.CreateCard<DefendIronclad>(combat.Player), PileType.Draw);
            if (scenario is "absorbed" or "depleted" or "overflow")
                await PowerCmd.Apply<NarakuLifePower>(Choice, player, scenario == "absorbed" ? 20 : scenario == "depleted" ? 2 : 1, player, null);
            if (scenario == "blocked") await CreatureCmd.GainBlock(player, 9, ValueProp.Unpowered, null);
            if (scenario == "buffer") await PowerCmd.Apply<BufferPower>(Choice, player, 1, player, null);
            if (scenario == "evasion") await PowerCmd.Apply<EvasionPower>(Choice, player, 1, player, null);
            _ = Hook.ModifyHpLost(combat.Player.RunState, combat.State, player, 2, ValueProp.Unpowered,
                combat.Enemy, null,
#if NINJASLAYER_CHANNEL_PREVIEW
                MegaCrit.Sts2.Core.Entities.Creatures.DamagePreviewTiming.Immediate,
#endif
                HpLossHookPhase.All, out _);
            Require(!puzzle.UsedThisCombat, "Preview activated life-loss relics.");
            var results = await CreatureCmd.Damage(Choice, player, scenario == "zero" ? 0 : 2,
                scenario == "evasion" ? ValueProp.Move : ValueProp.Unpowered, scenario == "self" ? player : combat.Enemy);
            bool triggers = scenario is not ("absorbed" or "depleted" or "blocked" or "buffer" or "evasion" or "zero");
            Require(puzzle.UsedThisCombat == triggers && PileType.Hand.GetPile(combat.Player).Cards.Count == (triggers ? 3 : 0),
                $"{scenario}: native Puzzle must trigger once only on real life loss.");
            if (scenario is "absorbed" or "depleted")
                Require(results.Single().UnblockedDamage == 0, "Centennial compatibility changed the shared damage result.");
        }

        // 6. Preserve two-player serialized event relic reward contract.
        foreach (RelicModel canonical in new RelicModel[] { ModelDb.Relic<BioBambooSplintRelic>(), ModelDb.Relic<BeppinShardRelic>() })
        {
            using var f = new DarkStrikeFixture(multiplayer: true);
            var room = new CombatRoom(ModelDb.Encounter<DarkNinjaEncounter>().ToMutable(), f.Run)
            {
                ParentEventId = canonical is BioBambooSplintRelic ? ModelDb.Event<TheMovingJungleEvent>().Id : ModelDb.Event<GloryOfKyotoEvent>().Id,
                ShouldResumeParentEventAfterCombat = false
            };
            room.MarkPreFinished();
            foreach (var player in f.Run.Players)
                room.AddExtraReward(player, new RelicReward(canonical.ToMutable(), player));
            var reloadedRoom = CombatRoom.FromSerializable(room.ToSerializable(), f.Run);
            foreach (var player in f.Run.Players)
            {
                var reward = reloadedRoom.ExtraRewards[player].OfType<RelicReward>().Single();
                Require(reward.Relic?.Id == canonical.Id && reward.Player == player
                    && !player.Relics.Any(relic => relic.Id == canonical.Id),
                    "Saved manual reward lost its model/owner or granted itself.");
                if (canonical is BioBambooSplintRelic)
                {
                    var rewards = new RewardsSet(player).WithRewardsFromRoom(reloadedRoom);
                    Require(rewards.Rewards.Count == 1 && rewards.Rewards[0] == reward,
                        "Reloaded duel regenerated ordinary/random relic rewards.");
                }
                if (player == f.Combat.Player) await reward.SelectUnsynchronized();
                else reward.OnSkipped();
                Require(player.Relics.Count(relic => relic.Id == canonical.Id) == (player == f.Combat.Player ? 1 : 0),
                    "Native event relic reward ignored collection or skipping.");
            }
        }
        GD.Print("PASS event & character relics: 8-relic/3-potion pool parity, Bio-Ingot Regen, Beppin extra hit, Chasen, Claw, Bracers, Furin Kazan Scroll, Puzzle and reload");
    }
}
