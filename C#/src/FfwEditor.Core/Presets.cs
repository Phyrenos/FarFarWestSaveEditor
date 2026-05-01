namespace FfwEditor.Core;

using Dict = System.Collections.Generic.Dictionary<string, object?>;
using DictList = System.Collections.Generic.List<System.Collections.Generic.Dictionary<string, object?>>;

public sealed record Preset(string Key, string Name, string Description, Func<DictList, string> Apply);

public static class Presets
{
    public const int Int32Max = 2_147_483_647;

    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> UpgradeCaps =
        new Dictionary<string, IReadOnlyDictionary<string, int>>
        {
            ["itemHero"] = new Dictionary<string, int>
            {
                ["jokerUpgradeJumpHeight"] = 10,
                ["jokerUpgradeHeroSpeed"] = 10,
                ["jokerUpgradeSpellCooldownReduction"] = 10,
                ["jokerUpgradeHeal"] = 10,
            },
            ["itemBoomerang"] = new Dictionary<string, int>
            {
                ["jokerUpgradeBoomerangRange"] = 10,
                ["jokerUpgradeBoomerangLingeringTime"] = 10,
                ["jokerUpgradeDrawSpeed"] = 10,
                ["jokerUpgradeLifesteal_Lower"] = 10,
            },
            ["itemQuadCylinder"] = new Dictionary<string, int>
            {
                ["jokerUpgradeFireRate"] = 10,
                ["jokerUpgradeClipSize"] = 10,
            },
            ["itemBow"] = new Dictionary<string, int>
            {
                ["jokerUpgradeBendSpeed"] = 16,
                ["jokerUpgradeDrawSpeed"] = 16,
                ["jokerUpgradeTotalAmmoBagB"] = 16,
                ["jokerUpgradeDamage"] = 16,
            },
            ["itemDualRevolver"] = new Dictionary<string, int>
            {
                ["jokerUpgradeDrawSpeed"] = 16,
                ["jokerUpgradeAccuracy"] = 16,
                ["jokerUpgradeDamage"] = 16,
                ["jokerUpgradeReloadSpeed"] = 16,
            },
            ["itemShotgun"] = new Dictionary<string, int>
            {
                ["jokerUpgradeFireRate"] = 16,
                ["jokerUpgradeAccuracy"] = 16,
                ["jokerUpgradeDrawSpeed"] = 16,
                ["jokerUpgradeReloadSpeed"] = 16,
                ["jokerUpgradeClipSize"] = 16,
                ["jokerUpgradeDamage"] = 16,
            },
            ["itemMinigun"] = new Dictionary<string, int>
            {
                ["jokerUpgradeAccuracy"] = 16,
                ["jokerUpgradeFirerateB"] = 16,
                ["jokerUpgradeDamage"] = 16,
                ["jokerUpgradeTotalAmmoBagC"] = 16,
                ["jokerUpgradeDrawSpeed"] = 16,
            },
            ["itemLongRanger"] = new Dictionary<string, int>
            {
                ["jokerUpgradeFireRate"] = 16,
                ["jokerUpgradeClipSize"] = 16,
            },
        };

    public static IReadOnlyList<Preset> All { get; } =
    [
        new("money", "Max Money", "Sets gold, souls, and tickets to 999,999.", MaxMoney),
        new("levels", "Max Item Levels", "Sets every weapon/spell/utility level counter to 100.", MaxItemLevels),
        new("upgrades", "Max Item Upgrades", "Maxes every tweak in itemsUpgrades using known per-item caps.", MaxUpgrades),
        new("difficulties", "Unlock All Difficulties", "Sets unlockedDifficulties to 4.", UnlockDifficulties),
        new("skins", "Unlock Owned Skins", "Toggles every skin already in your inventory to owned.", p => SetOwnedByPrefix(p, "skin", "skins")),
        new("mounts", "Unlock Owned Mounts", "Toggles every mount already in your inventory to owned.", p => SetOwnedByPrefix(p, "mount", "mounts")),
        new("emotes", "Unlock Owned Emotes", "Toggles every emote already in your inventory to owned.", p => SetOwnedByPrefix(p, "emote", "emotes")),
        new("titles", "Unlock Owned Titles", "Toggles every title already in your inventory to owned.", p => SetOwnedByPrefix(p, "title", "titles")),
        new("maps", "Unlock Owned Maps", "Toggles every map in your inventory to owned.", p => SetOwnedByPrefix(p, "map", "maps")),
        new("jokers", "Unlock Owned Jokers", "Bumps any joker entry currently at 0 up to 1.", UnlockJokers),
        new("items", "Stack Items & Ammo", "Sets every non-fragment / non-prestige item to 99,999.", StackItems),
        new("challenges", "Complete All Challenges", "Pushes every named challenge into the rewardedChallenges list.", CompleteChallenges),
        new("legend", "Equip Legend Title", "Sets your equipped title to Legend of the Far Far West.", EquipLegendTitle),
    ];

    public static List<string> Apply(DictList props, IEnumerable<string> keys)
    {
        var byKey = All.ToDictionary(p => p.Key, StringComparer.OrdinalIgnoreCase);
        var log = new List<string>();
        foreach (var key in keys)
        {
            if (!byKey.TryGetValue(key, out var preset)) continue;
            try
            {
                log.Add($"[{preset.Name}] {preset.Apply(props)}");
            }
            catch (Exception exc)
            {
                log.Add($"[{preset.Name}] FAILED: {exc.Message}");
            }
        }
        return log;
    }

    private static string ShortName(string name) => name.Split('_', 2)[0];

    private static Dict? Find(DictList props, string prefix)
        => props.FirstOrDefault(p => p.TryGetValue("_name", out var name) &&
                                     Convert.ToString(name)?.StartsWith(prefix, StringComparison.Ordinal) == true);

    private static IEnumerable<(string Name, Dict Amount)> InventoryEntries(DictList props)
    {
        var inventory = Find(props, "runtimeInventory");
        if (inventory?["value"] is not IEnumerable<object?> entries) yield break;

        foreach (var entry in entries)
        {
            if (entry is not DictList itemProps) continue;
            var nameProp = itemProps.FirstOrDefault(p => ShortName(Convert.ToString(p["_name"]) ?? "") == "name");
            var amountProp = itemProps.FirstOrDefault(p => ShortName(Convert.ToString(p["_name"]) ?? "") == "amount");
            if (nameProp is not null && amountProp is not null)
                yield return (Convert.ToString(nameProp["value"]) ?? "", amountProp);
        }
    }

    private static List<object?> Challenges(DictList props)
    {
        var challenges = Find(props, "challenges");
        if (challenges?["value"] is Dict value && value["items"] is List<object?> items) return items;
        return [];
    }

    private static string MaxMoney(DictList props)
    {
        var n = 0;
        foreach (var (name, amount) in InventoryEntries(props))
        {
            if (name is "moneyGold" or "moneySoul" or "moneyTicket")
            {
                amount["value"] = 999_999;
                n++;
            }
        }
        return $"Set {n} currency stacks to 999,999";
    }

    private static string MaxItemLevels(DictList props)
    {
        var n = 0;
        foreach (var item in Challenges(props).OfType<Dict>())
        {
            var key = Convert.ToString(item["key"]) ?? "";
            if (key.StartsWith("item", StringComparison.Ordinal) && key.EndsWith("Lvl", StringComparison.Ordinal))
            {
                item["value"] = 100;
                n++;
            }
        }
        return $"Set {n} item levels to 100";
    }

    private static string UnlockDifficulties(DictList props)
    {
        var p = Find(props, "unlockedDifficulties");
        if (p is null) return "unlockedDifficulties not found";
        p["value"] = 4;
        return "Unlocked all 4 difficulties";
    }

    private static string SetOwnedByPrefix(DictList props, string prefix, string label)
    {
        var n = 0;
        foreach (var (name, amount) in InventoryEntries(props))
        {
            if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
            if (Convert.ToInt32(amount["value"]) < 1) amount["value"] = 1;
            n++;
        }
        return $"Owned {n} {label}";
    }

    private static string UnlockJokers(DictList props)
    {
        var n = 0;
        foreach (var (name, amount) in InventoryEntries(props))
        {
            if (name.StartsWith("joker", StringComparison.Ordinal) && Convert.ToInt32(amount["value"]) < 1)
            {
                amount["value"] = 1;
                n++;
            }
        }
        return $"Unlocked {n} previously-locked jokers";
    }

    private static string StackItems(DictList props)
    {
        var n = 0;
        foreach (var (name, amount) in InventoryEntries(props))
        {
            if (!name.StartsWith("item", StringComparison.Ordinal)) continue;
            if (name.EndsWith("Fragment", StringComparison.Ordinal) || name.EndsWith("Prestige", StringComparison.Ordinal)) continue;
            if (name.StartsWith("upgradeSlot", StringComparison.Ordinal)) continue;
            amount["value"] = 99_999;
            n++;
        }
        return $"Stacked {n} item entries to 99,999";
    }

    private static string MaxUpgrades(DictList props)
    {
        var upgrades = Find(props, "itemsUpgrades");
        if (upgrades?["value"] is not Dict value || value["items"] is not List<object?> items)
            return "itemsUpgrades not found";

        var n = 0;
        foreach (var item in items.OfType<Dict>())
        {
            var itemName = Convert.ToString(item["key"]) ?? "";
            if (item["value"] is not DictList itemProps) continue;
            var tweaks = itemProps.FirstOrDefault(p => ShortName(Convert.ToString(p["_name"]) ?? "") == "tweaks");
            if (tweaks?["value"] is not Dict tweakMap || tweakMap["items"] is not List<object?> tweakItems) continue;

            UpgradeCaps.TryGetValue(itemName, out var caps);
            foreach (var tweak in tweakItems.OfType<Dict>())
            {
                var tweakName = Convert.ToString(tweak["key"]) ?? "";
                var cap = caps is not null && caps.TryGetValue(tweakName, out var fixedCap)
                    ? fixedCap
                    : Math.Max(Convert.ToInt32(tweak["value"]), 16);
                tweak["value"] = cap;
                n++;
            }
        }
        return $"Maxed {n} upgrade tweaks across all items";
    }

    private static string CompleteChallenges(DictList props)
    {
        var rewarded = Find(props, "rewardedChallenges");
        var challenges = Find(props, "challenges");
        if (rewarded?["value"] is not List<object?> rewardedList ||
            challenges?["value"] is not Dict challengeMap ||
            challengeMap["items"] is not List<object?> challengeItems)
            return "challenge structures not found";

        var have = rewardedList.Select(Convert.ToString).Where(s => !string.IsNullOrEmpty(s)).ToHashSet();
        var added = 0;
        foreach (var item in challengeItems.OfType<Dict>())
        {
            var key = Convert.ToString(item["key"]) ?? "";
            if (key.StartsWith("challenge", StringComparison.Ordinal) && have.Add(key))
            {
                rewardedList.Add(key);
                added++;
            }
        }
        return $"Marked {added} challenges as rewarded ({have.Count} total)";
    }

    private static string EquipLegendTitle(DictList props)
    {
        var title = Find(props, "title");
        if (title is null) return "title field not found";
        title["value"] = "titleLegendOfTheFarFarWest";
        return "Equipped Legend of the Far Far West title";
    }
}
