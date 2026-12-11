using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;

namespace NinjaSlayer.Relics;

public sealed class AdhesiveEMPMineRelic : NinjaSlayerRelicTemplate
{
    public override RelicRarity Rarity => RelicRarity.Ancient;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(2)];

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.ForEnergy(this), StunIntent.GetStaticHoverTip()];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (Owner is not { } owner || player != owner || owner.PlayerCombatState?.TurnNumber != 1)
        {
            return;
        }

        Flash();
        await PlayerCmd.LoseEnergy(DynamicVars.Energy.IntValue, owner);
        if (owner.Creature.CombatState is not { } combatState)
        {
            return;
        }

        foreach (Creature enemy in combatState.HittableEnemies)
        {
            await CreatureCmd.Stun(enemy);
        }
    }
}
