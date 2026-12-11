using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using NinjaSlayer.Code.ExternalAnimations;
using NinjaSlayer.Code.Lifecycle;
using NinjaSlayer.Code.Nodes;
using NinjaSlayer.Code.Combat;
using NinjaSlayer.Content;
using NinjaSlayer.Orbs;
using STS2RitsuLib.Scaffolding.Content;

namespace NinjaSlayer.Powers;

public sealed class HellTornadoPower : NinjaSlayerPowerTemplate
{
    private const float RiseDistance = 220f;
    private const float RiseDuration = 0.3f;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerAssetProfile AssetProfile =>
        NinjaSlayerPowerAssets.Named(nameof(HellTornadoPower));

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (power != this || amount <= 0)
        {
            return;
        }

        Flash();
        NinjaSlayerRapidAnimationCoordinator.CancelVisualTailForAction(Owner);
        Task presentation = Task.WhenAll(
            ByrdRiseAnimation.Play(Owner, RiseDistance),
            NinjaSlayerHellTornadoVisual.Get(Owner)?.Accelerate(CombatActionTimingRuntime.VisualSeconds(RiseDuration))
                ?? Task.CompletedTask);
        if (RapidCardPresentationContext.IsActive)
        {
            _ = TaskHelper.RunSafely(presentation);
        }
        else
        {
            await presentation;
        }
    }

    public override async Task AfterAutoPrePlayPhaseEnteredEarly(
        PlayerChoiceContext choiceContext,
        Player player)
    {
        if (player != Owner.Player)
        {
            return;
        }

        Flash();
        if (ShurikenOrb.Find(player) is { } stock)
        {
            // Turn-start effects run outside card pacing. Each throw already owns its flight delay.
            using var pacing = CombatPresentationPacingScope.Begin(CombatPresentationPacingPolicy.ComboDamage);
            await stock.FireConsumedVolley(choiceContext, Math.Max(1, Amount), null);
        }

        if (NinjaSlayerHellTornadoVisual.Get(Owner) is { } tornado)
            await tornado.Decelerate(CombatActionTimingRuntime.VisualSeconds(RiseDuration));
        await ByrdFallAnimation.Play(Owner, RiseDistance);
        NinjaSlayerCombatAnimations.StopSoarSpinAndReturnToIdle(Owner);
        await PowerCmd.Remove<SoarPower>(Owner);
        await PowerCmd.Remove(this);
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        NinjaSlayerHellTornadoVisual.Get(oldOwner)?.Reset();
        if (SoarVisualState.IsAirborne(oldOwner))
        {
            SoarVisualState.ResetVisualsToGround(oldOwner);
            HopAnimation.SyncBasePosition(oldOwner, Vector2.Zero);
        }

        NinjaSlayerCombatAnimations.StopSoarSpinAndReturnToIdle(oldOwner);
        return Task.CompletedTask;
    }
}
