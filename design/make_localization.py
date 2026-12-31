#!/usr/bin/env python3
"""Generate localization assets for FoolRevert.

The three card descriptions for Repeat Shot and Melodic Shot use the {Damage:diff()}
dynamic variable, so they update automatically in every language. Only Wah Symphony
hard-codes the melody names ("Cho", "Ki"), so its description must be overridden.

Descriptions are shipped twice:
  * localization/<lang>/cards.json         -> reverted ("Wah", "Cho" or "Ki") text, packed into PCK
  * vanilla_localization/<lang>/cards.json -> vanilla ("Cho" or "Ki") text, embedded in the DLL
                                              for runtime self-heal when the toggle is off

The build script also generates src/Descriptions.g.cs from these two trees.
"""
from __future__ import annotations

import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
KEY = "WAH_SYMPHONY.description"

# Exact v0.115.0 strings extracted from the game's localization tables.
VANILLA: dict[str, str] = {
    "deu": "Füge ALLEN Gegnern {CalculatedDamage:diff()}\u00a0Schaden zu.\nFügt {ExtraDamage:diff()} mehr Schaden zu für ALLE deine „Cho“- oder „Ki“-Karten.",
    "eng": "Deal {CalculatedDamage:diff()} damage to ALL enemies.\nDeals {ExtraDamage:diff()} additional damage for ALL your “Cho” or “Ki” cards.",
    "fra": "Infligez {CalculatedDamage:diff()} dégâts à TOUS les ennemis.\nInflige {ExtraDamage:diff()} dégâts supplémentaires pour chacune de vos cartes «\u00a0Cho\u00a0» ou «\u00a0Ki\u00a0».",
    "ind": 'Lakukan {CalculatedDamage:diff()} kerusakan ke SEMUA musuh.\nMelakukan {ExtraDamage:diff()} kerusakan tambahan untuk SEMUA kartumu yang memiliki "Cho" atau "Ki".',
    "ita": 'Infliggi {CalculatedDamage:diff()} di danno a TUTTI i nemici.\nInfliggi {ExtraDamage:diff()} di danno extra per TUTTE le tue carte "Cho" o "Ki".',
    "jpn": "すべての敵に{CalculatedDamage:diff()}ダメージを与える。\nすべての場所にある「チョ」か「キ」のカード1枚につき、ダメージが{ExtraDamage:diff()}増加する。",
    "kor": '모든 적에게\n피해를 {CalculatedDamage:diff()} 줍니다.\n보유한 카드 중 "초"나 "키"\n카드 1장당 피해량이\n{ExtraDamage:diff()} 증가합니다.',
    "pol": "Zadaj {CalculatedDamage:diff()} pkt. obrażeń WSZYSTKIM przeciwnikom.\nZadaje dodatkowo {ExtraDamage:diff()} pkt. obrażeń za WSZYSTKIE karty zawierające „Cho” lub „Ki”.",
    "ptb": 'Cause {CalculatedDamage:diff()} de dano a TODOS os inimigos.\nCause {ExtraDamage:diff()} de dano adicional por TODAS as suas cartas contendo "Cho" ou "Ki".',
    "rus": "Наносит {CalculatedDamage:diff()} урона ВСЕМ врагам.\nНаносит на {ExtraDamage:diff()} урона больше за КАЖДУЮ вашу карту с «Чу» или «Ки».",
    "zhs": "对所有敌人造成{CalculatedDamage:diff()}点伤害。\n你的每一张有“啾”或“叽”的牌，使造成的伤害增加{ExtraDamage:diff()}点。",
    "zht": "對所有敵人造成 {CalculatedDamage:diff()} 點傷害。\n你每有一張「啾」或「嘰」牌，就額外造成 {ExtraDamage:diff()} 點傷害。",
}

# Pre-v0.114.0 wording: "Wah" cards count again.
REVERTED: dict[str, str] = {
    "deu": "Füge ALLEN Gegnern {CalculatedDamage:diff()}\u00a0Schaden zu.\nFügt {ExtraDamage:diff()} mehr Schaden zu für ALLE deine „Wa“-, „Cho“- oder „Ki“-Karten.",
    "eng": "Deal {CalculatedDamage:diff()} damage to ALL enemies.\nDeals {ExtraDamage:diff()} additional damage for ALL your “Wah”, “Cho” or “Ki” cards.",
    "fra": "Infligez {CalculatedDamage:diff()} dégâts à TOUS les ennemis.\nInflige {ExtraDamage:diff()} dégâts supplémentaires pour chacune de vos cartes «\u00a0Wah\u00a0», «\u00a0Cho\u00a0» ou «\u00a0Ki\u00a0».",
    "ind": 'Lakukan {CalculatedDamage:diff()} kerusakan ke SEMUA musuh.\nMelakukan {ExtraDamage:diff()} kerusakan tambahan untuk SEMUA kartumu yang memiliki "Wah", "Cho" atau "Ki".',
    "ita": 'Infliggi {CalculatedDamage:diff()} di danno a TUTTI i nemici.\nInfliggi {ExtraDamage:diff()} di danno extra per TUTTE le tue carte "Wah", "Cho" o "Ki".',
    "jpn": "すべての敵に{CalculatedDamage:diff()}ダメージを与える。\nすべての場所にある「ワー」か「チョ」か「キ」のカード1枚につき、ダメージが{ExtraDamage:diff()}増加する。",
    "kor": '모든 적에게\n피해를 {CalculatedDamage:diff()} 줍니다.\n보유한 카드 중 "와", "초"나 "키"\n카드 1장당 피해량이\n{ExtraDamage:diff()} 증가합니다.',
    "pol": "Zadaj {CalculatedDamage:diff()} pkt. obrażeń WSZYSTKIM przeciwnikom.\nZadaje dodatkowo {ExtraDamage:diff()} pkt. obrażeń za WSZYSTKIE karty zawierające „Wah”, „Cho” lub „Ki”.",
    "ptb": 'Cause {CalculatedDamage:diff()} de dano a TODOS os inimigos.\nCause {ExtraDamage:diff()} de dano adicional por TODAS as suas cartas contendo "Wah", "Cho" ou "Ki".',
    "rus": "Наносит {CalculatedDamage:diff()} урона ВСЕМ врагам.\nНаносит на {ExtraDamage:diff()} урона больше за КАЖДУЮ вашу карту с «Ва», «Чу» или «Ки».",
    "zhs": "对所有敌人造成{CalculatedDamage:diff()}点伤害。\n你的每一张有“哇”、“啾”或“叽”的牌，使造成的伤害增加{ExtraDamage:diff()}点。",
    "zht": "對所有敵人造成 {CalculatedDamage:diff()} 點傷害。\n你每有一張「哇」「啾」或「嘰」牌，就額外造成 {ExtraDamage:diff()} 點傷害。",
}

# Languages without a translated Wah Symphony description in base v0.115.0 fall back to English.
FALLBACK_EN = ["ara", "esp", "spa", "tha", "tur"]
ALL_LANGS = sorted(set(VANILLA) | set(FALLBACK_EN))

# BaseLib config UI labels. Keys are "<ModPrefix><SlugifiedPropertyName>.title".
SETTINGS_UI: dict[str, dict[str, str]] = {
    "eng": {
        "FOOLREVERT-REVERT_WAH_SYMPHONY.title": "Revert Wah Symphony (count Wah + Cho + Ki cards)",
        "FOOLREVERT-REVERT_REPEAT_SHOT.title": "Revert Repeat Shot (15 / 20 damage per Arrow)",
        "FOOLREVERT-REVERT_MELODIC_SHOT.title": "Revert Melodic Shot (12 / 13 damage, upgrade costs 0)",
    },
    "zhs": {
        "FOOLREVERT-REVERT_WAH_SYMPHONY.title": "回调「哇 交响乐」（计入“哇”、“啾”、“叽”牌）",
        "FOOLREVERT-REVERT_REPEAT_SHOT.title": "回调「重复射击」（每支箭 15 / 20 伤害）",
        "FOOLREVERT-REVERT_MELODIC_SHOT.title": "回调「旋律射击」（12 / 13 伤害，升级后 0 费）",
    },
    "zht": {
        "FOOLREVERT-REVERT_WAH_SYMPHONY.title": "回調「哇交響曲」（計入「哇」「啾」或「嘰」牌）",
        "FOOLREVERT-REVERT_REPEAT_SHOT.title": "回調「重複射擊」（每支箭 15 / 20 傷害）",
        "FOOLREVERT-REVERT_MELODIC_SHOT.title": "回調「旋律射擊」（12 / 13 傷害，升級後 0 費）",
    },
}


def write_json(path: Path, data: dict[str, str]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def main() -> None:
    for lang in ALL_LANGS:
        reverted = REVERTED.get(lang, REVERTED["eng"])
        vanilla = VANILLA.get(lang, VANILLA["eng"])
        write_json(ROOT / "localization" / lang / "cards.json", {KEY: reverted})
        write_json(ROOT / "vanilla_localization" / lang / "cards.json", {KEY: vanilla})
        write_json(
            ROOT / "localization" / lang / "settings_ui.json",
            SETTINGS_UI.get(lang, SETTINGS_UI["eng"]),
        )
    print(f"[localization] generated {len(ALL_LANGS)} languages")


if __name__ == "__main__":
    main()
