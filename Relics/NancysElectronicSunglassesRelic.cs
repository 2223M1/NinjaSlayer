using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace NinjaSlayer.Relics;

public sealed class NancysElectronicSunglassesRelic : NinjaSlayerRelicTemplate
{
    private const string PromptKey = "NINJA_SLAYER_RELIC_NANCYS_ELECTRONIC_SUNGLASSES_RELIC.selectionScreenPrompt";

    public override RelicRarity Rarity => RelicRarity.Ancient;

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1), new DynamicVar("CostReduction", 1)];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (Owner is not { } owner || player != owner || owner.PlayerCombatState?.TurnNumber != 1)
        {
            return;
        }

        CardPile drawPile = PileType.Draw.GetPile(owner);
        if (drawPile.Cards.Count == 0 || PileType.Hand.GetPile(owner).Cards.Count >= CardPile.MaxCardsInHand)
        {
            return;
        }

        Flash();
        CardModel? selected = (await CardSelectCmd.FromCombatPile(
            choiceContext,
            drawPile,
            owner,
            new CardSelectorPrefs(new LocString("relics", PromptKey), DynamicVars.Cards.IntValue))).FirstOrDefault();
        if (selected != null)
        {
            selected.EnergyCost.AddThisTurnOrUntilPlayed(-DynamicVars["CostReduction"].IntValue);
            await CardPileCmd.Add(selected, PileType.Hand);
        }
    }
}
