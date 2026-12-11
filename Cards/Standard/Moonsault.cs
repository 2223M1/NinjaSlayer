using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace NinjaSlayer.Cards.Standard;

public sealed class Moonsault : NinjaSlayerUncommonCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    public Moonsault() : base(nameof(Moonsault), 1, CardType.Skill, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int count = DynamicVars.Cards.IntValue;
        HashSet<CardModel> preExistingDiscard =
            new(PileType.Discard.GetPile(Owner).Cards, ReferenceEqualityComparer.Instance);

        IEnumerable<CardModel> discarded = await CardSelectCmd.FromHandForDiscard(
            choiceContext,
            Owner,
            new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt, count),
            null,
            this);
        await CardCmd.Discard(choiceContext, discarded);

        int pickCount = Math.Min(count, CardPile.MaxCardsInHand - PileType.Hand.GetPile(Owner).Cards.Count);
        if (pickCount > 0)
        {
            IEnumerable<CardModel> toHand = await CardSelectCmd.FromCombatPile(
                choiceContext,
                PileType.Discard.GetPile(Owner),
                Owner,
                new CardSelectorPrefs(SelectionScreenPrompt, pickCount),
                card => preExistingDiscard.Contains(card));
            await CardPileCmd.Add(toHand, PileType.Hand);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1);
}
