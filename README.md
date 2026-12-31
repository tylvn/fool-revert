# Fool Revert (愚者稀有攻击牌回调)

[简体中文](README.zh-CN.md) | English

A standalone, in-place balance revert mod for **Slay the Spire 2** (built and verified against **v0.115.0**).

It reverts the v0.114.0 Fool rare attack card nerfs **directly on the vanilla cards** — no new card IDs are registered and no original cards are disabled. Existing decks, saves, card pools, card statistics and localization all keep using the same canonical card IDs. Each of the three reverts can be enabled or disabled independently in mod settings.

## What changes

| Card | v0.114.0+ (vanilla) | Reverted (pre-v0.114.0) |
|---|---|---|
| **Wah Symphony** (2 cost, Rare Attack) | Deals 4(6) additional damage for ALL your cards containing **“Cho” or “Ki”** | Counts **“Wah”, “Cho” or “Ki”** cards again (+ `WahMelody` hover tip) |
| **Repeat Shot** (X cost, Rare Attack) | Shoot an Arrow to deal **13(16)** damage X times | Shoot an Arrow to deal **15(20)** damage X times |
| **Melodic Shot** (1 cost, Rare Attack) | Deal **12(14)** damage; upgrading no longer reduces cost | Deal **12(13)** damage; **upgrading reduces cost to 0** |

All other properties (cost, rarity, tags, targeting, arrow/melody mechanics, VFX/SFX) are untouched. Repeat Shot and Melodic Shot descriptions use the `{Damage:diff()}` dynamic variable and update automatically in all 17 game languages; Wah Symphony's description is text-overridden for all 17 languages and self-healed at runtime to match the current toggle.

## Settings

The three switches are independent and take effect without restarting the game:

- **In-game**: three checkboxes appear directly in the vanilla **Settings → General** panel (no BaseLib or other framework required), with localized labels in all 17 game languages.
- **Config file**: you can also edit `%AppData%/SlayTheSpire2/mod_configs/FoolRevert.cfg` (created on first launch):

```json
{
  "RevertWahSymphony": "True",
  "RevertRepeatShot": "True",
  "RevertMelodicShot": "True"
}
```

Set any value to `"False"` to keep that card at its vanilla v0.115.0 behavior. The file is re-read automatically when changed.

## Compatibility

Designed to coexist with the rest of a heavily modded install, especially **StatTheRelics**, **RelicTracker**, **RelicLedger** and other relic-stat / prediction mods:

- **No framework dependency, Workshop rule 3 compliant** — only the game's own `sts2.dll`, `0Harmony.dll` and `GodotSharp.dll`; no runtime code generation (`Reflection.Emit`/`DynamicMethod`), no runtime DLL loading, no native code.
- **No new card registration, no ModelDb mutation, no card ID changes** — relic stats, deck stats, run history and multiplayer mod checks see the exact vanilla model IDs.
- **Strictly card-scoped Harmony patches** — no patches on relic classes, `DamageCmd`, combat observers, save/history managers or any global hook used by StatTheRelics. All 17 guarded layers install independently in `try/catch`.
- **Known-value guards** — dynamic-variable self-healing only rewrites values in the known vanilla/reverted value sets (e.g. Repeat Shot damage in `{13, 15, 16, 18, 20, 23}`, Melodic Shot in `{12, 13, 14, 16}`), so third-party balance mods are not clobbered.
- **No retained state** — no cached `CardModel` / creature / combat references, no threads, no per-frame hooks.
- **Minimal PCK footprint** — only `localization/<lang>/cards.json` (one key: `WAH_SYMPHONY.description`) and `settings_ui.json` (three labels per language). PCK v2 files are merged by `ModManager.GetModdedLocTables` and do not overwrite art, themes or shared asset tables.
- `affects_gameplay: true` for multiplayer compatibility checks.

## Installation

1. Subscribe on the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3867065555) (recommended), **or** copy `FoolRevert.dll`, `FoolRevert.json` and `FoolRevert.pck` into:
   ```
   <Steam>/steamapps/common/Slay the Spire 2/mods/FoolRevert/
   ```
2. Manifest declares `has_dll: true`, `has_pck: true`, `min_game_version: "0.115.0"`.
3. Launch the game. Modded saves are stored separately from vanilla saves.

## Building from source

Requirements: .NET SDK 9.0+, Python 3, and a local copy of Slay the Spire 2 (references `sts2.dll`, `0Harmony.dll`, `GodotSharp.dll` from `data_sts2_windows_x86_64` — these proprietary DLLs are **not** included in this repository).

```bash
python design/make_localization.py   # optional: regenerate localization JSON
python build.py
python build.py --install            # also copy into <game>/mods/FoolRevert/
python build.py --sts2-dir "D:\Games\Slay the Spire 2"
```

`build.py` generates `src/Descriptions.g.cs`, compiles the DLL, packs the PCK, and assembles `dist/FoolRevert/` plus a release zip. `dist/FoolRevert/` is also the exact `content/` payload for Mega Crit's `ModUploader.exe`.

## Files

| Path | Purpose |
|---|---|
| `src/ModEntry.cs` | `[ModInitializer]` entry point; 17 independently guarded Harmony layers |
| `src/CardPatches.cs` | In-place patches for Wah Symphony, Repeat Shot and Melodic Shot |
| `src/RevertConfig.cs` | Standalone `.cfg` persistence |
| `src/SettingsUiPatch.cs` | Standalone in-game settings checkboxes (vanilla Settings → General) |
| `src/LocalizationPatch.cs` | Toggle-aware runtime localization self-heal |
| `src/Descriptions.g.cs` | Generated 17-language reverted/vanilla description tables |
| `design/make_localization.py` | Source of truth for the 17-language descriptions and settings labels |
| `build.py` | One-command build, PCK packer and installer |
| `FoolRevert.json` | Game mod manifest |

## License

Source code is released under MIT (see `LICENSE`). Slay the Spire 2 assets and game assemblies belong to Mega Crit Games; this mod does not redistribute them.
