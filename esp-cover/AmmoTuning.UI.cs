using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityEngine;

namespace LocalSpt5Esp;

internal static partial class AmmoTuning
{
    sealed class Draft(AmmoValues? value)
    {
        internal bool Enabled = value?.Enabled ?? true;
        internal string Damage = Format(value?.Damage), Penetration = Format(value?.Penetration), Ricochet = value?.Ricochet?.ShiftedText(2) ?? "";
    }
    static AmmoTuningRules.Round[]? catalog;
    static AmmoTuningRules.Round[] filtered = [];
    static string[] calibers = [], caliberNames = [];
    static readonly string[] grades = ["全部等级", "0 级 · 穿甲 < 10", "1 级 · 穿甲 10–19", "2 级 · 穿甲 20–29", "3 级 · 穿甲 30–39", "4 级 · 穿甲 40–49", "5 级 · 穿甲 50–59", "6 级以上 · 穿甲 ≥ 60"];
    static readonly string[] scopes = ["全局", "命中玩家时", "命中 AI 时"];
    static readonly Dictionary<(string, AmmoAudience), Draft> drafts = new();
    static int caliber, grade;
    static AmmoAudience scope;
    static string selected = "", query = "", appliedFilter = "", notice = "";
    static Vector2 listScroll, detailScroll;
    static bool editedOnly;
    static string pickedProfile = "", profileName = "", lastProfile = "";

    static void ResetDrafts()
    {
        drafts.Clear(); appliedFilter = ""; detailScroll = Vector2.zero; lastProfile = "";
    }

    static Dictionary<string, AmmoRule> DraftRules()
    {
        var updated = new Dictionary<string, AmmoRule>(rules, StringComparer.Ordinal);
        foreach (var pair in drafts)
        {
            var draft = pair.Value;
            var values = new AmmoValues(draft.Enabled, Parse(draft.Damage), Parse(draft.Penetration), Parse(draft.Ricochet, -2));
            var row = (updated.GetValueOrDefault(pair.Key.Item1) ?? new(pair.Key.Item1)).With(pair.Key.Item2, values.HasValues ? values : null);
            if (row.Empty) updated.Remove(row.Id); else updated[row.Id] = row;
        }
        return updated;
    }

    static string Format(AmmoNumber? value) => value?.Text ?? "";
    static string Display(AmmoNumber? value, float fallback) => value?.Text ?? fallback.ToString("G5", CultureInfo.InvariantCulture);
    static string Name(AmmoTuningRules.Round round) => LootDisplay.TemplateName(round.Id);

    static void LoadCatalog()
    {
        if (catalog != null) return;
        using var stream = File.OpenRead(ItemCatalog.DatabasePath);
        using var document = JsonDocument.Parse(stream);
        catalog = AmmoTuningRules.ReadCatalog(document.RootElement);
        calibers = catalog.Select(round => round.Caliber).Distinct(StringComparer.Ordinal).OrderBy(ItemCatalog.FormatCaliber, StringComparer.Ordinal).Prepend("").ToArray();
        caliberNames = calibers.Select(code => code.Length == 0 ? "全部口径 / 弹头" : ItemCatalog.FormatCaliber(code)).ToArray();
        appliedFilter = "";
    }

    static void Filter()
    {
        string key = query + "\n" + caliber + "/" + grade + "/" + editedOnly + "/" + rules.Count + "/" + I18n.English;
        if (key == appliedFilter) return;
        appliedFilter = key;
        filtered = catalog!.Where(round => (caliber == 0 || round.Caliber == calibers[caliber]) &&
            (grade == 0 || round.Grade == grade - 1) && (!editedOnly || rules.ContainsKey(round.Id)) &&
            (query.Length == 0 || (Name(round) + " " + round.Id + " " + ItemCatalog.FormatCaliber(round.Caliber)).Contains(query.Trim(), StringComparison.OrdinalIgnoreCase))).ToArray();
        listScroll = Vector2.zero;
        if (!filtered.Any(round => round.Id == selected)) selected = filtered.FirstOrDefault()?.Id ?? "";
    }

    internal static void Draw(Rect rect)
    {
        try { LoadCatalog(); }
        catch (Exception error) { InterfaceMenu.Paragraph(rect, "子弹目录读取失败：" + error.Message, Color.yellow); return; }
        InterfaceMenu.Label(new(rect.x, rect.y, rect.width - 150, 28), "子弹 · 每种弹药独立设置", InterfaceMenu.Accent, 18);
        if (InterfaceMenu.Button(new(rect.xMax - 142, rect.y, 142, 28), editedOnly ? "仅看已修改" : "显示全部", editedOnly)) editedOnly = !editedOnly;
        DrawProfiles(new(rect.x, rect.y + 36, rect.width, 76));
        float searchWidth = Math.Max(100, rect.width * .42f);
        query = InterfaceMenu.Field(new(rect.x, rect.y + 124, searchWidth, 32), query);
        if (query.Length == 0) InterfaceMenu.Label(new(rect.x + 8, rect.y + 124, searchWidth - 16, 32), "搜索子弹名称或模板 ID…", Color.Lerp(InterfaceMenu.Text, InterfaceMenu.Background, .5f), 12);
        float filterWidth = (rect.width - searchWidth - 20) / 2;
        int chosen = ClickSelect.Draw(new(rect.x + searchWidth + 10, rect.y + 124, filterWidth, 32), "ammo-caliber", caliberNames[caliber], caliberNames, caliber);
        if (chosen >= 0) caliber = chosen;
        chosen = ClickSelect.Draw(new(rect.xMax - filterWidth, rect.y + 124, filterWidth, 32), "ammo-grade", grades[grade], grades, grade);
        if (chosen >= 0) grade = chosen;
        Filter();
        var body = new Rect(rect.x, rect.y + 170, rect.width, Math.Max(80, rect.height - 170));
        float leftWidth = Math.Clamp(body.width * .43f, 260, 470);
        DrawList(new(body.x, body.y, leftWidth, body.height));
        var round = filtered.FirstOrDefault(round => round.Id == selected);
        if (round == null) { InterfaceMenu.Paragraph(new(body.x + leftWidth + 18, body.y + 14, body.width - leftWidth - 18, 80), "没有匹配的子弹，请调整筛选条件。"); return; }
        DrawDetails(new(body.x + leftWidth + 18, body.y, body.width - leftWidth - 18, body.height), round);
    }

    static void DrawProfiles(Rect rect)
    {
        if (lastProfile != activeProfile) { lastProfile = activeProfile; profileName = activeProfile; pickedProfile = activeProfile; }
        bool old = GUI.enabled; GUI.enabled = old && !unreadable;
        try
        {
            float pickerWidth = rect.width * .36f, nameWidth = Math.Max(80, rect.width - pickerWidth - 268);
            int picked = ClickSelect.Draw(new(rect.x, rect.y, pickerWidth, 32), "ammo-profiles", "SQLite · " + pickedProfile, profileNames, Array.IndexOf(profileNames, pickedProfile));
            if (picked >= 0) pickedProfile = profileNames[picked];
            if (InterfaceMenu.Button(new(rect.x + pickerWidth + 8, rect.y, 76, 32), "载入方案"))
                try { LoadProfile(pickedProfile); notice = "已载入：" + pickedProfile; }
                catch (Exception error) { notice = error.Message; }
            profileName = InterfaceMenu.Field(new(rect.x + pickerWidth + 94, rect.y, nameWidth, 32), profileName);
            if (InterfaceMenu.Button(new(rect.xMax - 158, rect.y, 158, 32), profileNames.Contains(profileName.Trim()) ? "保存覆盖同名方案" : "保存为新方案"))
                try { SaveProfile(profileName); notice = "已保存到 SQLite：" + activeProfile; }
                catch (Exception error) { notice = error.Message; }
            if (InterfaceMenu.Button(new(rect.x, rect.y + 42, 210, 30), globalEnabled ? "● 全局设置 · 开启" : "○ 全局设置 · 关闭", globalEnabled))
                try { SetGlobal(!globalEnabled); }
                catch (Exception error) { notice = error.Message; }
            InterfaceMenu.Label(new(rect.x + 222, rect.y + 42, rect.width - 222, 30), "全局独立开关 · 按被击中的角色分别生效", null, 11);
        }
        finally { GUI.enabled = old; }
    }

    static void DrawList(Rect rect)
    {
        InterfaceMenu.Label(new(rect.x, rect.y, rect.width, 24), $"{filtered.Length} 种子弹 · 按原生穿甲排序", null, 12);
        var view = new Rect(rect.x, rect.y + 30, rect.width, rect.height - 30);
        const float rowHeight = 88;
        listScroll = GUI.BeginScrollView(view, listScroll, new(0, 0, view.width - 20, Math.Max(view.height - 1, filtered.Length * rowHeight)));
        int first = Math.Max(0, (int)(listScroll.y / rowHeight) - 1), last = Math.Min(filtered.Length, (int)((listScroll.y + view.height) / rowHeight) + 2);
        for (int i = first; i < last; i++)
        {
            var round = filtered[i]; var row = new Rect(0, i * rowHeight, view.width - 24, rowHeight - 6);
            if (InterfaceMenu.Button(row, "", selected == round.Id)) { selected = round.Id; detailScroll = Vector2.zero; }
            InterfaceMenu.Label(new(row.x + 10, row.y + 4, row.width - 20, 25), Name(round), selected == round.Id ? InterfaceMenu.Accent : null, 13);
            InterfaceMenu.Label(new(row.x + 10, row.y + 31, row.width - 20, 20), ItemCatalog.FormatCaliber(round.Caliber), null, 11);
            string modified = rules.TryGetValue(round.Id, out var rule)
                ? " · " + string.Join("/", Enum.GetValues<AmmoAudience>().Where(a => rule.For(a) != null).Select(a => scopes[(int)a])) : "";
            InterfaceMenu.Label(new(row.x + 10, row.y + 53, row.width - 20, 23), $"伤 {round.Damage:G4} · 穿 {round.Penetration:G4} · {round.Grade} 级{modified}", null, 11);
        }
        GUI.EndScrollView();
    }

    static void DrawDetails(Rect rect, AmmoTuningRules.Round round)
    {
        var backdrop = InterfaceMenu.Background; backdrop.a = .97f;
        InterfaceMenu.Surface(rect, backdrop, 9);
        rect = new(rect.x + 12, rect.y + 8, rect.width - 24, rect.height - 16);
        detailScroll = GUI.BeginScrollView(rect, detailScroll, new(0, 0, rect.width - 20, Math.Max(rect.height - 1, 700)));
        float width = rect.width - 26;
        InterfaceMenu.Label(new(0, 0, width, 30), Name(round), InterfaceMenu.Accent, 18);
        InterfaceMenu.Label(new(0, 32, width, 22), ItemCatalog.FormatCaliber(round.Caliber) + " · " + (round.Projectiles > 1 ? $"{round.Projectiles} 颗弹丸 · 伤害按单丸" : "单弹丸") + " · 原生穿甲 " + round.Grade + " 级", null, 12);
        InterfaceMenu.Label(new(0, 56, width, 22), round.Id, Color.Lerp(InterfaceMenu.Text, InterfaceMenu.Background, .35f), 11);
        float tabWidth = (width - 12) / 3;
        for (int i = 0; i < scopes.Length; i++)
            if (InterfaceMenu.Button(new(i * (tabWidth + 6), 90, tabWidth, 34), scopes[i], (int)scope == i)) scope = (AmmoAudience)i;
        var rule = Rule(round.Id);
        if (!drafts.TryGetValue((round.Id, scope), out var draft)) drafts[(round.Id, scope)] = draft = new(rule.For(scope));
        if (InterfaceMenu.Button(new(0, 136, width, 30), draft.Enabled ? "● 启用这套设置" : "○ 暂停这套设置", draft.Enabled)) draft.Enabled = !draft.Enabled;
        InterfaceMenu.Label(new(0, 176, width, 24), "按被击中的角色区分，与开枪者无关；空白继承已开启的全局／原生值。", null, 11);
        Field(212, "伤害", round.Damage, ref draft.Damage);
        Field(296, "穿甲", round.Penetration, ref draft.Penetration);
        Field(380, "跳弹率 %", round.Ricochet * 100, ref draft.Ricochet);
        bool previousEnabled = GUI.enabled;
        GUI.enabled = previousEnabled && !unreadable;
        try
        {
            if (InterfaceMenu.Button(new(0, 476, width * .55f - 4, 36), "保存此子弹 · " + scopes[(int)scope]))
                try
                {
                    var values = new AmmoValues(draft.Enabled, Parse(draft.Damage), Parse(draft.Penetration), Parse(draft.Ricochet, -2));
                    Store(round.Id, scope, values.HasValues ? values : null);
                    appliedFilter = ""; notice = "已保存 · 从下一发子弹开始生效";
                }
                catch (Exception error) { notice = error.Message; }
            if (InterfaceMenu.Button(new(width * .55f + 4, 476, width * .45f - 4, 36), "清除此范围设置"))
                try { Store(round.Id, scope, null); drafts.Remove((round.Id, scope)); appliedFilter = ""; notice = "已清除本范围，恢复继承值"; }
                catch (Exception error) { notice = error.Message; }
        }
        finally { GUI.enabled = previousEnabled; }
        var effective = AmmoTuningRules.Resolve(Rule(round.Id), scope == AmmoAudience.Global ? null : scope, globalEnabled);
        InterfaceMenu.Label(new(0, 526, width, 26), "当前已保存 · " + scopes[(int)scope], InterfaceMenu.Accent, 13);
        InterfaceMenu.Label(new(0, 556, width, 28), $"伤害 {Display(effective.Damage, round.Damage)}  /  穿甲 {Display(effective.Penetration, round.Penetration)}  /  跳弹 {effective.Ricochet?.ShiftedText(2) ?? (round.Ricochet * 100).ToString("G5", CultureInfo.InvariantCulture)}%", null, 12);
        InterfaceMenu.Paragraph(new(0, 592, width, 48), "跳弹率为弹药基础系数，最终跳弹仍受命中角度与材质影响。", null, 11);
        InterfaceMenu.Paragraph(new(0, 650, width, 46), problem.Length > 0 ? problem : notice, problem.Length > 0 ? Color.yellow : InterfaceMenu.Accent, 12);
        GUI.EndScrollView();

        void Field(float y, string name, float original, ref string text)
        {
            InterfaceMenu.Label(new(0, y, width, 22), $"{name}  ·  原生 {original:G5}", null, 13);
            text = InterfaceMenu.Field(new(0, y + 29, width * .64f, 32), text);
            InterfaceMenu.Label(new(width * .64f + 10, y + 29, width * .36f - 10, 32), "不设上下限", null, 11);
        }
    }

    static AmmoNumber? Parse(string text, int power = 0)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        return AmmoNumber.Parse(text, power);
    }
}
