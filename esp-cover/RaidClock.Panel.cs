using UnityEngine;

namespace LocalSpt5Esp;

internal static partial class RaidClock
{
    static Vector2 panelScroll;
    const float CardGap = 14, TimeCard = 304, WeatherCard = 254, NextCard = 174;

    internal static void DrawPage(Rect viewport)
    {
        float width = Math.Max(1, viewport.width - 24);
        bool columns = width >= 700;
        float cell = columns ? (width - CardGap) / 2 : width;
        float seasonHeight = LiveSeasonControl.PanelHeight + 32, skyHeight = SkyTint.PanelHeight + 32;
        float leftHeight = TimeCard + WeatherCard + NextCard + 2 * CardGap;
        float rightHeight = TimeCard + seasonHeight + skyHeight + 2 * CardGap;
        float bodyHeight = columns ? Math.Max(leftHeight, rightHeight) : leftHeight + rightHeight + CardGap;
        float height = 170 + bodyHeight + CardGap + RaidEnd.PanelHeight + 8;
        panelScroll = GUI.BeginScrollView(viewport, panelScroll, new Rect(0, 0, width, height));
        try
        {
            DrawSummary(new Rect(0, 0, width, 110));
            WorldPause.Draw(new Rect(0, 120, width, 32));
            Rect Card(float x, float y, float h)
            {
                InterfaceMenu.Surface(new Rect(x, y, cell, h), Color.Lerp(InterfaceMenu.Background, InterfaceMenu.Text, .035f), 10);
                return new Rect(x + 16, y + 16, cell - 32, h - 32);
            }
            float left = 170, right = columns ? 170 : 170 + leftHeight + CardGap;
            float rx = columns ? cell + CardGap : 0;
            DrawRemaining(Card(0, left, TimeCard)); left += TimeCard + CardGap;
            RaidEnvironment.DrawWeather(Card(0, left, WeatherCard)); left += WeatherCard + CardGap;
            RaidStartClock.Draw(Card(0, left, NextCard));
            RaidEnvironment.DrawClock(Card(rx, right, TimeCard)); right += TimeCard + CardGap;
            LiveSeasonControl.Draw(Card(rx, right, seasonHeight)); right += seasonHeight + CardGap;
            SkyTint.Draw(Card(rx, right, skyHeight));
            RaidEnd.Draw(new Rect(0, 170 + bodyHeight + CardGap, width, RaidEnd.PanelHeight));
        }
        finally { GUI.EndScrollView(); }
    }

    static void DrawSummary(Rect rect)
    {
        float half = (rect.width - CardGap) / 2;
        InterfaceMenu.Label(new Rect(rect.x, rect.y, rect.width, 26), "当前战局", InterfaceMenu.Text, 18);
        InterfaceMenu.Label(new Rect(rect.xMax - 220, rect.y, 220, 26), "本机时间  " + DateTime.Now.ToString("HH:mm:ss"), null, 12);
        var clock = new Rect(rect.x, rect.y + 34, half, 76);
        var remaining = new Rect(clock.xMax + CardGap, clock.y, half, clock.height);
        foreach (var card in new[] { clock, remaining }) InterfaceMenu.Surface(card, Color.Lerp(InterfaceMenu.Background, InterfaceMenu.Text, .045f), 10);
        InterfaceMenu.Label(new Rect(clock.x + 14, clock.y + 6, half - 28, 22), RaidEnvironment.TimePaused ? "游戏时间 · 已暂停" : "游戏时间", null, 12);
        InterfaceMenu.Label(new Rect(clock.x + 14, clock.y + 29, half - 28, 38), GameTime, InterfaceMenu.Text, 26);
        InterfaceMenu.Label(new Rect(remaining.x + 14, remaining.y + 6, half - 28, 22), WorldPause.Active || PauseRemaining.Value ? "剩余时间 · 已暂停" : "剩余时间", null, 12);
        var time = DisplayTime;
        InterfaceMenu.Label(new Rect(remaining.x + 14, remaining.y + 29, half - 28, 38), time is { } value ? RaidRules.WholeClock(value.Second) : "未同步", RemainingColor(time), 26, outline: true);
    }

    static void DrawRemaining(Rect rect)
    {
        float x = rect.x, y = rect.y, w = rect.width, half = (w - 8) / 2;
        InterfaceMenu.Label(new Rect(x, y, w, 26), "剩余时间", InterfaceMenu.Accent, 17);
        if (InterfaceMenu.Button(new Rect(x, y + 36, w, 32), "超时不迷失 · " + (PreventTimeout.Value ? "已开启" : "已关闭"), PreventTimeout.Value)) PreventTimeout.Value = !PreventTimeout.Value;
        if (InterfaceMenu.Button(new Rect(x, y + 76, half, 32), PauseRemaining.Value ? "恢复剩余时间" : "暂停剩余时间", PauseRemaining.Value)) PauseRemaining.Value = !PauseRemaining.Value;
        if (InterfaceMenu.Button(new Rect(x + half + 8, y + 76, half, 32), "调整时间窗大小")) InterfaceMenu.BeginLayout();
        InterfaceMenu.Label(new Rect(x, y + 118, w - 112, 26), "设置剩余时间", null, 13);
        if (InterfaceMenu.Button(new Rect(rect.xMax - 104, y + 118, 104, 26), useHms ? "切换分钟" : "切换时分秒")) useHms = !useHms;
        float input = w - 72, cell = input / 3;
        string Part(float px, string value, string label)
        {
            InterfaceMenu.Label(new Rect(px, y + 154, 18, 32), label, null, 12);
            return InterfaceMenu.Field(new Rect(px + 20, y + 154, cell - 24, 32), value);
        }
        if (useHms) { hoursPart = Part(x, hoursPart, "时"); minutesPart = Part(x + cell, minutesPart, "分"); secondsPart = Part(x + 2 * cell, secondsPart, "秒"); }
        else minutes = InterfaceMenu.Field(new Rect(x, y + 154, input - 4, 32), minutes);
        if (InterfaceMenu.Button(new Rect(rect.xMax - 64, y + 154, 64, 32), "应用")) Action(() => SetRemaining(useHms ? RaidRules.Hms(hoursPart, minutesPart, secondsPart) : RaidRules.Minutes(minutes)));
        if (InterfaceMenu.Button(new Rect(x, y + 198, half, 32), "＋ 15 分钟")) Action(() => SetRemaining(Math.Min(RaidRules.MaximumSeconds, Math.Max(0, Remaining ?? throw new ArgumentException("计时未同步")) + 900)));
        if (InterfaceMenu.Button(new Rect(x + half + 8, y + 198, half, 32), "＋ 60 分钟")) Action(() => SetRemaining(Math.Min(RaidRules.MaximumSeconds, Math.Max(0, Remaining ?? throw new ArgumentException("计时未同步")) + 3600)));
        string message = notice.Length > 0 ? notice : !scenarioHook || !stopHook ? "结束拦截未就绪，正在使用计时期限保护。" : "";
        if (message.Length > 0) InterfaceMenu.Paragraph(new Rect(x, y + 240, w, 32), message, null, 11);
    }
}
