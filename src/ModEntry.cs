using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;

namespace FoolRevert;

/// <summary>
/// Entry point for Fool Revert.
///
/// Directly patches the vanilla Fool rare attack cards (WahSymphony, RepeatShot,
/// MelodicShot) in place. No new card ID is registered and no card is disabled.
/// Standalone: only depends on sts2.dll + the game's bundled 0Harmony.dll;
/// BaseLib is optional and used solely for the in-game settings UI.
/// </summary>
[ModInitializer("Initialize")]
public static class ModEntry
{
    internal const string ModId = RevertConfig.ModId;

    private const string WahTypeName = "MegaCrit.Sts2.Core.Models.Cards.WahSymphony";
    private const string RepeatTypeName = "MegaCrit.Sts2.Core.Models.Cards.RepeatShot";
    private const string MelodicTypeName = "MegaCrit.Sts2.Core.Models.Cards.MelodicShot";

    public static Type? WahSymphonyType { get; private set; }
    public static Type? RepeatShotType { get; private set; }
    public static Type? MelodicShotType { get; private set; }

    public static void Initialize()
    {
        RevertConfig.Initialize();
        Harmony harmony = new Harmony(ModId);
        List<string> active = new List<string>();
        List<string> failed = new List<string>();

        Apply("ResolveCardTypes", () =>
        {
            WahSymphonyType = FindCardType(WahTypeName, "WahSymphony");
            RepeatShotType = FindCardType(RepeatTypeName, "RepeatShot");
            MelodicShotType = FindCardType(MelodicTypeName, "MelodicShot");
        }, active, failed);

        // ---- Wah Symphony: count "Wah" cards again ----
        Apply("Wah.CanonicalVars", () => Patch(harmony, RequireGetter(WahSymphonyType!, "CanonicalVars"),
            nameof(CardPatches.WahCanonicalVarsPostfix), postfix: true), active, failed);
        Apply("Wah.DynamicVars", () => Patch(harmony, RequireGetter(typeof(CardModel), "DynamicVars"),
            nameof(CardPatches.WahDynamicVarsPostfix), postfix: true), active, failed);
        Apply("Wah.OnPlay", () => Patch(harmony, RequireMethod(WahSymphonyType!, "OnPlay"),
            nameof(CardPatches.WahOnPlayPrefix), prefix: true), active, failed);
        Apply("Wah.ExtraHoverTips", () => Patch(harmony, RequireGetter(WahSymphonyType!, "ExtraHoverTips"),
            nameof(CardPatches.WahExtraHoverTipsPostfix), postfix: true), active, failed);

        // ---- Repeat Shot: 15 (20 upgraded) damage ----
        Apply("Repeat.CanonicalVars", () => Patch(harmony, RequireGetter(RepeatShotType!, "CanonicalVars"),
            nameof(CardPatches.RepeatCanonicalVarsPostfix), postfix: true), active, failed);
        Apply("Repeat.OnUpgrade", () => Patch(harmony, RequireMethod(RepeatShotType!, "OnUpgrade"),
            nameof(CardPatches.RepeatOnUpgradePrefix), prefix: true), active, failed);
        Apply("Repeat.UpgradeInternal", () => Patch(harmony, RequireMethod(typeof(CardModel), "UpgradeInternal"),
            nameof(CardPatches.RepeatUpgradeInternalPostfix), postfix: true), active, failed);
        Apply("Repeat.DynamicVars", () => Patch(harmony, RequireGetter(typeof(CardModel), "DynamicVars"),
            nameof(CardPatches.RepeatDynamicVarsPostfix), postfix: true), active, failed);
        Apply("Repeat.OnPlay", () => Patch(harmony, RequireMethod(RepeatShotType!, "OnPlay"),
            nameof(CardPatches.RepeatOnPlayPrefix), prefix: true), active, failed);

        // ---- Melodic Shot: +1 damage upgrade and 0-cost upgrade ----
        Apply("Melodic.OnUpgrade", () => Patch(harmony, RequireMethod(MelodicShotType!, "OnUpgrade"),
            nameof(CardPatches.MelodicOnUpgradePrefix), prefix: true), active, failed);
        Apply("Melodic.UpgradeInternal", () => Patch(harmony, RequireMethod(typeof(CardModel), "UpgradeInternal"),
            nameof(CardPatches.MelodicUpgradeInternalPostfix), postfix: true), active, failed);
        Apply("Melodic.DynamicVars", () => Patch(harmony, RequireGetter(typeof(CardModel), "DynamicVars"),
            nameof(CardPatches.MelodicDynamicVarsPostfix), postfix: true), active, failed);
        Apply("Melodic.OnPlay", () => Patch(harmony, RequireMethod(MelodicShotType!, "OnPlay"),
            nameof(CardPatches.MelodicOnPlayPrefix), prefix: true), active, failed);

        // ---- Standalone per-card settings UI (no BaseLib dependency, no runtime emit) ----
        Apply("SettingsUI.Rows", () => Patch(harmony,
            RequireMethod(typeof(MegaCrit.Sts2.Core.Nodes.Screens.Settings.NSettingsScreen), "_Ready"),
            nameof(SettingsUiPatch.SettingsReadyPostfix),
            typeof(SettingsUiPatch), postfix: true), active, failed);
        Apply("SettingsUI.Placeholder", () => Patch(harmony,
            RequireMethod(typeof(MegaCrit.Sts2.Core.Nodes.Screens.Settings.NCommonTooltipsTickbox), "OnUntick"),
            nameof(SettingsUiPatch.PlaceholderOnUntickPrefix),
            typeof(SettingsUiPatch), prefix: true), active, failed);

        // ---- Wah Symphony localized description guard (toggle-aware) ----
        Apply("Localization.SelfHeal", () => Patch(harmony,
            RequireMethod(typeof(LocManager), "SetLanguageInternal"),
            nameof(LocalizationPatch.SetLanguageInternalPostfix),
            typeof(LocalizationPatch), postfix: true), active, failed);

        Log.Info($"[FoolRevert] {active.Count}/{active.Count + failed.Count} guard layers active: " +
                 $"{string.Join(", ", active)}. Settings: Wah={RevertConfig.RevertWahSymphony}, " +
                 $"Repeat={RevertConfig.RevertRepeatShot}, Melodic={RevertConfig.RevertMelodicShot}.", 2);
        if (failed.Count > 0)
        {
            Log.Error($"[FoolRevert] Failed guard layers: {string.Join(", ", failed)}", 2);
        }
    }

    internal static bool IsWahSymphony(CardModel card) => Matches(card, WahSymphonyType, "WahSymphony");
    internal static bool IsRepeatShot(CardModel card) => Matches(card, RepeatShotType, "RepeatShot");
    internal static bool IsMelodicShot(CardModel card) => Matches(card, MelodicShotType, "MelodicShot");

    private static bool Matches(CardModel card, Type? type, string simpleName)
    {
        return type != null ? card.GetType() == type : card.GetType().Name == simpleName;
    }

    private static void Apply(string name, Action install, List<string> active, List<string> failed)
    {
        try
        {
            install();
            active.Add(name);
        }
        catch (Exception ex)
        {
            failed.Add(name);
            Log.Error($"[FoolRevert] Could not install '{name}': {ex.GetType().Name}: {ex.Message}", 2);
        }
    }

    private static void Patch(
        Harmony harmony,
        MethodInfo target,
        string patchMethodName,
        Type? patchHolder = null,
        bool prefix = false,
        bool postfix = false)
    {
        Type holder = patchHolder ?? typeof(CardPatches);
        MethodInfo patch = holder.GetMethod(
            patchMethodName, BindingFlags.Public | BindingFlags.Static)
            ?? throw new MissingMethodException($"{holder.Name}.{patchMethodName} was not found");

        harmony.Patch(
            target,
            prefix ? new HarmonyMethod(patch) : null,
            postfix ? new HarmonyMethod(patch) : null);
    }

    private static MethodInfo RequireGetter(Type type, string propertyName)
    {
        return type.GetProperty(
            propertyName,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetGetMethod(true)
            ?? throw new MissingMethodException($"{type.Name}.{propertyName} getter was not found");
    }

    private static MethodInfo RequireMethod(Type type, string methodName)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        return type.GetMethod(methodName, flags, binder: null, types: Type.EmptyTypes, modifiers: null)
               ?? type.GetMethod(methodName, flags)
            ?? throw new MissingMethodException($"{type.Name}.{methodName} was not found");
    }

    private static Type? FindCardType(string fullName, string simpleName)
    {
        Assembly assembly = typeof(CardModel).Assembly;
        Type? direct = assembly.GetType(fullName, throwOnError: false);
        if (direct != null && typeof(CardModel).IsAssignableFrom(direct))
        {
            return direct;
        }

        try
        {
            foreach (Type candidate in assembly.GetTypes())
            {
                if (candidate.Name == simpleName && typeof(CardModel).IsAssignableFrom(candidate))
                {
                    return candidate;
                }
            }
        }
        catch (ReflectionTypeLoadException ex)
        {
            foreach (Type? candidate in ex.Types)
            {
                if (candidate != null && candidate.Name == simpleName && typeof(CardModel).IsAssignableFrom(candidate))
                {
                    return candidate;
                }
            }
        }
        return null;
    }
}
