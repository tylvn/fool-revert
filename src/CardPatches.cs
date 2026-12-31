using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;

namespace FoolRevert;

/// <summary>
/// In-place Harmony patches for the three Fool rare attack cards.
///
/// Every patch is scoped strictly to one of the three vanilla CardModel types and never
/// patches relic classes, DamageCmd, combat observers or global hooks. Dynamic-var guards
/// only overwrite values belonging to the known vanilla/reverted value sets, so third-party
/// balance mods are not clobbered. This keeps StatTheRelics / RelicTracker / RelicLedger
/// stat tracking fully intact.
/// </summary>
internal static class CardPatches
{
    private const string ModId = RevertConfig.ModId;
    private const string CalculatedDamageKey = "CalculatedDamage";
    private const string DamageKey = "Damage";

    // v0.113.x (pre-nerf) values
    internal const decimal WahBaseDamage = 6m;
    internal const decimal WahExtraDamage = 4m;
    internal const decimal WahUpgradedExtraDamage = 6m;

    internal const decimal RepeatBaseDamage = 15m;
    internal const decimal RepeatUpgradedDamage = 20m;

    internal const decimal MelodicBaseDamage = 12m;
    internal const decimal MelodicUpgradedDamage = 13m;
    internal const int MelodicUpgradedCost = 0;

    // Known v0.114+/v0.115+ values (18/23 and 16 are double-upgrade artifacts of v1.0.0,
    // included so any already-corrupted in-memory card self-heals); guards only rewrite these.
    private static readonly decimal[] KnownRepeatDamage = { 13m, 15m, 16m, 18m, 20m, 23m };
    private static readonly decimal[] KnownMelodicDamage = { 12m, 13m, 14m, 16m };

    private static readonly FieldInfo? MultiplierField = typeof(CalculatedVar)
        .GetField("_multiplierCalc", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly Func<CardModel, Creature?, decimal> RevertedWahMultiplier = CountWahChoKiCards;
    private static Func<CardModel, Creature?, decimal>? _vanillaWahMultiplier;
    private static bool _wahMultiplierInstalledLogged;

    // -------------------------------------------------------------------------
    // Wah Symphony: count "Wah" cards again (in addition to "Cho" and "Ki")
    // -------------------------------------------------------------------------

    /// <summary>Layer 1: WahSymphony.CanonicalVars getter.</summary>
    public static void WahCanonicalVarsPostfix(IEnumerable<DynamicVar>? __result)
    {
        RevertConfig.ReloadIfChanged();
        if (__result == null)
        {
            return;
        }

        bool revert = RevertConfig.RevertWahSymphony;
        foreach (DynamicVar? var in __result)
        {
            if (var is CalculatedVar calc && var.Name == CalculatedDamageKey)
            {
                EnforceWahMultiplier(calc, revert);
            }
        }
    }

    /// <summary>Layer 2: CardModel.DynamicVars getter, strictly scoped to WahSymphony.</summary>
    public static void WahDynamicVarsPostfix(CardModel? __instance, DynamicVarSet? __result)
    {
        RevertConfig.ReloadIfChanged();
        if (__instance == null || __result == null || !ModEntry.IsWahSymphony(__instance))
        {
            return;
        }

        if (__result.TryGetValue(CalculatedDamageKey, out DynamicVar? var) && var is CalculatedVar calc)
        {
            EnforceWahMultiplier(calc, RevertConfig.RevertWahSymphony);
        }
    }

    /// <summary>Layer 3: WahSymphony.OnPlay prefix, right before CalculatedDamage is read.</summary>
    public static void WahOnPlayPrefix(CardModel? __instance)
    {
        if (__instance == null || !ModEntry.IsWahSymphony(__instance))
        {
            return;
        }

        if (__instance.DynamicVars.TryGetValue(CalculatedDamageKey, out DynamicVar? var) && var is CalculatedVar calc)
        {
            EnforceWahMultiplier(calc, RevertConfig.RevertWahSymphony);
        }
    }

    /// <summary>Layer 4: restore the WahMelody hover tip alongside ChoMelody and KiMelody.</summary>
    public static void WahExtraHoverTipsPostfix(ref IEnumerable<IHoverTip>? __result)
    {
        if (!RevertConfig.RevertWahSymphony || __result == null)
        {
            return;
        }

        try
        {
            List<IHoverTip> tips = __result.ToList();
            if (!tips.Any(t => t is HoverTip { StaticTip: StaticHoverTip.ChoMelody }))
            {
                return;
            }
            if (tips.Any(t => t is HoverTip { StaticTip: StaticHoverTip.WahMelody }))
            {
                return;
            }
            tips.Insert(0, HoverTipFactory.Static(StaticHoverTip.WahMelody));
            __result = tips;
        }
        catch (Exception ex)
        {
            Log.Warn($"[{ModId}] WahMelody hover tip skipped: {ex.GetType().Name}: {ex.Message}", 2);
        }
    }

    private static decimal CountWahChoKiCards(CardModel card, Creature? _)
    {
        IEnumerable<CardModel>? allCards = card.Owner?.PlayerCombatState?.AllCards;
        if (allCards == null)
        {
            return 0m;
        }

        int count = 0;
        foreach (CardModel c in allCards)
        {
            if (c == null)
            {
                continue;
            }
            IEnumerable<CardTag> tags = c.Tags;
            if (tags.Contains(CardTag.Wah) || tags.Contains(CardTag.Cho) || tags.Contains(CardTag.Ki))
            {
                count++;
            }
        }
        return count;
    }

    private static void EnforceWahMultiplier(CalculatedVar calc, bool revert)
    {
        FieldInfo? field = MultiplierField;
        if (field == null)
        {
            return;
        }

        Func<CardModel, Creature?, decimal>? current = field.GetValue(calc) as Func<CardModel, Creature?, decimal>;
        if (revert)
        {
            // Capture the exact vanilla delegate once so toggling the setting off is lossless.
            if (_vanillaWahMultiplier == null && current != null && !ReferenceEquals(current, RevertedWahMultiplier))
            {
                _vanillaWahMultiplier = current;
            }

            if (!ReferenceEquals(current, RevertedWahMultiplier))
            {
                field.SetValue(calc, RevertedWahMultiplier);
                if (!_wahMultiplierInstalledLogged)
                {
                    _wahMultiplierInstalledLogged = true;
                    Log.Info($"[{ModId}] Wah Symphony multiplier active: Wah + Cho + Ki.", 2);
                }
            }
        }
        else if (_vanillaWahMultiplier != null && !ReferenceEquals(current, _vanillaWahMultiplier))
        {
            field.SetValue(calc, _vanillaWahMultiplier);
            Log.Info($"[{ModId}] Wah Symphony multiplier restored to vanilla (Cho + Ki).", 2);
        }
    }

    // -------------------------------------------------------------------------
    // Repeat Shot: 15 (20 upgraded) damage instead of 13 (16 upgraded)
    // -------------------------------------------------------------------------

    /// <summary>Layer 1: RepeatShot.CanonicalVars getter.</summary>
    public static void RepeatCanonicalVarsPostfix(IEnumerable<DynamicVar>? __result)
    {
        RevertConfig.ReloadIfChanged();
        if (__result == null || !RevertConfig.RevertRepeatShot)
        {
            return;
        }

        foreach (DynamicVar? var in __result)
        {
            if (var != null && var.Name == DamageKey && KnownRepeatDamage.Contains(var.BaseValue) &&
                var.BaseValue != RepeatBaseDamage)
            {
                var.BaseValue = RepeatBaseDamage;
            }
        }
    }

    /// <summary>
    /// Layer 2: replace RepeatShot.OnUpgrade while the revert is enabled.
    /// CardModel.UpgradeInternal increments CurrentUpgradeLevel BEFORE calling OnUpgrade,
    /// so the DynamicVars getter postfix may already have set Damage to the upgraded target.
    /// Skipping vanilla's +3 prevents double-applying the upgrade (13/15 -> 20, not 23).
    /// </summary>
    public static bool RepeatOnUpgradePrefix(CardModel? __instance)
    {
        RevertConfig.ReloadIfChanged();
        if (__instance == null || !ModEntry.IsRepeatShot(__instance) || !RevertConfig.RevertRepeatShot)
        {
            return true;
        }

        if (__instance.DynamicVars.TryGetValue(DamageKey, out DynamicVar? var) && var != null &&
            KnownRepeatDamage.Contains(var.BaseValue))
        {
            var.BaseValue = RepeatUpgradedDamage;
        }
        return false; // skip vanilla +3 damage
    }

    /// <summary>Layer 3: CardModel.UpgradeInternal postfix, scoped to RepeatShot.</summary>
    public static void RepeatUpgradeInternalPostfix(CardModel? __instance)
    {
        if (__instance == null || !ModEntry.IsRepeatShot(__instance) || !RevertConfig.RevertRepeatShot)
        {
            return;
        }
        EnforceRepeatDamage(__instance, __instance.DynamicVars);
    }

    /// <summary>Layer 4: CardModel.DynamicVars getter, scoped to RepeatShot.</summary>
    public static void RepeatDynamicVarsPostfix(CardModel? __instance, DynamicVarSet? __result)
    {
        RevertConfig.ReloadIfChanged();
        if (__instance == null || __result == null || !ModEntry.IsRepeatShot(__instance) || !RevertConfig.RevertRepeatShot)
        {
            return;
        }
        EnforceRepeatDamage(__instance, __result);
    }

    /// <summary>Layer 5: RepeatShot.OnPlay prefix.</summary>
    public static void RepeatOnPlayPrefix(CardModel? __instance)
    {
        if (__instance == null || !ModEntry.IsRepeatShot(__instance) || !RevertConfig.RevertRepeatShot)
        {
            return;
        }
        EnforceRepeatDamage(__instance, __instance.DynamicVars);
    }

    private static void EnforceRepeatDamage(CardModel card, DynamicVarSet vars)
    {
        if (!vars.TryGetValue(DamageKey, out DynamicVar? var) || var == null)
        {
            return;
        }

        decimal expected = card.IsUpgraded ? RepeatUpgradedDamage : RepeatBaseDamage;
        if (KnownRepeatDamage.Contains(var.BaseValue) && var.BaseValue != expected)
        {
            var.BaseValue = expected;
        }
    }

    // -------------------------------------------------------------------------
    // Melodic Shot: upgrade adds +1 damage (12 -> 13) AND reduces cost to 0
    // -------------------------------------------------------------------------

    /// <summary>
    /// Layer 1: replace MelodicShot.OnUpgrade regardless of the toggle.
    /// CardModel.UpgradeInternal increments CurrentUpgradeLevel before OnUpgrade, so the
    /// DynamicVars getter postfix may already have set Damage to the target value. Skipping
    /// vanilla's +2 prevents double-applying the upgrade (12 -> 16 with revert off, 13 -> 15 on).
    /// </summary>
    public static bool MelodicOnUpgradePrefix(CardModel? __instance)
    {
        RevertConfig.ReloadIfChanged();
        if (__instance == null || !ModEntry.IsMelodicShot(__instance))
        {
            return true;
        }

        bool revert = RevertConfig.RevertMelodicShot;
        decimal expected = revert ? MelodicUpgradedDamage : 14m;

        if (__instance.DynamicVars.TryGetValue(DamageKey, out DynamicVar? var) && var != null &&
            KnownMelodicDamage.Contains(var.BaseValue))
        {
            var.BaseValue = expected;
        }
        if (revert && __instance.IsMutable)
        {
            __instance.EnergyCost.UpgradeBy(
                MelodicUpgradedCost - __instance.EnergyCost.GetWithModifiers(CostModifiers.None));
        }
        return false; // skip vanilla +2 damage / no cost reduction
    }

    /// <summary>Layer 2: CardModel.UpgradeInternal postfix, scoped to MelodicShot.</summary>
    public static void MelodicUpgradeInternalPostfix(CardModel? __instance)
    {
        if (__instance == null || !ModEntry.IsMelodicShot(__instance))
        {
            return;
        }
        EnforceMelodicUpgrade(__instance, __instance.DynamicVars);
    }

    /// <summary>Layer 3: CardModel.DynamicVars getter, scoped to MelodicShot.</summary>
    public static void MelodicDynamicVarsPostfix(CardModel? __instance, DynamicVarSet? __result)
    {
        RevertConfig.ReloadIfChanged();
        if (__instance == null || __result == null || !ModEntry.IsMelodicShot(__instance))
        {
            return;
        }
        EnforceMelodicUpgrade(__instance, __result);
    }

    /// <summary>Layer 4: MelodicShot.OnPlay prefix.</summary>
    public static void MelodicOnPlayPrefix(CardModel? __instance)
    {
        if (__instance == null || !ModEntry.IsMelodicShot(__instance))
        {
            return;
        }
        EnforceMelodicUpgrade(__instance, __instance.DynamicVars);
    }

    private static void EnforceMelodicUpgrade(CardModel card, DynamicVarSet vars)
    {
        bool revert = RevertConfig.RevertMelodicShot;
        if (!card.IsUpgraded)
        {
            return;
        }

        if (vars.TryGetValue(DamageKey, out DynamicVar? var) && var != null &&
            KnownMelodicDamage.Contains(var.BaseValue))
        {
            decimal expected = revert ? MelodicUpgradedDamage : 14m;
            if (var.BaseValue != expected)
            {
                var.BaseValue = expected;
            }
        }

        // Canonical (library/preview) models must not have EnergyCost mutated.
        if (card.IsMutable)
        {
            int expectedCost = revert ? MelodicUpgradedCost : 1;
            int current = card.EnergyCost.GetWithModifiers(CostModifiers.None);
            if ((current == 0 || current == 1) && current != expectedCost)
            {
                card.EnergyCost.SetCustomBaseCost(expectedCost);
            }
        }
    }
}
