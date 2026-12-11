using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;

namespace NinjaSlayer.Relics;

public sealed class BeppinShardRelic : NinjaSlayerRelicTemplate
{
    private bool _usedThisCombat;
    private CardPlay? _activeFirstAttackPlay;

    public override RelicRarity Rarity => RelicRarity.Event;

    public override Task BeforeCombatStart()
    {
        _usedThisCombat = false;
        _activeFirstAttackPlay = null;
        Status = RelicStatus.Active;
        return Task.CompletedTask;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (!_usedThisCombat
            && _activeFirstAttackPlay == null
            && cardPlay.Card.Owner == Owner
            && cardPlay.Card.Type == CardType.Attack)
        {
            _activeFirstAttackPlay = cardPlay;
            Flash();
        }

        return Task.CompletedTask;
    }

    public override int ModifyAttackHitCount(AttackCommand attack, int hitCount)
    {
        if (_usedThisCombat
            || attack.ModelSource is not CardModel { Type: CardType.Attack } card
            || card.Owner != Owner)
        {
            return hitCount;
        }

        if (_activeFirstAttackPlay != null && card != _activeFirstAttackPlay.Card)
        {
            return hitCount;
        }

        return hitCount + 1;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay == _activeFirstAttackPlay)
        {
            _usedThisCombat = true;
            _activeFirstAttackPlay = null;
            Status = RelicStatus.Normal;
        }

        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _usedThisCombat = false;
        _activeFirstAttackPlay = null;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }
}
