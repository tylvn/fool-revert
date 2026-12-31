using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text.Json;
using MegaCrit.Sts2.Core.Logging;

namespace FoolRevert;

/// <summary>
/// Per-card revert switches persisted in
/// %AppData%/SlayTheSpire2/mod_configs/FoolRevert.cfg.
///
/// The file uses the same <c>Dictionary&lt;string, string&gt;</c> JSON layout as BaseLib's
/// ModConfig ("True" / "False"), so the settings are interchangeable:
///   - with BaseLib installed, a dynamically emitted SimpleModConfig subclass registers
///     three checkboxes in the game's Mod Settings menu (no hard assembly dependency);
///   - without BaseLib, the mod still works and the file can be edited directly.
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
    private static bool _baseLibUiRegistered;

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
        TryRegisterBaseLibUi();
        // If BaseLib loads after this mod, a later lazy call will register the UI.
    }

    internal static void ReloadIfChanged()
    {
        long now = Watch.ElapsedMilliseconds;
        if (now - _lastCheckMs < 500L)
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

    // Public static accessors used by the emitted BaseLib config properties
    // (the emitted dynamic assembly needs public entry points).
    public static bool GetWahSymphony() => _revertWahSymphony;
    public static bool GetRepeatShot() => _revertRepeatShot;
    public static bool GetMelodicShot() => _revertMelodicShot;

    public static void SetWahSymphony(bool value) => Set(WahKey, ref _revertWahSymphony, value);
    public static void SetRepeatShot(bool value) => Set(RepeatKey, ref _revertRepeatShot, value);
    public static void SetMelodicShot(bool value) => Set(MelodicKey, ref _revertMelodicShot, value);

    private static void Set(string key, ref bool field, bool value)
    {
        field = value;
        _lastWriteUtc = DateTime.MinValue; // allow the next ReloadIfChanged to see external edits
        Log.Info($"[{ModId}] Setting {key} = {value}", 2);
    }

    /// <summary>
    /// Optional integration: emit a SimpleModConfig subclass when BaseLib is loaded,
    /// so the three switches appear in the native Mod Settings UI without a hard dependency.
    /// </summary>
    internal static void TryRegisterBaseLibUi()
    {
        if (_baseLibUiRegistered)
        {
            return;
        }

        try
        {
            Assembly? baseLib = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => string.Equals(a.GetName().Name, "BaseLib", StringComparison.Ordinal));
            if (baseLib == null)
            {
                return;
            }

            Type? simpleConfigType = baseLib.GetType("BaseLib.Config.SimpleModConfig", throwOnError: false);
            Type? registryType = baseLib.GetType("BaseLib.Config.ModConfigRegistry", throwOnError: false);
            // Constructors are not inherited; SimpleModConfig has an implicit parameterless ctor
            // which passes filename=null to ModConfig -> root namespace "FoolRevert" -> FoolRevert.cfg.
            ConstructorInfo? baseCtor = simpleConfigType?.GetConstructor(Type.EmptyTypes);
            MethodInfo? register = registryType?.GetMethod("Register", BindingFlags.Public | BindingFlags.Static);
            if (simpleConfigType == null || baseCtor == null || register == null)
            {
                Log.Warn($"[{ModId}] BaseLib found but its ModConfig API changed; skipping settings UI.", 2);
                _baseLibUiRegistered = true;
                return;
            }

            var asmName = new AssemblyName("FoolRevert.BaseLibUi");
            AssemblyBuilder asm = AssemblyBuilder.DefineDynamicAssembly(asmName, AssemblyBuilderAccess.Run);
            ModuleBuilder module = asm.DefineDynamicModule("Main");
            // Namespace "FoolRevert" yields ModPrefix "FOOLREVERT-" and file "FoolRevert.cfg".
            TypeBuilder tb = module.DefineType(
                "FoolRevert.FoolRevertBaseLibConfig",
                TypeAttributes.Public | TypeAttributes.Class,
                simpleConfigType);

            ConstructorBuilder ctor = tb.DefineConstructor(
                MethodAttributes.Public, CallingConventions.Standard, Type.EmptyTypes);
            ILGenerator ctorIl = ctor.GetILGenerator();
            ctorIl.Emit(OpCodes.Ldarg_0);
            ctorIl.Emit(OpCodes.Call, baseCtor);
            ctorIl.Emit(OpCodes.Ret);

            DefineBoolProperty(tb, WahKey, nameof(GetWahSymphony), nameof(SetWahSymphony));
            DefineBoolProperty(tb, RepeatKey, nameof(GetRepeatShot), nameof(SetRepeatShot));
            DefineBoolProperty(tb, MelodicKey, nameof(GetMelodicShot), nameof(SetMelodicShot));

            Type emitted = tb.CreateType()!;
            object instance = Activator.CreateInstance(emitted)!;
            register.Invoke(null, new object[] { ModId, instance });
            _baseLibUiRegistered = true;
            Log.Info($"[{ModId}] Registered BaseLib settings UI (3 checkboxes).", 2);
        }
        catch (Exception ex)
        {
            _baseLibUiRegistered = true; // avoid retry loops; standalone .cfg still works
            Exception inner = ex;
            while (inner is TargetInvocationException tie && tie.InnerException != null)
            {
                inner = tie.InnerException;
            }
            Log.Warn($"[{ModId}] Could not register BaseLib settings UI: {inner.GetType().Name}: {inner.Message}\n{inner.StackTrace}", 2);
        }
    }

    private static void DefineBoolProperty(TypeBuilder tb, string name, string getterName, string setterName)
    {
        MethodInfo getterTarget = typeof(RevertConfig).GetMethod(
            getterName, BindingFlags.Public | BindingFlags.Static)!;
        MethodInfo setterTarget = typeof(RevertConfig).GetMethod(
            setterName, BindingFlags.Public | BindingFlags.Static)!;

        PropertyBuilder prop = tb.DefineProperty(name, PropertyAttributes.None, typeof(bool), Type.EmptyTypes);

        MethodBuilder getter = tb.DefineMethod(
            "get_" + name,
            MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.SpecialName | MethodAttributes.HideBySig,
            typeof(bool), Type.EmptyTypes);
        ILGenerator g = getter.GetILGenerator();
        g.Emit(OpCodes.Call, getterTarget);
        g.Emit(OpCodes.Ret);

        MethodBuilder setter = tb.DefineMethod(
            "set_" + name,
            MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.SpecialName | MethodAttributes.HideBySig,
            typeof(void), new[] { typeof(bool) });
        ILGenerator s = setter.GetILGenerator();
        s.Emit(OpCodes.Ldarg_0);
        s.Emit(OpCodes.Call, setterTarget);
        s.Emit(OpCodes.Ret);

        prop.SetGetMethod(getter);
        prop.SetSetMethod(setter);
    }
}
