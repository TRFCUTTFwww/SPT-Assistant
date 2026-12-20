using System.Text.Json;
using System.Text.Json.Nodes;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils;

namespace LocalGearMail;

public static class QuickProfileService
{
    static readonly string[] StandardLocations =
    [
        "bigmap", "factory4_day", "factory4_night", "Icebreaker", "Interchange",
        "laboratory", "laboratory_dark", "Labyrinth", "Lighthouse", "Lighthouse2",
        "RezervBase", "Sandbox", "Sandbox_high", "Sandbox_start",
        "Shoreline", "TarkovStreets", "Terminal", "Woods"
    ];

    static readonly HashSet<string> ExcludedLocations = new(StringComparer.OrdinalIgnoreCase)
    {
        "hideout", "develop", "privatearea", "Private Area", "suburbs", "town", "terminal_ui"
    };

    public static async ValueTask<string> Handle(
        CharacterDataRequest request,
        MongoId session,
        SptProfile profile,
        SaveServer saves,
        JsonUtil json,
        HttpResponseUtil http,
        CancellationToken ct)
    {
        var pmc = profile.CharacterData?.PmcData ?? throw new ArgumentException("当前角色尚未创建。");
        var snapshot = json.Deserialize<SptProfile>(json.Serialize(profile))!;

        string backupDir = System.IO.Path.Combine(AppContext.BaseDirectory, "user", "mods", "LocalGearMail", "backups", "quick-actions");
        Directory.CreateDirectory(backupDir);
        await File.WriteAllTextAsync(
            System.IO.Path.Combine(backupDir, $"{session}-{request.Action}-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}.json"),
            json.Serialize(profile, true),
            ct);

        try
        {
            switch (request.Action)
            {
                case "quickUnlockMaps":
                {
                    var current = pmc.UnlockedLocations ??= [];
                    var seen = new HashSet<string>(current, StringComparer.OrdinalIgnoreCase);
                    int added = 0;

                    void Add(string? id)
                    {
                        if (string.IsNullOrWhiteSpace(id) || ExcludedLocations.Contains(id) || !seen.Add(id)) return;
                        current.Add(id);
                        added++;
                    }

                    string locDir = System.IO.Path.Combine(AppContext.BaseDirectory, "SPT_Data", "database", "locations");
                    if (Directory.Exists(locDir))
                    {
                        foreach (string file in Directory.GetFiles(locDir, "base.json", SearchOption.AllDirectories))
                        {
                            try
                            {
                                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                                var root = doc.RootElement;
                                if (root.TryGetProperty("IsHideout", out var hideout) && hideout.ValueKind == JsonValueKind.True) continue;
                                if (root.TryGetProperty("Id", out var idProp) && idProp.ValueKind == JsonValueKind.String)
                                    Add(idProp.GetString());
                            }
                            catch { }
                        }
                    }
                    foreach (string id in StandardLocations) Add(id);

                    await saves.SaveProfileAsync(session);
                    return http.GetBody(new
                    {
                        ok = true,
                        action = request.Action,
                        unlockedCount = current.Count,
                        addedCount = added,
                        locations = current,
                        message = $"已解锁全部地图（共 {current.Count} 张，本次新增 {added} 张），并已同步到客户端。"
                    });
                }

                case "quickTraders99":
                {
                    if (pmc.TradersInfo == null || pmc.TradersInfo.Count == 0)
                        throw new ArgumentException("当前角色没有商人关系数据。");

                    var maxLevels = ReadTraderMaxLevels();
                    int updated = 0;
                    foreach (var pair in pmc.TradersInfo)
                    {
                        var info = pair.Value;
                        if (info == null) continue;
                        info.Standing = 99.0;
                        info.Unlocked = true;
                        info.Disabled = false;
                        info.SalesSum = Math.Max(info.SalesSum ?? 0, 10_000_000);
                        int maxLv = maxLevels.TryGetValue(pair.Key.ToString(), out int lv) ? lv : 4;
                        info.LoyaltyLevel = Math.Max(1, maxLv);
                        updated++;
                    }

                    await saves.SaveProfileAsync(session);
                    return http.GetBody(new
                    {
                        ok = true,
                        action = request.Action,
                        traderCount = updated,
                        message = $"已将全部 {updated} 位商人好感设为 99 并解锁满级信任度；请重新登录角色刷新原生界面。"
                    });
                }

                case "quickMaxHideout":
                {
                    var hideout = pmc.Hideout ?? throw new ArgumentException("藏身处数据尚未就绪。");
                    var areas = hideout.Areas ?? throw new ArgumentException("藏身处区域列表为空。");

                    var maxStages = ReadHideoutMaxLevels();
                    int upgraded = 0;
                    foreach (var area in areas)
                    {
                        if (area == null) continue;
                        if (!maxStages.TryGetValue((int)area.Type, out int maxLevel) || maxLevel <= 0) continue;
                        if ((area.Level ?? 0) < maxLevel || area.Constructing == true || area.Active != true)
                        {
                            area.Level = maxLevel;
                            area.Active = true;
                            area.Constructing = false;
                            area.CompleteTime = 0;
                            upgraded++;
                        }
                    }

                    await saves.SaveProfileAsync(session);
                    return http.GetBody(new
                    {
                        ok = true,
                        action = request.Action,
                        areaCount = areas.Count,
                        upgradedCount = upgraded,
                        message = $"已将藏身处全部区域升至满级（本次升级 {upgraded} 个区域）；请重新登录角色刷新原生界面。"
                    });
                }

                default:
                    throw new ArgumentException("未知快捷操作。");
            }
        }
        catch
        {
            LiveProfileState.Replace(saves.GetProfile(session), snapshot);
            throw;
        }
    }

    static Dictionary<string, int> ReadTraderMaxLevels()
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        string dir = System.IO.Path.Combine(AppContext.BaseDirectory, "SPT_Data", "database", "traders");
        if (!Directory.Exists(dir)) return result;
        foreach (string file in Directory.GetFiles(dir, "base.json", SearchOption.AllDirectories))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                var root = doc.RootElement;
                if (!root.TryGetProperty("_id", out var idProp) || idProp.ValueKind != JsonValueKind.String) continue;
                string id = idProp.GetString()!;
                if (root.TryGetProperty("loyaltyLevels", out var levels) && levels.ValueKind == JsonValueKind.Array && levels.GetArrayLength() > 0)
                    result[id] = levels.GetArrayLength();
            }
            catch { }
        }
        return result;
    }

    static Dictionary<int, int> ReadHideoutMaxLevels()
    {
        var result = new Dictionary<int, int>();
        string file = System.IO.Path.Combine(AppContext.BaseDirectory, "SPT_Data", "database", "hideout", "areas.json");
        if (!File.Exists(file)) return result;
        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return result;
        foreach (var area in doc.RootElement.EnumerateArray())
        {
            if (area.TryGetProperty("enabled", out var en) && en.ValueKind == JsonValueKind.False) continue;
            if (!area.TryGetProperty("type", out var typeProp) || !typeProp.TryGetInt32(out int type)) continue;
            if (!area.TryGetProperty("stages", out var stages) || stages.ValueKind != JsonValueKind.Object) continue;
            int max = 0;
            foreach (var stage in stages.EnumerateObject())
                if (int.TryParse(stage.Name, out int lv) && lv > max) max = lv;
            result[type] = max;
        }
        return result;
    }
}
