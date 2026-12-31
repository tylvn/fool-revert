using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;
using MegaCrit.Sts2.addons.mega_text;

namespace FoolRevert;

/// <summary>
/// Adds three per-card checkboxes directly to the vanilla Settings screen by duplicating
/// an existing settings tickbox row. Only uses game/Godot APIs compiled into main DLLs:
/// no runtime code generation, no extra DLL loading, no BaseLib dependency.
/// Fully compliant with Mega Crit's Steam Workshop rules (especially rule 3).
/// </summary>
internal static class SettingsUiPatch
{
    private const string RowPrefix = "FoolRevertRow_";
    private const string TickboxPrefix = "FoolRevertTickbox_";
    private const int DuplicateFlags = 15;

    private static bool _injected;

    public static void SettingsReadyPostfix(NSettingsScreen __instance)
    {
        if (_injected)
        {
            return;
        }
        try
        {
            Inject(__instance);
            _injected = true;
        }
        catch (Exception ex)
        {
            Log.Warn($"[{RevertConfig.ModId}] Settings UI injection skipped: {ex.GetType().Name}: {ex.Message}", 2);
        }
    }

    /// <summary>
    /// The cloned placeholder tickbox would otherwise show a "not implemented" toast on untick.
    /// </summary>
    public static bool PlaceholderOnUntickPrefix(NCommonTooltipsTickbox __instance)
    {
        return !__instance.Name.ToString().StartsWith(TickboxPrefix, StringComparison.Ordinal);
    }

    private static void Inject(NSettingsScreen screen)
    {
        NSettingsPanel? panel = screen.GetNodeOrNull<NSettingsPanel>("%GeneralSettings");
        Node? content = panel?.Content;
        if (content == null)
        {
            return;
        }

        Node? template = content.GetNodeOrNull<Node>("CommonTooltips");
        if (template == null || template.GetNodeOrNull<NTickbox>("Tickbox") == null)
        {
            // Fall back to any descendant tickbox row whose parent has a Label.
            foreach (Node child in content.GetChildren())
            {
                if (child.GetNodeOrNull<NTickbox>("Tickbox") != null &&
                    child.GetNodeOrNull<MegaRichTextLabel>("Label") != null)
                {
                    template = child;
                    break;
                }
            }
        }
        if (template == null)
        {
            return;
        }

        AddRow(screen, template, "WahSymphony", "FOOLREVERT-REVERT_WAH_SYMPHONY.title",
            RevertConfig.GetWahSymphony, RevertConfig.SetWahSymphony);
        AddRow(screen, template, "RepeatShot", "FOOLREVERT-REVERT_REPEAT_SHOT.title",
            RevertConfig.GetRepeatShot, RevertConfig.SetRepeatShot);
        AddRow(screen, template, "MelodicShot", "FOOLREVERT-REVERT_MELODIC_SHOT.title",
            RevertConfig.GetMelodicShot, RevertConfig.SetMelodicShot);

        Log.Info($"[{RevertConfig.ModId}] Registered 3 checkboxes in vanilla Settings UI.", 2);
    }

    private static void AddRow(
        NSettingsScreen screen,
        Node template,
        string key,
        string locKey,
        Func<bool> getter,
        Action<bool> setter)
    {
        Node clone = template.Duplicate(DuplicateFlags);
        clone.Name = RowPrefix + key;
        clone.UniqueNameInOwner = false;
        clone.Owner = screen;

        MegaRichTextLabel? label = clone.GetNodeOrNull<MegaRichTextLabel>("Label");
        LocString? loc = LocString.GetIfExists("settings_ui", locKey);
        if (label != null && loc != null)
        {
            label.Text = loc.GetFormattedText();
        }

        NTickbox? tickbox = FindTickbox(clone);
        if (tickbox != null)
        {
            tickbox.Name = TickboxPrefix + key;
            tickbox.UniqueNameInOwner = false;
            tickbox.IsTicked = getter();
            tickbox.Connect(NTickbox.SignalName.Toggled, Callable.From<NTickbox>(_ => setter(tickbox.IsTicked)));
        }

        template.AddSibling(clone, forceReadableName: true);
    }

    private static NTickbox? FindTickbox(Node root)
    {
        if (root is NTickbox self)
        {
            return self;
        }
        foreach (Node child in root.GetChildren())
        {
            NTickbox? found = FindTickbox(child);
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }
}
