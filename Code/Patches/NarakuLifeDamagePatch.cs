using HarmonyLib;
using System.Reflection;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using NinjaSlayer.Powers;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Utils.HarmonyIl;

namespace NinjaSlayer.Code.Patches;

public sealed class NarakuLifeDamagePatch : IPatchMethod
{
    public static string PatchId => "ninjaslayer_naraku_life_absorption";
    public static string Description => "Absorb damage after Block and before HP-loss protections, like StSLib temporary HP.";
    public static bool IsCritical => true;

#if NINJASLAYER_CHANNEL_PREVIEW
    [ThreadStatic]
    private static int _damageCommandDepth;

    private static readonly MethodInfo GetDamageResultsMethod = AccessTools.DeclaredMethod(
        typeof(CreatureCmd),
        "GetDamageResults",
        [
            typeof(IRunState), typeof(ICombatState), typeof(Creature), typeof(decimal),
            typeof(ValueProp), typeof(Creature), typeof(CardModel), typeof(DamagePreviewTiming)
        ]) ?? throw new MissingMethodException(typeof(CreatureCmd).FullName, "GetDamageResults");

    private static readonly Func<IRunState, ICombatState?, Creature, decimal, ValueProp, Creature?, CardModel?, DamagePreviewTiming, DamageResults>
        InvokeGetDamageResults = GetDamageResultsMethod
            .CreateDelegate<Func<IRunState, ICombatState?, Creature, decimal, ValueProp, Creature?, CardModel?, DamagePreviewTiming, DamageResults>>();
#endif

    public static ModPatchTarget[] GetTargets()
    {
        MethodInfo damage = AccessTools.DeclaredMethod(typeof(CreatureCmd), nameof(CreatureCmd.Damage),
            [typeof(PlayerChoiceContext),
#if NINJASLAYER_CHANNEL_PREVIEW
                typeof(IEnumerable<DamageTargetData>),
#else
                typeof(IEnumerable<Creature>),
#endif
                typeof(decimal), typeof(ValueProp),
                typeof(Creature), typeof(CardModel), typeof(CardPlay)
#if NINJASLAYER_CHANNEL_PREVIEW
                , typeof(MegaCrit.Sts2.Core.Hooks.ModifyDamageHookType)
#endif
            ]) ?? throw new MissingMethodException(typeof(CreatureCmd).FullName, nameof(CreatureCmd.Damage));
        Type stateMachine = damage.GetCustomAttribute<AsyncStateMachineAttribute>()?.StateMachineType
            ?? throw new MissingMethodException(typeof(CreatureCmd).FullName, "Damage state machine");
#if NINJASLAYER_CHANNEL_PREVIEW
        return
        [
            new(stateMachine, nameof(IAsyncStateMachine.MoveNext), Type.EmptyTypes),
            new(typeof(CreatureCmd), "GetDamageResults",
            [
                typeof(IRunState), typeof(ICombatState), typeof(Creature), typeof(decimal),
                typeof(ValueProp), typeof(Creature), typeof(CardModel), typeof(DamagePreviewTiming)
            ])
        ];
#else
        return [new(stateMachine, nameof(IAsyncStateMachine.MoveNext), Type.EmptyTypes)];
#endif
    }

#if NINJASLAYER_CHANNEL_PREVIEW
#pragma warning disable CA1707 // Harmony reserves double-underscore parameter names.
    public static IEnumerable<CodeInstruction> Transpiler(
        IEnumerable<CodeInstruction> instructions,
        MethodBase __originalMethod)
#pragma warning restore CA1707
    {
        var rewriter = HarmonyIlRewriter.From(instructions);
        if (__originalMethod.Name == "GetDamageResults")
        {
            MethodInfo original = AccessTools.Method(typeof(Hook), nameof(Hook.ModifyHpLost));
            MethodInfo replacement = AccessTools.Method(typeof(NarakuLifeDamagePatch), nameof(AbsorbBeforeHpLoss));
            var report = rewriter.ReplaceEach("Naraku temporary HP at the damage boundary",
                (code, index) => code[index].Calls(original), (_, _) => [HarmonyIl.Call(replacement)]);
            return rewriter.InstructionsChecked(report, 4);
        }

        MethodInfo enterScope = AccessTools.Method(typeof(NarakuLifeDamagePatch), nameof(GetDamageResultsInDamageCommand));
        // The host calculates damage for hit VFX, then again after BeforeDamageReceived.
        // Only the calculation before ApplyDamageResults may spend temporary HP.
        int calculation = 0;
        var scopeReport = rewriter.ReplaceEach("Naraku committed damage calculation",
            (code, index) => code[index].Calls(GetDamageResultsMethod),
            (code, index) => ++calculation == 2 ? [HarmonyIl.Call(enterScope)] : [code[index]]);
        return rewriter.InstructionsChecked(scopeReport, 2);
    }

    private static DamageResults GetDamageResultsInDamageCommand(
        IRunState runState,
        ICombatState? combatState,
        Creature target,
        decimal damage,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        DamagePreviewTiming timing)
    {
        _damageCommandDepth++;
        try
        {
            return InvokeGetDamageResults(runState, combatState, target, damage, props, dealer, cardSource, timing);
        }
        finally
        {
            _damageCommandDepth--;
        }
    }
#else
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo original = AccessTools.Method(typeof(Hook), nameof(Hook.ModifyHpLost));
        MethodInfo replacement = AccessTools.Method(typeof(NarakuLifeDamagePatch), nameof(AbsorbBeforeHpLoss));
        var rewriter = HarmonyIlRewriter.From(instructions);
        var report = rewriter.ReplaceEach("Naraku temporary HP at the damage boundary",
            (code, index) => code[index].Calls(original), (_, _) => [HarmonyIl.Call(replacement)]);
        return rewriter.InstructionsChecked(report, 3);
    }
#endif

    private static decimal AbsorbBeforeHpLoss(IRunState runState, ICombatState? combatState, Creature target,
        decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource,
#if NINJASLAYER_CHANNEL_PREVIEW
        DamagePreviewTiming timing,
#endif
        HpLossHookPhase phases,
        out IEnumerable<AbstractModel> modifiers)
    {
        // Only real damage commands spend temporary HP. Read-only hook queries,
        // direct HP assignment and forced kills never enter this replacement.
        if (
#if NINJASLAYER_CHANNEL_PREVIEW
            _damageCommandDepth > 0 &&
#endif
            phases.HasFlag(HpLossHookPhase.BeforeOsty) && target.GetPower<NarakuLifePower>() is { } life)
            amount = life.AbsorbDamage(amount);
        return Hook.ModifyHpLost(runState, combatState, target, amount, props, dealer, cardSource,
#if NINJASLAYER_CHANNEL_PREVIEW
            timing,
#endif
            phases, out modifiers);
    }
}
