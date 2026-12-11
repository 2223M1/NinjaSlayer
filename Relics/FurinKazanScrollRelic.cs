using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Rooms;

namespace NinjaSlayer.Relics;

public sealed class FurinKazanScrollRelic : NinjaSlayerRelicTemplate
{
    private bool _playedAttack;
    private bool _playedSkill;
    private bool _playedStatus;
    private bool _triggeredThisTurn;

    public override RelicRarity Rarity => RelicRarity.Rare;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!CombatManager.Instance.IsInProgress || _triggeredThisTurn || cardPlay.Card.Owner != Owner)
        {
            return;
        }

        switch (cardPlay.Card.Type)
        {
            case CardType.Attack:
                _playedAttack = true;
                break;
            case CardType.Skill:
                _playedSkill = true;
                break;
            case CardType.Status:
                _playedStatus = true;
                break;
            default:
                return;
        }

        if (!_playedAttack || !_playedSkill || !_playedStatus)
        {
            return;
        }

        _triggeredThisTurn = true;
        Flash();
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (participants.Contains(Owner.Creature))
        {
            ResetTurnState();
        }

        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ResetTurnState();
        return Task.CompletedTask;
    }

    private void ResetTurnState()
    {
        _playedAttack = false;
        _playedSkill = false;
        _playedStatus = false;
        _triggeredThisTurn = false;
    }
}
