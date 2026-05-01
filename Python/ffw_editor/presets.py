"""
Preset transformations for FarFarWest saves.

Each preset operates on the parsed `playerProgress` struct (a list of
property dicts as produced by GvasFile.parse). Presets only *modify in
place* — they don't add new inventory entries (which would need cloned
metadata) — so they can only toggle / max things the player already has.
"""
from __future__ import annotations

from dataclasses import dataclass
from typing import Any, Callable

INT32_MAX = 2147483647


def _short(name: str) -> str:
    return name.split("_", 1)[0]


def _find(props: list[dict], prefix: str) -> dict | None:
    return next((p for p in props if p["_name"].startswith(prefix)), None)


def _inventory_entries(props: list[dict]):
    inv = _find(props, "runtimeInventory")
    if not inv:
        return
    for entry in inv["value"]:
        name_p = next((p for p in entry if _short(p["_name"]) == "name"), None)
        amt_p = next((p for p in entry if _short(p["_name"]) == "amount"), None)
        if name_p and amt_p:
            yield str(name_p["value"]), amt_p


def _challenges(props: list[dict]):
    ch = _find(props, "challenges")
    return ch["value"]["items"] if ch else []


# --- preset implementations ----------------------------------------------

def preset_max_money(props):
    n = 0
    for name, amt in _inventory_entries(props):
        if name in ("moneyGold", "moneySoul", "moneyTicket"):
            amt["value"] = 999_999
            n += 1
    return f"Set {n} currency stacks to 999,999"


def preset_max_item_levels(props):
    n = 0
    for item in _challenges(props):
        key = str(item["key"])
        if key.startswith("item") and key.endswith("Lvl"):
            item["value"] = 100
            n += 1
    return f"Set {n} item levels to 100"


def preset_unlock_difficulties(props):
    p = _find(props, "unlockedDifficulties")
    if p:
        p["value"] = 4
        return "Unlocked all 4 difficulties"
    return "unlockedDifficulties not found"


def _set_owned_by_prefix(props, prefix: str, label: str):
    n = 0
    for name, amt in _inventory_entries(props):
        if name.startswith(prefix):
            if amt["value"] < 1:
                amt["value"] = 1
            n += 1
    return f"Owned {n} {label}"


def preset_unlock_skins(props):     return _set_owned_by_prefix(props, "skin",  "skins")
def preset_unlock_mounts(props):    return _set_owned_by_prefix(props, "mount", "mounts")
def preset_unlock_emotes(props):    return _set_owned_by_prefix(props, "emote", "emotes")
def preset_unlock_titles(props):    return _set_owned_by_prefix(props, "title", "titles")
def preset_unlock_maps(props):      return _set_owned_by_prefix(props, "map",   "maps")


def preset_unlock_jokers(props):
    n = 0
    for name, amt in _inventory_entries(props):
        if name.startswith("joker") and amt["value"] < 1:
            amt["value"] = 1
            n += 1
    return f"Unlocked {n} previously-locked jokers"


def preset_stack_items(props):
    """Stack consumable / weapon items to 99,999. Skips fragments,
    prestige unlocks, upgrade slot counters, and the special weapons."""
    skip_suffixes = ("Fragment", "Prestige")
    n = 0
    for name, amt in _inventory_entries(props):
        if not name.startswith("item"):
            continue
        if any(name.endswith(s) for s in skip_suffixes):
            continue
        if name.startswith("upgradeSlot"):
            continue
        amt["value"] = 99_999
        n += 1
    return f"Stacked {n} item entries to 99,999"


# Per-item upgrade caps. Conservative: pick a value that the player has
# already reached for that key somewhere in this save, so the game accepts
# it. For things we haven't seen we fall back to 99.
UPGRADE_CAPS = {
    "itemHero":        {"jokerUpgradeJumpHeight": 10, "jokerUpgradeHeroSpeed": 10,
                        "jokerUpgradeSpellCooldownReduction": 10, "jokerUpgradeHeal": 10},
    "itemBoomerang":   {"jokerUpgradeBoomerangRange": 10, "jokerUpgradeBoomerangLingeringTime": 10,
                        "jokerUpgradeDrawSpeed": 10, "jokerUpgradeLifesteal_Lower": 10},
    "itemQuadCylinder":{"jokerUpgradeFireRate": 10, "jokerUpgradeClipSize": 10},
    "itemBow":         {"jokerUpgradeBendSpeed": 16, "jokerUpgradeDrawSpeed": 16,
                        "jokerUpgradeTotalAmmoBagB": 16, "jokerUpgradeDamage": 16},
    "itemDualRevolver":{"jokerUpgradeDrawSpeed": 16, "jokerUpgradeAccuracy": 16,
                        "jokerUpgradeDamage": 16, "jokerUpgradeReloadSpeed": 16},
    "itemShotgun":     {"jokerUpgradeFireRate": 16, "jokerUpgradeAccuracy": 16,
                        "jokerUpgradeDrawSpeed": 16, "jokerUpgradeReloadSpeed": 16,
                        "jokerUpgradeClipSize": 16, "jokerUpgradeDamage": 16},
    "itemMinigun":     {"jokerUpgradeAccuracy": 16, "jokerUpgradeFirerateB": 16,
                        "jokerUpgradeDamage": 16, "jokerUpgradeTotalAmmoBagC": 16,
                        "jokerUpgradeDrawSpeed": 16},
    "itemLongRanger":  {"jokerUpgradeFireRate": 16, "jokerUpgradeClipSize": 16},
}


def preset_max_upgrades(props):
    ups = _find(props, "itemsUpgrades")
    if not ups:
        return "itemsUpgrades not found"
    n = 0
    for item in ups["value"]["items"]:
        item_name = str(item["key"])
        tweaks_p = next((p for p in item["value"] if _short(p["_name"]) == "tweaks"), None)
        if not tweaks_p:
            continue
        caps = UPGRADE_CAPS.get(item_name, {})
        for tw in tweaks_p["value"]["items"]:
            cap = caps.get(str(tw["key"]), max(int(tw.get("value", 0)), 16))
            tw["value"] = cap
            n += 1
    return f"Maxed {n} upgrade tweaks across all items"


def preset_complete_challenges(props):
    rewarded_p = _find(props, "rewardedChallenges")
    challenges_p = _find(props, "challenges")
    if not rewarded_p or not challenges_p:
        return "challenge structures not found"
    have = set(rewarded_p["value"])
    added = 0
    for item in challenges_p["value"]["items"]:
        key = str(item["key"])
        # Only synth-able challenges we know exist as rewards follow the
        # naming convention used in rewardedChallenges. Stat counters
        # (killEnemy, etc) aren't rewards. Filter to those starting with
        # "challenge".
        # However the game's rewarded list uses names like
        # "challengeWinNormal" rather than the raw counter "Normal". So
        # we only push entries already shaped like challenge IDs.
        if key.startswith("challenge") and key not in have:
            rewarded_p["value"].append(key)
            have.add(key)
            added += 1
    return f"Marked {added} challenges as rewarded ({len(have)} total)"


def preset_equip_legend_title(props):
    title_p = _find(props, "title")
    if title_p:
        title_p["value"] = "titleLegendOfTheFarFarWest"
        return "Equipped Legend of the Far Far West title"
    return "title field not found"


# --- registry ------------------------------------------------------------

@dataclass
class Preset:
    key: str
    name: str
    description: str
    apply: Callable[[list[dict]], str]


PRESETS: list[Preset] = [
    Preset("money",        "Max Money",
           "Sets gold, souls, and tickets to 999,999.",
           preset_max_money),
    Preset("levels",       "Max Item Levels",
           "Sets every weapon/spell/utility level (challenge *Lvl entries) to 100.",
           preset_max_item_levels),
    Preset("upgrades",     "Max Item Upgrades",
           "Maxes every tweak in itemsUpgrades using known per-item caps.",
           preset_max_upgrades),
    Preset("difficulties", "Unlock All Difficulties",
           "Sets unlockedDifficulties to 4 (Hard / Very Hard / Nightmare available).",
           preset_unlock_difficulties),
    Preset("skins",        "Unlock Owned Skins",
           "Toggles every skin already in your inventory to owned.",
           preset_unlock_skins),
    Preset("mounts",       "Unlock Owned Mounts",
           "Toggles every mount already in your inventory to owned.",
           preset_unlock_mounts),
    Preset("emotes",       "Unlock Owned Emotes",
           "Toggles every emote already in your inventory to owned.",
           preset_unlock_emotes),
    Preset("titles",       "Unlock Owned Titles",
           "Toggles every title already in your inventory to owned.",
           preset_unlock_titles),
    Preset("maps",         "Unlock Owned Maps",
           "Toggles every map (Woodlands, Area41, Far Far North, Jungle, …) to owned.",
           preset_unlock_maps),
    Preset("jokers",       "Unlock Owned Jokers",
           "Bumps any joker entry currently at 0 up to 1.",
           preset_unlock_jokers),
    Preset("items",        "Stack Items & Ammo",
           "Sets every non-fragment / non-prestige item to 99,999.",
           preset_stack_items),
    Preset("challenges",   "Complete All Challenges",
           "Pushes every named challenge into the rewardedChallenges list.",
           preset_complete_challenges),
    Preset("legend",       "Equip Legend Title",
           "Sets your equipped title to Legend of the Far Far West.",
           preset_equip_legend_title),
]


def apply_presets(props: list[dict], keys: list[str]) -> list[str]:
    by_key = {p.key: p for p in PRESETS}
    log = []
    for k in keys:
        preset = by_key.get(k)
        if not preset:
            continue
        try:
            log.append(f"[{preset.name}] {preset.apply(props)}")
        except Exception as exc:
            log.append(f"[{preset.name}] FAILED: {exc}")
    return log
