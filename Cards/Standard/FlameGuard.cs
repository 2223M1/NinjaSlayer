using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using NinjaSlayer.Code.Commands;
using NinjaSlayer.Content;
using NinjaSlayer.Powers;

namespace NinjaSlayer.Cards.Standard;

public sealed class FlameGuard : NinjaSlayerCommonCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new NarakuLifeVar(11)];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromPower<NarakuLifePower>(), .. HoverTipFactory.FromCardWithCardHoverTips<BlackFlame>()];

    public FlameGuard()
        : base(nameof(FlameGuard), 2, CardType.Skill, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);
        await PowerCmd.Apply<NarakuLifePower>(choiceContext, Owner.Creature,
            DynamicVars.NarakuLife().BaseValue, Owner.Creature, this);
        await NinjaSlayerCardCmd.AddGeneratedCard<BlackFlame>(Owner, PileType.Discard);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.NarakuLife().UpgradeValueBy(3);
    }
}
