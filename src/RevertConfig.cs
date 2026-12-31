using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using MegaCrit.Sts2.Core.Logging;

namespace FoolRevert;

/// <summary>
/// Per-card revert switches persisted in
/// %AppData%/SlayTheSpire2/mod_configs/FoolRevert.cfg.
///
/// The file uses a simple string-to-string JSON layout ("True" / "False") compatible with
/// BaseLib's ModConfig format. Settings can be changed in the vanilla Settings screen
/// (see SettingsUiPatch) or by editing the file directly. No runtime code generation
/// and no compile-time BaseLib dependency: fully compliant with Workshop rule 3.
/// </summary>
public static class RevertConfig
{
    internal const string ModId = "FoolRevert";
    internal const string FileName = "FoolRevert.cfg";

    internal const string WahKey = "RevertWahSymphony";
    internal const string RepeatKey = "RevertRepeatShot";
    internal const string MelodicKey = "RevertMelodicShot";

    private static bool _revertWahSymphony = true;
    private static bool _revertRepeatShot = true;
    private static bool _revertMelodicShot = true;

    private static readonly object FileLock = new object();
    private static readonly Stopwatch Watch = Stopwatch.StartNew();
    private static long _lastCheckMs = long.MinValue;
    private static DateTime _lastWriteUtc = DateTime.MinValue;

    internal static string ConfigPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "SlayTheSpire2",
        "mod_configs",
        FileName);

    internal static bool RevertWahSymphony => _revertWahSymphony;
    internal static bool RevertRepeatShot => _revertRepeatShot;
    internal static bool RevertMelodicShot => _revertMelodicShot;

    /// <summary>Called by the mod initializer and lazily by guard patches.</summary>
    internal static void Initialize()
    {
        Load();
    }

    internal static void ReloadIfChanged()
    {
        long now = Watch.ElapsedMilliseconds;
        // Note: now - long.MinValue overflows to a negative value in unchecked long
        // arithmetic, so the sentinel must be checked explicitly.
        if (_lastCheckMs != long.MinValue && now - _lastCheckMs < 500L)
        {
            return;
        }
        _lastCheckMs = now;
        try
        {
            DateTime write = File.GetLastWriteTimeUtc(ConfigPath);
            if (write != _lastWriteUtc)
            {
                Load();
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"[{ModId}] Config timestamp check failed: {ex.Message}", 2);
        }
    }

    internal static void Load()
    {
        try
        {
            if (!File.Exists(ConfigPath))
            {
                _revertWahSymphony = true;
                _revertRepeatShot = true;
                _revertMelodicShot = true;
                Save();
                return;
            }

            string json = File.ReadAllText(ConfigPath);
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return;
            }

            _revertWahSymphony = ReadBool(doc.RootElement, WahKey, _revertWahSymphony);
            _revertRepeatShot = ReadBool(doc.RootElement, RepeatKey, _revertRepeatShot);
            _revertMelodicShot = ReadBool(doc.RootElement, MelodicKey, _revertMelodicShot);
            _lastWriteUtc = File.GetLastWriteTimeUtc(ConfigPath);
        }
        catch (Exception ex)
        {
            Log.Error($"[{ModId}] Failed to read config '{ConfigPath}': {ex.GetType().Name}: {ex.Message}. Using defaults.", 2);
        }
    }

    private static bool ReadBool(JsonElement root, string key, bool fallback)
    {
        if (!root.TryGetProperty(key, out JsonElement value))
        {
            return fallback;
        }
        if (value.ValueKind == JsonValueKind.True || value.ValueKind == JsonValueKind.False)
        {
            return value.GetBoolean();
        }
        if (value.ValueKind == JsonValueKind.String)
        {
            string? text = value.GetString();
            if (string.Equals(text, "True", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "true", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "1", StringComparison.Ordinal))
            {
                return true;
            }
            if (string.Equals(text, "False", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "false", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "0", StringComparison.Ordinal))
            {
                return false;
            }
        }
        return fallback;
    }

    internal static void Save()
    {
        lock (FileLock)
        {
            try
            {
                string dir = Path.GetDirectoryName(ConfigPath)!;
                Directory.CreateDirectory(dir);
                string tmp = ConfigPath + ".new";
                using (var stream = File.Create(tmp))
                using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
                {
                    writer.WriteStartObject();
                    writer.WriteString(WahKey, _revertWahSymphony ? "True" : "False");
                    writer.WriteString(RepeatKey, _revertRepeatShot ? "True" : "False");
                    writer.WriteString(MelodicKey, _revertMelodicShot ? "True" : "False");
                    writer.WriteEndObject();
                }
                File.Move(tmp, ConfigPath, overwrite: true);
                _lastWriteUtc = File.GetLastWriteTimeUtc(ConfigPath);
            }
            catch (Exception ex)
            {
                Log.Error($"[{ModId}] Failed to save config '{ConfigPath}': {ex.GetType().Name}: {ex.Message}", 2);
            }
        }
    }

    public static bool GetWahSymphony() => _revertWahSymphony;
    public static bool GetRepeatShot() => _revertRepeatShot;
    public static bool GetMelodicShot() => _revertMelodicShot;

    public static void SetWahSymphony(bool value) => Set(WahKey, ref _revertWahSymphony, value);
    public static void SetRepeatShot(bool value) => Set(RepeatKey, ref _revertRepeatShot, value);
    public static void SetMelodicShot(bool value) => Set(MelodicKey, ref _revertMelodicShot, value);

    private static void Set(string key, ref bool field, bool value)
    {
        field = value;
        Save();
        Log.Info($"[{ModId}] Setting {key} = {value}", 2);
    }
}
