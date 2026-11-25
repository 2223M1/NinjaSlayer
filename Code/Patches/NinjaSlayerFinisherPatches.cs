using HarmonyLib;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using NinjaSlayer.Code.ExternalAnimations;
using NinjaSlayer.Content;
using STS2RitsuLib.Patching.Models;

namespace NinjaSlayer.Code.Patches;

public sealed class NinjaSlayerFinisherAttackCommandPatch : IPatchMethod
{
    public static string PatchId => "ninjaslayer_finisher_attack_command";
    public static string Description => "Route all eligible NinjaSlayer card attack commands through the finisher system.";
    public static bool IsCritical => true;

    public static ModPatchTarget[] GetTargets() =>
    [
        new(
            typeof(AttackCommand),
            nameof(AttackCommand.Execute),
            [typeof(PlayerChoiceContext)])
    ];

    public static bool Prefix(
        AttackCommand __instance,
        PlayerChoiceContext? choiceContext,
        ref Task<AttackCommand> __result)
    {
        if (!NinjaSlayerFinisherCinematic.TryInterceptAttackCommand(__instance, choiceContext, out Task<AttackCommand>? result))
        {
            return true;
        }

        __result = result!;
        return false;
    }
}

public sealed class NinjaSlayerFinisherLethalDamagePatch : IPatchMethod
{
    public static string PatchId => "ninjaslayer_finisher_lethal_damage";
    public static string Description => "Defer guaranteed lethal damage until the finisher pose completes.";
    public static bool IsCritical => true;

#if NINJASLAYER_CHANNEL_PREVIEW
    [ThreadStatic]
    private static DamageResult? _applyingDamageResult;

    private static readonly AccessTools.FieldRef<DamageResult, int> UnblockedDamageRef =
        AccessTools.FieldRefAccess<DamageResult, int>("<UnblockedDamage>k__BackingField");
    private static readonly AccessTools.FieldRef<DamageResult, bool> WasTargetKilledRef =
        AccessTools.FieldRefAccess<DamageResult, bool>("<WasTargetKilled>k__BackingField");
    private static readonly AccessTools.FieldRef<DamageResult, int> OverkillDamageRef =
        AccessTools.FieldRefAccess<DamageResult, int>("<OverkillDamage>k__BackingField");

    private static void SyncDamageResult(DamageResult result, HpLossResult hpLoss)
    {
        UnblockedDamageRef(result) = hpLoss.hpLost;
        WasTargetKilledRef(result) = hpLoss.killed;
        OverkillDamageRef(result) = hpLoss.overkillAmount;
    }

    internal static HpLossResult ApplyResultHpLoss(Creature receiver, DamageResult result)
    {
        DamageResult? previous = _applyingDamageResult;
        _applyingDamageResult = result;
        try
        {
            HpLossResult hpLoss = receiver.LoseHpInternal(result.UnblockedDamage);
            if (hpLoss.hpLost != result.UnblockedDamage || hpLoss.killed != result.WasTargetKilled)
            {
                SyncDamageResult(result, hpLoss);
            }
            return hpLoss;
        }
        finally
        {
            _applyingDamageResult = previous;
        }
    }

    public static ModPatchTarget[] GetTargets() =>
        [new(typeof(Creature), nameof(Creature.LoseHpInternal), [typeof(decimal), typeof(bool)])];

    [HarmonyPriority(Priority.Last)]
    public static void Prefix(
        Creature __instance,
        ref decimal amount,
        bool dryRun,
        bool __runOriginal,
        out FinisherProtectionToken? __state)
    {
        __state = null;
        if (dryRun || !__runOriginal) return;

        if (_applyingDamageResult is { } currentResult && ReferenceEquals(currentResult.Receiver, __instance))
        {
            if (__instance.Player?.Character is INinjaSlayerCharacter && !currentResult.Props.IsPoweredAttack()) return;
            decimal unclampedAmount = (decimal)currentResult.UnblockedDamage + currentResult.OverkillDamage;
            FinisherProtectionService.TryProtectLethalDamage(__instance, ref unclampedAmount, out __state);
            if (__state != null)
            {
                amount = unclampedAmount;
            }
            return;
        }

        if (__instance.Player?.Character is INinjaSlayerCharacter) return;
        FinisherProtectionService.TryProtectLethalDamage(__instance, ref amount, out __state);
    }

    [HarmonyPriority(Priority.First)]
    public static void Postfix(
        Creature __instance,
        HpLossResult __result,
        bool dryRun,
        bool __runOriginal,
        FinisherProtectionToken? __state)
    {
        if (dryRun || __state == null) return;

        DamageResult result;
        if (_applyingDamageResult is { } currentResult && ReferenceEquals(currentResult.Receiver, __instance))
        {
            SyncDamageResult(currentResult, __result);
            result = currentResult;
        }
        else
        {
            result = new DamageResult(__instance, ValueProp.Move)
            {
                UnblockedDamage = __result.hpLost,
                WasTargetKilled = __result.killed,
                OverkillDamage = __result.overkillAmount
            };
        }

        FinisherProtectionService.ConfirmProtectedDamageResult(result, __runOriginal, __state);
    }
#else
    public static ModPatchTarget[] GetTargets() =>
        [new(typeof(Creature), nameof(Creature.LoseHpInternal), [typeof(decimal), typeof(MegaCrit.Sts2.Core.ValueProps.ValueProp)])];

    [HarmonyPriority(Priority.Last)]
    public static void Prefix(
        Creature __instance,
        ref decimal amount,
        ValueProp props,
        bool __runOriginal,
        out FinisherProtectionToken? __state)
    {
        __state = null;
        // Hextech's earlier prefix may resolve this hit as a living, dying-state creature.
        if (!__runOriginal || (__instance.Player?.Character is INinjaSlayerCharacter && !props.IsPoweredAttack())) return;
        FinisherProtectionService.TryProtectLethalDamage(__instance, ref amount, out __state);
    }

    [HarmonyPriority(Priority.First)]
    public static void Postfix(
        DamageResult? __result,
        bool __runOriginal,
        FinisherProtectionToken? __state)
    {
        FinisherProtectionService.ConfirmProtectedDamageResult(__result, __runOriginal, __state);
    }
#endif

    [HarmonyPriority(Priority.Last)]
    public static Exception? Finalizer(Exception? __exception, FinisherProtectionToken? __state)
    {
        FinisherProtectionService.FinalizeLethalProtection(__state);
        return __exception;
    }
}

#if NINJASLAYER_CHANNEL_PREVIEW
public sealed class NinjaSlayerFinisherApplyDamageResultPatch : IPatchMethod
{
    public static string PatchId => "ninjaslayer_finisher_apply_damage_result";
    public static string Description => "Bind applied HP losses back to their originating DamageResult for finisher deferral.";
    public static bool IsCritical => true;

    public static ModPatchTarget[] GetTargets()
    {
        MethodInfo apply = AccessTools.DeclaredMethod(
            typeof(CreatureCmd),
            "ApplyDamageResults",
            [typeof(IRunState), typeof(ICombatState), typeof(DamageResults)])
            ?? throw new MissingMethodException(typeof(CreatureCmd).FullName, "ApplyDamageResults");
        Type stateMachine = apply.GetCustomAttribute<AsyncStateMachineAttribute>()?.StateMachineType
            ?? throw new MissingMethodException(typeof(CreatureCmd).FullName, "ApplyDamageResults state machine");
        return [new(stateMachine, nameof(IAsyncStateMachine.MoveNext), Type.EmptyTypes)];
    }

    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        List<CodeInstruction> code = instructions.ToList();
        MethodInfo getUnblocked = AccessTools.PropertyGetter(typeof(DamageResult), nameof(DamageResult.UnblockedDamage))
            ?? throw new MissingMethodException(typeof(DamageResult).FullName, nameof(DamageResult.UnblockedDamage));
        MethodInfo intToDecimal = AccessTools.Method(typeof(decimal), "op_Implicit", [typeof(int)])
            ?? throw new MissingMethodException(typeof(decimal).FullName, "op_Implicit");
        MethodInfo loseHp = AccessTools.Method(typeof(Creature), nameof(Creature.LoseHpInternal), [typeof(decimal), typeof(bool)])
            ?? throw new MissingMethodException(typeof(Creature).FullName, nameof(Creature.LoseHpInternal));
        MethodInfo replacement = AccessTools.Method(
            typeof(NinjaSlayerFinisherLethalDamagePatch),
            nameof(NinjaSlayerFinisherLethalDamagePatch.ApplyResultHpLoss))
            ?? throw new MissingMethodException(typeof(NinjaSlayerFinisherLethalDamagePatch).FullName, nameof(NinjaSlayerFinisherLethalDamagePatch.ApplyResultHpLoss));

        var rewritten = new List<CodeInstruction>(code.Count);
        int replaced = 0;
        for (int index = 0; index < code.Count; index++)
        {
            if (index + 3 < code.Count
                && code[index].Calls(getUnblocked)
                && code[index + 1].Calls(intToDecimal)
                && code[index + 2].opcode == OpCodes.Ldc_I4_0
                && code[index + 3].Calls(loseHp))
            {
                if (code[index + 1].labels.Count != 0 || code[index + 1].blocks.Count != 0
                    || code[index + 2].labels.Count != 0 || code[index + 2].blocks.Count != 0
                    || code[index + 3].labels.Count != 0 || code[index + 3].blocks.Count != 0)
                {
                    throw new InvalidOperationException("Unexpected jump target inside ApplyDamageResults LoseHpInternal call sequence.");
                }

                rewritten.Add(new CodeInstruction(OpCodes.Call, replacement)
                    .MoveLabelsFrom(code[index])
                    .MoveBlocksFrom(code[index]));
                replaced++;
                index += 3;
                continue;
            }

            rewritten.Add(code[index]);
        }

        if (replaced != 3)
        {
            throw new InvalidOperationException($"Expected 3 LoseHpInternal call sites in ApplyDamageResults, matched {replaced}.");
        }

        return rewritten;
    }
}
#endif

public sealed class NinjaSlayerFinisherDamageNumberPatch : IPatchMethod
{
    public static string PatchId => "ninjaslayer_finisher_damage_number";
    public static string Description => "Display unclamped hit values while finisher victims remain at one HP.";
    public static bool IsCritical => true;

    public static ModPatchTarget[] GetTargets() =>
    [
        new(
            typeof(NDamageNumVfx),
            nameof(NDamageNumVfx.Create),
            [typeof(Creature), typeof(DamageResult)])
    ];

    public static bool Prefix(
        Creature target,
        DamageResult result,
        ref NDamageNumVfx? __result)
    {
        if (!FinisherProtectionService.TryTakeDamageDisplayOverride(result, out int displayDamage))
        {
            return true;
        }

        __result = NDamageNumVfx.Create(target, displayDamage);
        return false;
    }
}

public sealed class YamotoKokiOrigamiMissileHitSparkPatch : IPatchMethod
{
    public static string PatchId => "yamoto_koki_origami_missile_hit_spark";
    public static string Description => "Use the project-local pink HitSpark for origami missile damage.";
    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() =>
    [
        new(
            typeof(NHitSparkVfx),
            nameof(NHitSparkVfx.Create),
            [typeof(Creature), typeof(bool)])
    ];

    public static bool Prefix(
        Creature target,
        bool requireInteractable,
        ref NHitSparkVfx? __result)
    {
        if (!YamotoKokiOrigamiMissileHitSparkScope.TryCreate(
                target,
                requireInteractable,
                out NHitSparkVfx? hitSpark))
        {
            return true;
        }

        __result = hitSpark;
        return false;
    }
}

public sealed class NinjaSlayerFinisherCardVisualPatch : IPatchMethod
{
    public static string PatchId => "ninjaslayer_finisher_card_visual_suppression";
    public static string Description => "Hide played and generated card visuals during enhanced finishers.";
    public static bool IsCritical => true;

    public static ModPatchTarget[] GetTargets() =>
        [new(typeof(NCard), nameof(NCard._EnterTree))];

    public static void Postfix(NCard __instance)
    {
        FinisherCardVisualSuppression.OnCardEnteredTree(__instance);
    }
}

public sealed class NinjaSlayerFinisherDeathStartPatch : IPatchMethod
{
    public static string PatchId => "ninjaslayer_finisher_death_start";
    public static string Description => "Apply finisher knockback on the first frame of the original death animation.";
    public static bool IsCritical => true;

    public static ModPatchTarget[] GetTargets() =>
        [new(typeof(NCreature), nameof(NCreature.StartDeathAnim), [typeof(bool)])];

    public static void Prefix(NCreature __instance)
    {
        if (__instance.DeathAnimationTask == null || __instance.DeathAnimationTask.IsCompleted)
        {
            AlabamaDropAnimation.ReleaseVictimBeforeDeath(__instance);
            FinisherSessionRegistry.GetActiveSession()?.NotifyDeathAnimationStarting(__instance);
        }
    }
}

public sealed partial class NinjaSlayerFinisherPrimaryDamagePatch : IPatchMethod
{
    public static string PatchId => "ninjaslayer_finisher_primary_damage";
    public static string Description => "Advance staged finisher camera zoom from primary attack hits.";
    public static bool IsCritical => true;

    public static ModPatchTarget[] GetTargets() =>
    [
        new(
            typeof(CreatureCmd),
            nameof(CreatureCmd.Damage),
            [
                typeof(PlayerChoiceContext),
#if NINJASLAYER_CHANNEL_PREVIEW
                typeof(IEnumerable<DamageTargetData>),
#else
                typeof(IEnumerable<Creature>),
#endif
                typeof(decimal),
                typeof(ValueProp),
                typeof(Creature),
                typeof(CardModel)
                , typeof(CardPlay)
#if NINJASLAYER_CHANNEL_PREVIEW
                , typeof(MegaCrit.Sts2.Core.Hooks.ModifyDamageHookType)
#endif
            ])
    ];

#pragma warning disable CA1707 // Harmony reserves double-underscore parameter names.
#if NINJASLAYER_CHANNEL_STABLE
    public static bool Prefix(PlayerChoiceContext choiceContext, ref IEnumerable<Creature>? targets,
        decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay,
        ref Task<IEnumerable<DamageResult>> __result) =>
        PrefixCore(choiceContext, ref targets, amount, props, dealer, cardSource, cardPlay, ref __result);
#else
    public static bool Prefix(
        PlayerChoiceContext choiceContext,
        ref IEnumerable<DamageTargetData>? targetData,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay,
        ModifyDamageHookType modifyDamageHookType,
        ref Task<IEnumerable<DamageResult>> __result)
    {
        DamageTargetData[]? entries = targetData?.ToArray();
        targetData = entries;
        IEnumerable<Creature>? targets = entries?.Select(entry => entry.target);
        return PrefixCore(choiceContext, ref targets, amount, props, dealer, cardSource, cardPlay,
            ref __result, () => CreatureCmd.Damage(choiceContext, entries, amount, props, dealer,
                cardSource, cardPlay, modifyDamageHookType));
    }
#endif
#pragma warning restore CA1707

    private static bool PrefixCore(
        PlayerChoiceContext choiceContext,
        ref IEnumerable<Creature>? targets,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay,
        ref Task<IEnumerable<DamageResult>> resultTask,
        Func<Task<IEnumerable<DamageResult>>>? originalDamage = null)
    {
        if (NinjaSlayerFinisherCinematic.TryInterceptRangedDamage(
                choiceContext, targets, amount, props, dealer, cardSource, cardPlay, out var rangedResult, originalDamage))
        {
            resultTask = rangedResult!;
            return false;
        }
        if (!NinjaSlayerFinisherCinematic.TryInterceptDirectDamage(
                choiceContext,
                targets,
                amount,
                props,
                dealer,
                cardSource,
                cardPlay,
                out Task<IEnumerable<DamageResult>>? result, originalDamage))
        {
            FinisherAttackVfxBaselineContext.ObserveDamage(dealer, cardSource, props);
            FinisherSessionRegistry.GetActiveSession()?.NotifyPrimaryDamage(dealer, cardSource, cardPlay);
            return true;
        }

        resultTask = result!;
        return false;
    }

    public static void Postfix(Creature? dealer, ref Task<IEnumerable<DamageResult>> __result)
    {
        if (FinisherSessionRegistry.GetActiveSession() is { } session)
            __result = session.ObserveDamageCompletion(__result, dealer);
    }

}

public sealed class NinjaSlayerIncomingDamageCapturePatch : IPatchMethod
{
    public static string PatchId => "ninjaslayer_incoming_damage_capture";
    public static string Description => "Capture incoming damage sources for NinjaSlayer death presentation.";
    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() =>
    [
        new(
            typeof(CreatureCmd),
            nameof(CreatureCmd.Damage),
            [
                typeof(PlayerChoiceContext),
#if NINJASLAYER_CHANNEL_PREVIEW
                typeof(IEnumerable<DamageTargetData>),
#else
                typeof(IEnumerable<Creature>),
#endif
                typeof(decimal),
                typeof(ValueProp),
                typeof(Creature),
                typeof(CardModel)
                , typeof(CardPlay)
#if NINJASLAYER_CHANNEL_PREVIEW
                , typeof(MegaCrit.Sts2.Core.Hooks.ModifyDamageHookType)
#endif
            ])
    ];

    public static void Prefix(
#if NINJASLAYER_CHANNEL_PREVIEW
        ref IEnumerable<DamageTargetData>? targetData,
#else
        ref IEnumerable<Creature>? targets,
#endif
        Creature? dealer,
        ValueProp props,
        out object? __state)
    {
#if NINJASLAYER_CHANNEL_PREVIEW
        DamageTargetData[]? entries = targetData?.ToArray();
        targetData = entries;
        List<Creature> targetList = entries?.Select(entry => entry.target).ToList() ?? [];
#else
        List<Creature> targetList = targets?.ToList() ?? [];
        targets = targetList;
#endif
        __state = DeathAnimation.BeginIncomingDamageCapture(targetList, dealer, props);
    }

    public static void Postfix(ref Task<IEnumerable<DamageResult>> __result, object? __state)
    {
        __result = DeathAnimation.CompleteIncomingDamageCapture(__result, __state);
    }
}

public sealed class NinjaSlayerEnemyAttackVfxBaselinePatch : IPatchMethod
{
    public static string PatchId => "ninjaslayer_enemy_attack_vfx_baseline";
    public static string Description => "Capture enemy attack VFX before attacker and hit effects are created.";
    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() =>
    [
        new(
            typeof(AttackCommand),
            nameof(AttackCommand.Execute),
            [typeof(PlayerChoiceContext)])
    ];

    public static void Prefix(AttackCommand __instance, out object? __state)
    {
        __state = FinisherAttackVfxBaselineContext.Enter(__instance);
    }

    public static void Postfix(ref Task<AttackCommand> __result, object? __state)
    {
        if (__state is not FinisherAttackVfxBaselineContext.Frame frame)
        {
            return;
        }

        FinisherAttackVfxBaselineContext.RestoreCaller(frame);
        __result = FinisherAttackVfxBaselineContext.Complete(__result, frame);
    }

    public static Exception? Finalizer(Exception? __exception, object? __state)
    {
        if (__exception != null && __state is FinisherAttackVfxBaselineContext.Frame frame)
        {
            FinisherAttackVfxBaselineContext.RestoreCaller(frame);
            frame.IsActive = false;
            frame.Approach?.ReleasePrediction();
            frame.Ranged?.Dispose();
        }

        return __exception;
    }
}

public sealed class NinjaSlayerFinisherAfterCardPlayedPatch : IPatchMethod
{
    public static string PatchId => "ninjaslayer_finisher_after_card_played";
    public static string Description => "Keep deterministic post-card damage inside an active finisher session.";
    public static bool IsCritical => true;

    public static ModPatchTarget[] GetTargets() =>
    [
        new(
            typeof(Hook),
            nameof(Hook.AfterCardPlayed),
            [typeof(ICombatState), typeof(PlayerChoiceContext), typeof(CardPlay)])
    ];

    public static void Postfix(CardPlay cardPlay, ref Task __result)
    {
        __result = FinisherCleanupService.CompleteAfterCardPlayed(__result, cardPlay);
    }
}

public sealed class NinjaSlayerFinisherCardPlayCleanupPatch : IPatchMethod
{
    public static string PatchId => "ninjaslayer_finisher_card_play_cleanup";
    public static string Description => "Clean up deferred finisher damage when card resolution exits early.";
    public static bool IsCritical => true;

    public static ModPatchTarget[] GetTargets() =>
    [
        new(
            typeof(CardModel),
            nameof(CardModel.OnPlayWrapper),
            [typeof(PlayerChoiceContext), typeof(Creature), typeof(bool), typeof(ResourceInfo), typeof(bool)])
    ];

    public static void Postfix(CardModel __instance, ref Task __result)
    {
        __result = FinisherCleanupService.CleanupAfterCardPlay(__result, __instance);
    }
}

public sealed class NinjaSlayerDeathCompletionPatch : IPatchMethod
{
    public static string PatchId => "ninjaslayer_death_completion_wait";
    public static string Description => "Wait for NinjaSlayer custom death visuals before combat loss processing.";
    public static bool IsCritical => true;

    public static ModPatchTarget[] GetTargets() =>
    [
        new(
            typeof(Hook),
            nameof(Hook.AfterDeath),
            [typeof(IRunState), typeof(ICombatState), typeof(Creature),
#if NINJASLAYER_CHANNEL_PREVIEW
                typeof(CardModel),
#endif
                typeof(bool), typeof(float)])
    ];

    public static void Postfix(Creature creature, ref Task __result)
    {
        if (creature.Player?.Character is not INinjaSlayerCharacter)
        {
            return;
        }

        NCreature? creatureNode = NCombatRoom.Instance?.GetCreatureNode(creature);
        if (creatureNode?.DeathAnimationTask is not { } deathAnimationTask)
        {
            return;
        }

        __result = AwaitDeathAnimation(__result, deathAnimationTask);
    }

    private static async Task AwaitDeathAnimation(Task original, Task deathAnimationTask)
    {
        await deathAnimationTask;
        await original;
    }
}
