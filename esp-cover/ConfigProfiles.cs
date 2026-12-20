using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;

namespace LocalSpt5Esp;

internal static class ConfigProfiles
{
    internal sealed record Plan(string Name, Dictionary<string, string> Settings, string Description = "");
    internal sealed record BuiltinPreset(string Level, string Name, string Summary, string Details, Dictionary<string, string> Settings);

    static List<Plan> plans = new();
    static List<BuiltinPreset> builtins = new();
    static bool corrupt;
    static string name = "", status = "", activeTab = "builtin", activePreset = "";
    static Vector2 scroll;
    static int current = -1;
    static ConfigEntry<BepInEx.Unity.IL2CPP.Configuration.KeyboardShortcut> cycleKey = null!;

    static string FilePath => Path.Combine(BepInEx.Paths.PluginPath, "LocalSpt5ESP", "config-profiles.json");

    internal static void Initialize()
    {
        cycleKey = FeatureConfig.Bind(
            "24. Interface",
            "Cycle profile shortcut",
            "循环切换配置方案热键",
            new BepInEx.Unity.IL2CPP.Configuration.KeyboardShortcut(KeyCode.F2, KeyCode.LeftControl),
            "支持组合键；在热键页修改或清除。");
        builtins = BuildBuiltinPresets();
        try
        {
            plans = PresetStorage.Load<Plan>(FilePath);
        }
        catch (Exception e)
        {
            corrupt = true;
            status = "玩家方案文件读取失败：" + e.Message;
        }
    }

    static List<BuiltinPreset> BuildBuiltinPresets()
    {
        static Dictionary<string, string> BaseOff()
        {
            var s = new Dictionary<string, string>(StringComparer.Ordinal);
            Set(s, "1. ESP", "People", "false");
            Set(s, "1. ESP", "Show health", "false");
            Set(s, "1. ESP", "Items", "false");
            Set(s, "1. ESP", "Containers", "false");
            Set(s, "2. God mode", "Enabled", "false");
            Set(s, "4. AI ignore", "Enabled", "false");
            Set(s, "8. Aim assist", "Mode", "Off");
            Set(s, "8. Aim assist", "Always active", "false");
            Set(s, "8. Aim assist", "Visible targets only", "true");
            Set(s, "8. Aim assist", "Silent through cover", "false");
            Set(s, "8. Aim assist", "Acquisition angle", "20");
            Set(s, "8. Aim assist", "Maximum distance", "200");
            Set(s, "8. Aim assist", "Bullet wall penetration", "false");
            Set(s, "9. Infinite launcher", "Enabled", "false");
            Set(s, "10. Recoil assist", "No recoil", "false");
            Set(s, "10. Recoil assist", "Steady aim", "false");
            Set(s, "17. Force doors", "Enabled", "false");
            Set(s, "20. Movement", "Unlimited leg stamina", "false");
            Set(s, "20. Movement", "Unlimited arm stamina", "false");
            Set(s, "20. Movement", "Speed enabled", "false");
            Set(s, "20. Movement", "Speed multiplier", "1");
            Set(s, "20. 体力与移动", "Crouch speed enabled", "false");
            Set(s, "20. 体力与移动", "Crouch speed multiplier", "1");
            Set(s, "20. 体力与移动", "No bush slowdown", "false");
            Set(s, "20. 体力与移动", "No swamp slowdown", "false");
            Set(s, "27. 搜刮筛选", "Scan raid loot", "false");
            Set(s, "28. 武器便利", "Infinite ammunition", "false");
            Set(s, "28. 武器便利", "No malfunction", "false");
            Set(s, "29. 生存便利", "Lock hydration", "false");
            Set(s, "29. 生存便利", "Lock energy", "false");
            Set(s, "29. 生存便利", "Full body ricochet", "false");
            Set(s, "55. 范围拾取", "Enable range pickup", "false");
            Set(s, "55. 范围拾取", "Pickup radius", "10");
            return s;
        }

        // Lv.0 正常原版
        var lv0 = BaseOff();

        // Lv.1 轻度便利
        var lv1 = new Dictionary<string, string>(lv0);
        Set(lv1, "1. ESP", "Items", "true");
        Set(lv1, "1. ESP", "Containers", "true");
        Set(lv1, "20. Movement", "Unlimited leg stamina", "true");
        Set(lv1, "20. Movement", "Unlimited arm stamina", "true");
        Set(lv1, "20. 体力与移动", "No bush slowdown", "true");
        Set(lv1, "20. 体力与移动", "No swamp slowdown", "true");
        Set(lv1, "27. 搜刮筛选", "Scan raid loot", "true");
        Set(lv1, "29. 生存便利", "Lock hydration", "true");
        Set(lv1, "29. 生存便利", "Lock energy", "true");

        // Lv.2 信息增强
        var lv2 = new Dictionary<string, string>(lv1);
        Set(lv2, "1. ESP", "People", "true");
        Set(lv2, "1. ESP", "Show health", "true");
        Set(lv2, "10. Recoil assist", "Steady aim", "true");
        Set(lv2, "17. Force doors", "Enabled", "true");
        Set(lv2, "28. 武器便利", "No malfunction", "true");

        // Lv.3 战术强化
        var lv3 = new Dictionary<string, string>(lv2);
        Set(lv3, "8. Aim assist", "Mode", "Snap");
        Set(lv3, "8. Aim assist", "Always active", "false");
        Set(lv3, "8. Aim assist", "Visible targets only", "true");
        Set(lv3, "8. Aim assist", "Acquisition angle", "20");
        Set(lv3, "8. Aim assist", "Maximum distance", "250");
        Set(lv3, "10. Recoil assist", "No recoil", "true");
        Set(lv3, "20. Movement", "Speed enabled", "true");
        Set(lv3, "20. Movement", "Speed multiplier", "1.5");
        Set(lv3, "20. 体力与移动", "Crouch speed enabled", "true");
        Set(lv3, "20. 体力与移动", "Crouch speed multiplier", "2");
        Set(lv3, "28. 武器便利", "Infinite ammunition", "true");

        // Lv.4 爽游无双
        var lv4 = new Dictionary<string, string>(lv3);
        Set(lv4, "2. God mode", "Enabled", "true");
        Set(lv4, "8. Aim assist", "Mode", "Silent");
        Set(lv4, "8. Aim assist", "Always active", "true");
        Set(lv4, "8. Aim assist", "Visible targets only", "true");
        Set(lv4, "8. Aim assist", "Acquisition angle", "35");
        Set(lv4, "8. Aim assist", "Maximum distance", "350");
        Set(lv4, "9. Infinite launcher", "Enabled", "true");
        Set(lv4, "20. Movement", "Speed multiplier", "2");
        Set(lv4, "29. 生存便利", "Full body ricochet", "true");
        Set(lv4, "55. 范围拾取", "Enable range pickup", "true");
        Set(lv4, "55. 范围拾取", "Pickup radius", "15");

        // Lv.5 极致激进
        var lv5 = new Dictionary<string, string>(lv4);
        Set(lv5, "4. AI ignore", "Enabled", "true");
        Set(lv5, "8. Aim assist", "Visible targets only", "false");
        Set(lv5, "8. Aim assist", "Silent through cover", "true");
        Set(lv5, "8. Aim assist", "Acquisition angle", "120");
        Set(lv5, "8. Aim assist", "Maximum distance", "500");
        Set(lv5, "8. Aim assist", "Bullet wall penetration", "true");
        Set(lv5, "20. Movement", "Speed multiplier", "3");
        Set(lv5, "55. 范围拾取", "Pickup radius", "50");

        return
        [
            new("1", "正常游玩", "原版体验",
                "关闭所有透视、无敌、AI 忽略、自瞄、无后坐、子弹穿墙及移动/体力强化，保持原版游玩。", lv0),
            new("2", "轻度辅助", "基础便利，不改战斗",
                "启用：物品与容器透视、本局物资扫描、无限腿部/手臂体力、草丛与沼泽不减速、锁定水分与能量。", lv1),
            new("3", "信息透视", "完整视野，手动瞄准",
                "启用：人物透视与血条、物品与容器透视、本局物资扫描、无限体力、草丛/沼泽不减速、锁定水分能量、开镜不抖动、不卡壳、强制开门。", lv2),
            new("4", "枪械增强", "射击强化与高机动",
                "启用：全人物/物品透视、无限体力与水分能量、移动加速 1.5x、蹲下加速 2.0x、强制开门、不卡壳、开镜不抖动、无后坐力、无限普通弹药、按键吸附自瞄（20°/250m，仅可见目标）。", lv3),
            new("5", "高强度辅助", "无敌与自动静默自瞄",
                "启用：玩家无敌、全身百分百跳弹、全人物/物品透视、无限体力与水分能量、移动加速 2.0x、强制开门、无后坐力、无限弹药与火箭筒、15 米范围拾取、全时静默自瞄（35°/350m，仅可见目标）。", lv4),
            new("6", "全开模式", "最激进配置",
                "启用：玩家无敌、AI 忽略玩家、全身百分百跳弹、全人物/物品透视、无限体力与水分能量、移动加速 3.0x、强制开门、无后坐力、无限弹药与火箭筒、子弹穿墙、全时静默自瞄（无视掩体 120°/500m）、50 米范围拾取。", lv5),
        ];
    }

    static string Key(ConfigEntryBase entry) => entry.Definition.Section + "\n" + entry.Definition.Key;
    static Dictionary<string, string> Snapshot() => Plugin.Self.Config.Where(pair => !Excluded(pair.Key.Key)).ToDictionary(pair => Key(pair.Value), pair => pair.Value.GetSerializedValue());
    static bool Excluded(string key) => key is "Update proxy password" or "Update proxy username" or "Corner version script" or "Corner display expression";
    static void Set(Dictionary<string, string> settings, string section, string key, string value) => settings[section + "\n" + key] = value;

    static void ApplySettings(string label, Dictionary<string, string> settings)
    {
        var entries = Plugin.Self.Config.ToDictionary(pair => Key(pair.Value), pair => pair.Value);
        var changes = new List<(ConfigEntryBase Entry, object Value, object Old)>();
        foreach (var pair in settings)
        {
            if (!entries.TryGetValue(pair.Key, out var entry) || Excluded(entry.Definition.Key)) continue;
            var value = TomlTypeConverter.ConvertToValue(pair.Value, entry.SettingType);
            if (value == null) throw new ArgumentException("方案含无效值。");
            var bounds = entry.Description.AcceptableValues;
            if (bounds != null && !bounds.IsValid(value)) throw new ArgumentException("方案参数超出范围：" + entry.Definition.Key);
            changes.Add((entry, value, entry.BoxedValue));
        }
        bool save = Plugin.Self.Config.SaveOnConfigSet;
        Plugin.Self.Config.SaveOnConfigSet = false;
        try
        {
            foreach (var change in changes) change.Entry.BoxedValue = change.Value;
            Plugin.Self.Config.Save();
            InterfaceMenu.ClearDrafts();
            activePreset = label;
            status = $"已套用：{label}（更新 {changes.Count} 项配置）";
            FeatureToasts.Show("已套用方案：" + label);
        }
        catch
        {
            foreach (var change in changes) change.Entry.BoxedValue = change.Old;
            throw;
        }
        finally
        {
            Plugin.Self.Config.SaveOnConfigSet = save;
        }
    }

    static string DescribeCustomPlan(Plan plan)
    {
        if (!string.IsNullOrWhiteSpace(plan.Description)) return plan.Description;
        var tags = new List<string>();
        bool On(string sec, string k) => plan.Settings.TryGetValue(sec + "\n" + k, out var v) && string.Equals(v, "true", StringComparison.OrdinalIgnoreCase);
        if (On("1. ESP", "People")) tags.Add("人物透视");
        if (On("1. ESP", "Items")) tags.Add("物品透视");
        if (On("2. God mode", "Enabled")) tags.Add("无敌");
        if (On("4. AI ignore", "Enabled")) tags.Add("AI 忽略");
        if (plan.Settings.TryGetValue("8. Aim assist\nMode", out var aim) && !string.Equals(aim, "Off", StringComparison.OrdinalIgnoreCase)) tags.Add("自瞄(" + aim + ")");
        if (On("8. Aim assist", "Bullet wall penetration")) tags.Add("子弹穿墙");
        if (On("10. Recoil assist", "No recoil")) tags.Add("无后坐");
        if (On("28. 武器便利", "Infinite ammunition")) tags.Add("无限弹药");
        if (On("20. Movement", "Speed enabled")) tags.Add("移动加速");
        if (On("55. 范围拾取", "Enable range pickup")) tags.Add("范围拾取");
        return tags.Count == 0 ? $"已保存 {plan.Settings.Count} 项配置（未开启主要战斗/透视辅助）" : "已启用：" + string.Join(" · ", tags);
    }

    internal static void Keys()
    {
        if (!Hotkeys.Pressed(cycleKey)) return;
        try
        {
            if (activeTab == "custom" && plans.Count > 0 && !corrupt)
            {
                current = (current + 1) % plans.Count;
                ApplySettings(plans[current].Name, plans[current].Settings);
            }
            else if (builtins.Count > 0)
            {
                current = (current + 1) % builtins.Count;
                var preset = builtins[current];
                ApplySettings(preset.Name, preset.Settings);
            }
        }
        catch (Exception e)
        {
            status = e.Message;
            Plugin.Self.Error(e);
        }
    }

    internal static void Draw(Rect rect)
    {
        InterfaceMenu.Label(new Rect(rect.x, rect.y, rect.width, 28), "配置方案", InterfaceMenu.Accent, 19);

        float tabW = (rect.width - 8f) / 2f;
        if (InterfaceMenu.Button(new Rect(rect.x, rect.y + 36, tabW, 32), $"内置梯度预设（{builtins.Count}）", activeTab == "builtin"))
        {
            activeTab = "builtin";
            scroll = Vector2.zero;
        }
        if (InterfaceMenu.Button(new Rect(rect.x + tabW + 8, rect.y + 36, tabW, 32), $"玩家自定义方案（{plans.Count}）", activeTab == "custom"))
        {
            activeTab = "custom";
            scroll = Vector2.zero;
        }

        var hotkeys = Plugin.Self.Config
            .Where(p => ShortcutBindings.IsBinding(p.Value.BoxedValue) && ShortcutBindings.Assigned(p.Value.BoxedValue))
            .GroupBy(p => ShortcutBindings.Label(p.Value))
            .Where(g => g.Count() > 1)
            .Select(g => g.Key + "：" + string.Join(" / ", g.Select(p => p.Value.Description.Tags.OfType<CnConfig.ConfigurationManagerAttributes>().FirstOrDefault()?.DispName ?? p.Key.Key)))
            .ToList();

        if (activeTab == "builtin")
        {
            var view = new Rect(rect.x, rect.y + 78, rect.width, Math.Max(60, rect.height - 178));
            float cardH = 104f, gap = 10f;
            scroll = GUI.BeginScrollView(view, scroll, new Rect(0, 0, view.width - 18, Math.Max(60, builtins.Count * (cardH + gap))));
            try
            {
                for (int i = 0; i < builtins.Count; i++)
                {
                    var preset = builtins[i];
                    float y = i * (cardH + gap);
                    string title = preset.Name;
                    bool selected = activePreset == title;
                    InterfaceMenu.Surface(new Rect(0, y, view.width - 24, cardH), selected ? new Color(0.22f, 0.55f, 0.38f, 0.16f) : new Color(1, 1, 1, 0.035f), 8);
                    InterfaceMenu.Label(new Rect(12, y + 8, view.width - 140, 24), $"{preset.Name}（{preset.Summary}）", InterfaceMenu.Accent, 14);
                    InterfaceMenu.Paragraph(new Rect(12, y + 34, view.width - 140, 64), preset.Details, null, 12);
                    if (InterfaceMenu.Button(new Rect(view.width - 118, y + 34, 86, 34), selected ? "已套用" : "套用", selected))
                        try { ApplySettings(title, preset.Settings); } catch (Exception e) { status = e.Message; }
                }
            }
            finally { GUI.EndScrollView(); }
        }
        else
        {
            name = InterfaceMenu.Field(new Rect(rect.x, rect.y + 78, rect.width - 170, 31), name);
            if (InterfaceMenu.Button(new Rect(rect.xMax - 158, rect.y + 78, 158, 31), "保存当前设置"))
            {
                try
                {
                    if (corrupt) throw new ArgumentException("请先修复方案文件，防止覆盖。");
                    string title = name.Trim();
                    if (title.Length is < 1 or > 80) throw new ArgumentException("请输入 1～80 字的方案名称。");
                    var updated = plans.Where(p => !p.Name.Equals(title, StringComparison.OrdinalIgnoreCase)).Append(new Plan(title, Snapshot())).ToList();
                    PresetStorage.Save(FilePath, updated);
                    plans = updated;
                    status = "已保存玩家方案：" + title;
                }
                catch (Exception e) { status = e.Message; }
            }

            var view = new Rect(rect.x, rect.y + 118, rect.width, Math.Max(60, rect.height - 218));
            float cardH = 74f, gap = 10f;
            scroll = GUI.BeginScrollView(view, scroll, new Rect(0, 0, view.width - 18, Math.Max(60, plans.Count * (cardH + gap))));
            Plan? remove = null;
            try
            {
                if (plans.Count == 0)
                {
                    InterfaceMenu.Label(new Rect(8, 12, view.width - 36, 30), "暂无玩家自定义方案，可在上方输入名称保存当前配置。", null, 13);
                }
                for (int i = 0; i < plans.Count; i++)
                {
                    var plan = plans[i];
                    float y = i * (cardH + gap);
                    bool selected = activePreset == plan.Name;
                    InterfaceMenu.Surface(new Rect(0, y, view.width - 24, cardH), selected ? new Color(0.22f, 0.55f, 0.38f, 0.16f) : new Color(1, 1, 1, 0.035f), 8);
                    InterfaceMenu.Label(new Rect(12, y + 8, view.width - 245, 24), plan.Name, InterfaceMenu.Accent, 14);
                    InterfaceMenu.Paragraph(new Rect(12, y + 34, view.width - 245, 34), DescribeCustomPlan(plan), null, 11);
                    if (InterfaceMenu.Button(new Rect(view.width - 222, y + 20, 90, 32), "套用", selected))
                        try { ApplySettings(plan.Name, plan.Settings); } catch (Exception e) { status = e.Message; }
                    if (InterfaceMenu.Button(new Rect(view.width - 122, y + 20, 90, 32), "删除"))
                        remove = plan;
                }
            }
            finally { GUI.EndScrollView(); }

            if (remove != null)
            {
                try
                {
                    var updated = plans.Where(p => p != remove).ToList();
                    PresetStorage.Save(FilePath, updated);
                    plans = updated;
                    status = "已删除玩家方案：" + remove.Name;
                }
                catch (Exception e) { status = e.Message; }
            }
        }

        InterfaceMenu.Paragraph(
            new Rect(rect.x, rect.yMax - 90, rect.width, 84),
            status + "\n按键复用提醒（部分为共用窗口键）：" + (hotkeys.Count == 0 ? "未发现复用" : string.Join("；", hotkeys.Take(4))),
            null,
            12);
    }
}
