using FfwEditor.App.Models;
using FfwEditor.Core;

namespace FfwEditor.App.Services;

using Dict = System.Collections.Generic.Dictionary<string, object?>;
using DictList = System.Collections.Generic.List<System.Collections.Generic.Dictionary<string, object?>>;

public static class RowBuilders
{
    public static object? ParseValue(string text, object? current)
    {
        if (current is bool)
        {
            var v = text.Trim().ToLowerInvariant();
            return v switch
            {
                "1" or "true" or "yes" or "on" => true,
                "0" or "false" or "no" or "off" => false,
                _ => throw new FormatException("Boolean values must be true/false or 1/0."),
            };
        }
        if (current is int)
        {
            return int.Parse(text.Trim());
        }
        if (current is long) return long.Parse(text.Trim());
        if (current is uint) return uint.Parse(text.Trim());
        if (current is ulong) return ulong.Parse(text.Trim());
        if (current is float) return float.Parse(text.Trim());
        if (current is double) return double.Parse(text.Trim());
        return current is null && text.Length == 0 ? null : text;
    }

    public static IReadOnlyList<EditRow> Build(string key, SaveContext context) => key switch
    {
        "overview" => OverviewRows(context),
        "inventory" => InventoryRows(context),
        "levels" => LevelRows(context),
        "upgrades" => UpgradeRows(context),
        "jokers" => JokerRows(context),
        "rewards" => RewardRows(context),
        "other" => OtherRows(context),
        _ => [],
    };

    private static string ShortName(string name) => name.Split('_', 2)[0];
    private static string ValueText(object? value) => EditRow.DisplayValue(value);
    private static bool IsScalar(object? value) => value is null or bool or int or long or uint or ulong or float or double or string;

    private static IReadOnlyList<EditRow> OverviewRows(SaveContext context)
    {
        var containerTypes = new HashSet<string> { "ArrayProperty", "MapProperty", "StructProperty", "SetProperty" };
        var rows = new List<EditRow>();
        foreach (var prop in context.PlayerProps())
        {
            var type = Convert.ToString(prop["_type"]) ?? "";
            if (containerTypes.Contains(type) || !IsScalar(prop.GetValueOrDefault("value"))) continue;
            var name = ShortName(Convert.ToString(prop["_name"]) ?? "");
            rows.Add(new EditRow(
                $"overview:{name}",
                [name, ValueText(prop["value"])],
                () => prop["value"],
                value => prop["value"] = value));
        }
        return rows;
    }

    private static IReadOnlyList<EditRow> InventoryRows(SaveContext context)
    {
        var rows = new List<EditRow>();
        var inventory = context.FindPlayerProp("runtimeInventory");
        if (inventory?["value"] is not IEnumerable<object?> entries) return rows;

        var idx = 0;
        foreach (var entry in entries)
        {
            if (entry is not DictList itemProps) continue;
            var nameProp = itemProps.FirstOrDefault(p => ShortName(Convert.ToString(p["_name"]) ?? "") == "name");
            var amountProp = itemProps.FirstOrDefault(p => ShortName(Convert.ToString(p["_name"]) ?? "") == "amount");
            if (nameProp is null || amountProp is null) continue;
            var name = Convert.ToString(nameProp["value"]) ?? "";
            var rowId = $"inventory:{idx++}";
            rows.Add(new EditRow(
                rowId,
                [name, ValueText(amountProp["value"])],
                () => amountProp["value"],
                value => SetInventoryAmount(context, name, amountProp, value)));
        }
        return rows;
    }

    private static IReadOnlyList<EditRow> LevelRows(SaveContext context)
    {
        var rows = new List<EditRow>();
        var challenges = context.FindPlayerProp("challenges");
        if (challenges?["value"] is not Dict value || value["items"] is not List<object?> items) return rows;

        foreach (var item in items.OfType<Dict>())
        {
            var key = Convert.ToString(item["key"]) ?? "";
            var linked = "";
            if (key.StartsWith("item", StringComparison.Ordinal) && key.EndsWith("Lvl", StringComparison.Ordinal))
            {
                var amountProp = FindInventoryAmountProp(context, key[..^3]);
                if (amountProp is not null) linked = ValueText(amountProp["value"]);
            }

            rows.Add(new EditRow(
                $"levels:{key}",
                [key, linked, ValueText(item["value"])],
                () => item["value"],
                value => SetChallengeValue(context, item, value)));
        }
        return rows;
    }

    private static IReadOnlyList<EditRow> UpgradeRows(SaveContext context)
    {
        var rows = new List<EditRow>();
        var upgrades = context.FindPlayerProp("itemsUpgrades");
        if (upgrades?["value"] is not Dict value || value["items"] is not List<object?> items) return rows;

        foreach (var item in items.OfType<Dict>())
        {
            var itemName = Convert.ToString(item["key"]) ?? "";
            if (item["value"] is not DictList itemProps) continue;
            var tweaks = itemProps.FirstOrDefault(p => ShortName(Convert.ToString(p["_name"]) ?? "") == "tweaks");
            if (tweaks?["value"] is not Dict tweakMap || tweakMap["items"] is not List<object?> tweakItems) continue;
            foreach (var tweak in tweakItems.OfType<Dict>())
            {
                var upgradeName = Convert.ToString(tweak["key"]) ?? "";
                rows.Add(new EditRow(
                    $"upgrades:{itemName}:{upgradeName}",
                    [itemName, upgradeName, ValueText(tweak["value"])],
                    () => tweak["value"],
                    value => tweak["value"] = value));
            }
        }
        return rows;
    }

    private static IReadOnlyList<EditRow> JokerRows(SaveContext context)
    {
        var rows = new List<EditRow>();
        var jokers = context.FindPlayerProp("itemJokers");
        if (jokers?["value"] is not Dict value || value["items"] is not List<object?> items) return rows;

        foreach (var item in items.OfType<Dict>())
        {
            var itemName = Convert.ToString(item["key"]) ?? "";
            if (item["value"] is not DictList props) continue;
            foreach (var prop in props)
            {
                var shortName = ShortName(Convert.ToString(prop["_name"]) ?? "");
                var propValue = prop.GetValueOrDefault("value");
                if (IsScalar(propValue))
                {
                    rows.Add(new EditRow(
                        $"jokers:{itemName}:{shortName}",
                        [itemName, shortName, ValueText(propValue)],
                        () => prop["value"],
                        value => prop["value"] = value));
                }
                else if (propValue is List<object?> list)
                {
                    for (var i = 0; i < list.Count; i++)
                    {
                        var idx = i;
                        rows.Add(new EditRow(
                            $"jokers:{itemName}:{shortName}:{idx}",
                            [itemName, $"{shortName}[{idx}]", ValueText(list[idx])],
                            () => list[idx],
                            value => list[idx] = value));
                    }
                }
            }
        }
        return rows;
    }

    private static IReadOnlyList<EditRow> RewardRows(SaveContext context)
    {
        var rows = new List<EditRow>();
        var rewards = context.FindPlayerProp("rewardedChallenges");
        if (rewards?["value"] is not List<object?> list) return rows;

        for (var i = 0; i < list.Count; i++)
        {
            var idx = i;
            rows.Add(new EditRow(
                $"rewards:{idx}",
                [idx.ToString(), ValueText(list[idx])],
                () => list[idx],
                value => list[idx] = value));
        }
        return rows;
    }

    private static IReadOnlyList<EditRow> OtherRows(SaveContext context)
    {
        var covered = new HashSet<string>
        {
            "versionId", "selectedPlayerSkin", "selectedMountSkin", "specialWeaponElement",
            "selectedSpellA", "selectedSpellB", "selectedSpellC", "unlockedDifficulties",
            "selectedEmoteA", "selectedEmoteB", "selectedEmoteC", "selectedEmoteD",
            "selectedItemA", "selectedItemB", "itemsUpgrades", "itemJokers",
            "runtimeInventory", "challenges", "rewardedChallenges", "title",
        };
        var rows = new List<EditRow>();
        foreach (var prop in context.PlayerProps())
        {
            var name = ShortName(Convert.ToString(prop["_name"]) ?? "");
            if (!covered.Contains(name)) CollectScalarRows(prop.GetValueOrDefault("value"), name, rows);
        }
        if (rows.Count == 0)
            rows.Add(new EditRow("other:none", ["No uncategorized editable fields", ""], () => "", _ => { }));
        return rows;
    }

    private static void CollectScalarRows(object? value, string path, List<EditRow> rows)
    {
        if (IsScalar(value))
        {
            var captured = value;
            rows.Add(new EditRow($"other:{path}", [path, ValueText(value)], () => captured, _ => { }));
            return;
        }
        if (value is List<object?> list)
        {
            for (var i = 0; i < list.Count; i++)
            {
                var idx = i;
                var itemPath = $"{path}[{idx}]";
                if (IsScalar(list[idx]))
                {
                    rows.Add(new EditRow(
                        $"other:{itemPath}",
                        [itemPath, ValueText(list[idx])],
                        () => list[idx],
                        newValue => list[idx] = newValue));
                }
                else if (list[idx] is DictList propList)
                {
                    foreach (var prop in propList)
                    {
                        var propName = ShortName(Convert.ToString(prop["_name"]) ?? "");
                        CollectScalarRows(prop.GetValueOrDefault("value"), $"{itemPath}.{propName}", rows);
                    }
                }
                else
                {
                    CollectScalarRows(list[idx], itemPath, rows);
                }
            }
        }
        else if (value is Dict dict)
        {
            foreach (var (key, item) in dict)
                CollectScalarRows(item, $"{path}.{key}", rows);
        }
    }

    private static void SetChallengeValue(SaveContext context, Dict item, object? value)
    {
        item["value"] = value;
        var key = Convert.ToString(item.GetValueOrDefault("key")) ?? "";
        if (!key.StartsWith("item", StringComparison.Ordinal) || !key.EndsWith("Lvl", StringComparison.Ordinal) || value is not int level)
            return;

        var amountProp = FindInventoryAmountProp(context, key[..^3]);
        if (amountProp is null) return;
        var oldAmount = Convert.ToInt32(amountProp.GetValueOrDefault("value") ?? 0);
        amountProp["value"] = Math.Min(AmountForLevel(level, oldAmount), Presets.Int32Max);
    }

    private static void SetInventoryAmount(SaveContext context, string itemName, Dict amountProp, object? value)
    {
        amountProp["value"] = value;
        if (value is not int amount) return;
        var levelItem = FindChallengeItem(context, $"{itemName}Lvl");
        if (levelItem is not null) levelItem["value"] = LevelFromAmount(amount);
    }

    private static int LevelFromAmount(int amount) => Math.Max(1, (Math.Max(amount, 0) + 999) / 1000);

    private static int AmountForLevel(int level, int currentAmount)
    {
        var progressIntoLevel = Math.Max(currentAmount, 0) % 1000;
        if (progressIntoLevel == 0 && currentAmount > 0) progressIntoLevel = 1000;
        return Math.Max(level - 1, 0) * 1000 + progressIntoLevel;
    }

    private static Dict? FindInventoryAmountProp(SaveContext context, string itemName)
    {
        var inventory = context.FindPlayerProp("runtimeInventory");
        if (inventory?["value"] is not IEnumerable<object?> entries) return null;

        foreach (var entry in entries)
        {
            if (entry is not DictList itemProps) continue;
            var nameProp = itemProps.FirstOrDefault(p => ShortName(Convert.ToString(p["_name"]) ?? "") == "name");
            if (Convert.ToString(nameProp?.GetValueOrDefault("value")) != itemName) continue;
            return itemProps.FirstOrDefault(p => ShortName(Convert.ToString(p["_name"]) ?? "") == "amount");
        }
        return null;
    }

    private static Dict? FindChallengeItem(SaveContext context, string key)
    {
        var challenges = context.FindPlayerProp("challenges");
        if (challenges?["value"] is not Dict value || value["items"] is not List<object?> items) return null;
        return items.OfType<Dict>().FirstOrDefault(item => Convert.ToString(item.GetValueOrDefault("key")) == key);
    }
}
