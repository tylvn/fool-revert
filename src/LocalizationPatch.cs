using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;

namespace FoolRevert;

/// <summary>
/// Runtime localization guard for Wah Symphony's description.
///
/// The PCK merges localization/&lt;lang&gt;/cards.json into the "cards" loc table
/// (ModManager.GetModdedLocTables), which handles the default reverted text. However,
/// because players can toggle the revert in mod settings at any time, this postfix
/// re-asserts the correct text (reverted OR vanilla) after every language load/merge,
/// so another mod overriding the same key cannot silently desync text from behavior.
/// </summary>
internal static class LocalizationPatch
{
    private static readonly HashSet<string> VerifiedLanguages = new HashSet<string>(StringComparer.Ordinal);
    private static readonly HashSet<string> HealedLanguages = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>
    /// Postfix for LocManager.SetLanguageInternal(string, Dictionary&lt;string, LocTable&gt;, bool, List&lt;...&gt;).
    /// Uses __args so a parameter rename in a future game update does not break the patch.
    /// </summary>
    public static void SetLanguageInternalPostfix(object[]? __args)
    {
        if (__args == null)
        {
            return;
        }

        string? language = null;
        Dictionary<string, LocTable>? tables = null;
        foreach (object? arg in __args)
        {
            if (arg is string lang)
            {
                language = lang;
            }
            else if (arg is Dictionary<string, LocTable> dict)
            {
                tables = dict;
            }
        }

        if (language == null || tables == null)
        {
            return;
        }

        RevertConfig.ReloadIfChanged();
        RevertConfig.TryRegisterBaseLibUi();

        bool revert = RevertConfig.RevertWahSymphony;
        IReadOnlyDictionary<string, string> expectedByLanguage = revert
            ? Descriptions.RevertedByLanguage
            : Descriptions.VanillaByLanguage;

        if (EnforceDescription(tables, language, expectedByLanguage, out string? before))
        {
            if (HealedLanguages.Add(language))
            {
                Log.Warn($"[{RevertConfig.ModId}] Localization self-heal for '{language}': " +
                         $" Wah Symphony description restored to the {(revert ? "reverted" : "vanilla")} text.", 2);
            }
        }
        else if (VerifiedLanguages.Add(language) &&
                 tables.TryGetValue(Descriptions.LocTableName, out LocTable? table) &&
                 table != null && table.HasEntry(Descriptions.Key))
        {
            Log.Info($"[{RevertConfig.ModId}] Localization verified for '{language}': " +
                     $"Wah Symphony description matches {(revert ? "reverted" : "vanilla")} text.", 2);
        }
    }

    private static bool EnforceDescription(
        Dictionary<string, LocTable> tables,
        string language,
        IReadOnlyDictionary<string, string> expectedByLanguage,
        out string? before)
    {
        before = null;
        if (!tables.TryGetValue(Descriptions.LocTableName, out LocTable? cardTable) || cardTable == null)
        {
            return false;
        }

        if (!expectedByLanguage.TryGetValue(language, out string? expected))
        {
            return false; // unknown/new language: leave whatever the game provides
        }

        try
        {
            before = cardTable.HasEntry(Descriptions.Key) ? cardTable.GetRawText(Descriptions.Key) : null;
            if (before == expected)
            {
                return false;
            }
            cardTable.MergeWith(new Dictionary<string, string> { [Descriptions.Key] = expected });
            return true;
        }
        catch (Exception ex)
        {
            Log.Warn($"[{RevertConfig.ModId}] Localization check skipped for '{language}': {ex.Message}", 2);
            return false;
        }
    }
}
