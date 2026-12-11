using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using NinjaSlayer.Code.Lifecycle;
using NinjaSlayer.Content;

namespace NinjaSlayer.Cards;

public sealed class ZazenDrink : NinjaSlayerStandaloneCardTemplate
{
    private static readonly NinjaSlayerCardSpec CardSpec = new(nameof(ZazenDrink), 1, CardType.Skill, CardRarity.Ancient, TargetType.Self, true);

    public override IEnumerable<CardKeyword> CanonicalKeywords => [
        CardKeyword.Exhaust
    ];

    public ZazenDrink() : base(CardSpec) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);
        foreach (CardModel card in PileType.Hand.GetPile(Owner).Cards.ToList())
        {
            await CardCmd.Exhaust(choiceContext, card);
        }

        using var drawBatch = NinjaSlayerDrawAnimationBatch.Enter(Owner);
        int missingCards = CardPile.MaxCardsInHand - PileType.Hand.GetPile(Owner).Cards.Count;
        if (missingCards > 0)
        {
            await CardPileCmd.Draw(choiceContext, missingCards, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
