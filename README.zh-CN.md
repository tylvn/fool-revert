# 愚者稀有攻击牌回调 · Fool Revert

[简体中文](README.zh-CN.md) | [English](README.md)

适用于 **《杀戮尖塔 2》（Slay the Spire 2）** 的独立原卡回调模组，基于游戏 **v0.115.0** 制作并验证。

本模组**直接在原版卡牌上进行修改**：不生成新卡牌，也不禁用旧卡牌。原有卡组、存档、卡牌池、图鉴统计与全部语言本地化均继续使用同一个原始卡牌 ID。三张卡牌的回调可在模组设置中**各自独立开关**，无需重启游戏。

## 修改内容

| 卡牌 | v0.114.0+（原版） | 回调后（v0.113.x） |
|---|---|---|
| **哇 交响乐**（2 费，稀有攻击） | 每张含**“啾”或“叽”**的牌使伤害 +4（升级 +6） | 重新计入**“哇”、“啾”或“叽”**的牌（并恢复 `WahMelody` 悬停提示） |
| **重复射击**（X 费，稀有攻击） | 射出一支箭造成 **13（升级 16）** 点伤害，共 X 次 | 射出一支箭造成 **15（升级 20）** 点伤害，共 X 次 |
| **旋律射击**（1 费，稀有攻击） | 造成 **12（升级 14）** 点伤害；升级不再降费 | 造成 **12（升级 13）** 点伤害；**升级后费用降为 0** |

其余属性（费用、稀有度、标签、目标、箭矢/旋律机制、特效与音效）均保持原样。重复射击与旋律射击的描述通过 `{Damage:diff()}` 动态变量自动在**全部 17 种游戏语言**中同步；哇 交响乐的描述则提供全部 17 种语言的文本覆盖，并随设置开关在运行时自愈，确保文字与实际效果始终一致。

## 模组设置

三个开关相互独立，切换后立即生效：

- **安装了 BaseLib 时**（可选）：在 **设置 → 模组 → Fool Revert** 中显示三个勾选框，支持简体中文、繁体中文与英文标签。
- **未安装 BaseLib 时**：模组仍可完整运行。首次启动会自动生成 `%AppData%/SlayTheSpire2/mod_configs/FoolRevert.cfg`，可直接编辑：

```json
{
  "RevertWahSymphony": "True",
  "RevertRepeatShot": "True",
  "RevertMelodicShot": "True"
}
```

将任意项改为 `"False"` 即可让对应卡牌保持 v0.115.0 原版效果。配置文件被外部修改后会自动重新读取。

## 兼容性设计

针对本机已安装的大量模组（尤其是 **StatTheRelics** 等遗物数据统计/追踪模组，以及 **RelicTracker**、**RelicLedger**、预测类模组）做了专门设计：

- **零框架依赖**：仅引用游戏自带的 `sts2.dll`、`0Harmony.dll` 与 `GodotSharp.dll`。BaseLib 仅作为**可选**的设置界面集成，通过反射与 `Reflection.Emit` 在运行时软接入，编译期不引用，未安装/未启用时完全无影响。
- **不改卡牌注册、不动 ModelDb、不改卡牌 ID**：遗物统计、牌组统计、运行历史与联机模组校验看到的仍是原版卡牌 ID。
- **严格限定作用范围的 Harmony 补丁**：**不**修改任何遗物类、`DamageCmd`、战斗观察器、存档/历史管理器或 StatTheRelics 依赖的全局钩子；15 层补丁全部独立 `try/catch` 安装，单层失效不影响其余层。
- **已知值守卫**：数值自愈只覆盖原版/回调版已知取值集合（例如重复射击伤害 `{13, 15, 16, 20}`、旋律射击 `{12, 13, 14}`），不会覆盖其他平衡性模组的自定义数值。
- **无常驻状态**：不缓存 `CardModel` / 生物 / 战斗对象，无后台线程，无逐帧钩子。
- **极简 PCK**：仅包含 `localization/<lang>/cards.json`（单个键 `WAH_SYMPHONY.description`）与 `settings_ui.json`（每语言 3 个标签），通过 `ModManager.GetModdedLocTables` 合并，不覆盖美术、主题或共享资源表。
- manifest 声明 `affects_gameplay: true`，可正常参与联机玩法模组校验。

## 安装方法

1. 推荐在 [Steam 创意工坊](https://steamcommunity.com/sharedfiles/filedetails/?id=3867065555) 订阅；也可手动将 `FoolRevert.dll`、`FoolRevert.json` 与 `FoolRevert.pck` 放入：
   ```
   <Steam>/steamapps/common/Slay the Spire 2/mods/FoolRevert/
   ```
2. manifest 声明 `has_dll: true`、`has_pck: true`、`min_game_version: "0.115.0"`。
3. 启动游戏即可；模组存档与原版存档相互独立。

## 从源码构建

需要 .NET SDK 9.0+、Python 3 以及本地《杀戮尖塔 2》安装（从 `data_sts2_windows_x86_64` 引用 `sts2.dll`、`0Harmony.dll`、`GodotSharp.dll`，这些游戏专有 DLL **不包含**在本仓库中）。

```bash
python design/make_localization.py   # 可选：重新生成多语言 JSON
python build.py
python build.py --install            # 同时安装到 <游戏目录>/mods/FoolRevert/
python build.py --sts2-dir "D:\Games\Slay the Spire 2"
```

`build.py` 会生成 `src/Descriptions.g.cs`、编译 DLL、打包 PCK，并输出 `dist/FoolRevert/` 与发布用 zip。`dist/FoolRevert/` 也可直接作为 Mega Crit 官方 `ModUploader.exe` 的 `content/` 目录。

## 文件说明

| 路径 | 作用 |
|---|---|
| `src/ModEntry.cs` | `[ModInitializer]` 入口与 15 层独立防护补丁安装 |
| `src/CardPatches.cs` | 三张卡牌的原地补丁 |
| `src/RevertConfig.cs` | 独立 `.cfg` 持久化 + 可选 BaseLib 设置界面（运行时反射生成） |
| `src/LocalizationPatch.cs` | 随开关切换的运行时本地化自愈 |
| `src/Descriptions.g.cs` | 构建脚本生成的 17 语言回调/原版描述表 |
| `design/make_localization.py` | 17 语言描述与设置界面标签的唯一数据源 |
| `build.py` | 一键构建、PCK 打包与安装脚本 |
| `FoolRevert.json` | 游戏模组 manifest |

## 许可

源码采用 MIT 许可（见 `LICENSE`）；《杀戮尖塔 2》的游戏资源与程序集归 Mega Crit Games 所有，本模组不分发这些内容。
