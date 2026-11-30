global using Screen = LocalSpt5Esp.InterfaceScreen;
using System;
using BepInEx.Configuration;
using UnityEngine;

namespace LocalSpt5Esp;

// World projections use physical pixels. Logical dimensions apply only inside a menu/dialog scope.
internal static class InterfaceScreen
{
    internal static int width => (int)MathF.Round(UnityEngine.Screen.width / UiScale.Current);
    internal static int height => (int)MathF.Round(UnityEngine.Screen.height / UiScale.Current);
}

internal static class UiScale
{
    static ConfigEntry<bool>? automatic;
    static ConfigEntry<float>? percent;
    static int depth;
    internal static float Current { get; private set; } = 1;
    internal static float Resolved => UiScaleRules.Resolve(UnityEngine.Screen.width, UnityEngine.Screen.height, automatic?.Value ?? true, percent?.Value ?? 100);

    internal static void Initialize(ConfigFile config)
    {
        automatic = config.Bind("24. Interface", "Automatic UI scaling", true,
            new ConfigDescription("根据显示分辨率自动缩放菜单、页面和弹窗。", null,
                new CnConfig.ConfigurationManagerAttributes { DispName = "自动适配高分辨率", Category = "24. 界面与主题" }));
        percent = config.Bind("24. Interface", "Manual UI scale percent", 100f,
            new ConfigDescription("关闭自动适配后使用的界面缩放百分比。", new AcceptableValueRange<float>(75, 250),
                new CnConfig.ConfigurationManagerAttributes { DispName = "手动界面缩放 %", Category = "24. 界面与主题" }));
    }

    internal static int LogicalWidth => (int)MathF.Round(UnityEngine.Screen.width / Resolved);
    internal static int LogicalHeight => (int)MathF.Round(UnityEngine.Screen.height / Resolved);
    internal static Vector2 ToGui(Vector2 point) => new(UiScaleRules.Logical(point.x, Current), UiScaleRules.Logical(point.y, Current));
    internal static Vector3 ToGui(Vector3 point) => new(UiScaleRules.Logical(point.x, Current), UiScaleRules.Logical(point.y, Current), point.z);
    internal static Vector3 ToPhysical(Vector3 point) => new(UiScaleRules.Physical(point.x, Current), UiScaleRules.Physical(point.y, Current), point.z);
    internal static Rect ToPhysical(Rect rect) => new(UiScaleRules.Physical(rect.x, Current), UiScaleRules.Physical(rect.y, Current), UiScaleRules.Physical(rect.width, Current), UiScaleRules.Physical(rect.height, Current));

    internal static Scope Begin() => new(depth > 0 ? Current : Resolved);
    internal static Scope Begin(float scale) => new(scale);
    internal readonly struct Scope : IDisposable
    {
        readonly Matrix4x4 matrix;
        readonly float previous;
        internal Scope(float scale)
        {
            matrix = GUI.matrix; previous = Current;
            float chosen = float.IsFinite(scale) && scale > 0 ? scale : 1;
            GUI.matrix = matrix * Matrix4x4.Scale(new(chosen / previous, chosen / previous, 1));
            Current = chosen; depth++;
        }
        public void Dispose() { GUI.matrix = matrix; Current = previous; depth = Math.Max(0, depth - 1); }
    }

    internal static void DrawControls(Rect rect)
    {
        if (automatic == null || percent == null) return;
        InterfaceMenu.Label(new(rect.x, rect.y, rect.width, 28), $"界面缩放 · 当前 {Resolved * 100:F0}%", InterfaceMenu.Accent, 18);
        if (InterfaceMenu.Button(new(rect.x, rect.y + 38, 216, 32), automatic.Value ? "● 自动适配高分辨率" : "○ 手动界面缩放", automatic.Value))
        { if (automatic.Value) percent.Value = Resolved * 100; automatic.Value = !automatic.Value; ClickSelect.Close(); }
        InterfaceMenu.Label(new(rect.x + 228, rect.y + 38, rect.width - 228, 32), "1080p 100% · 2K 133% · 4K 200%", null, 12);
        bool wasEnabled = GUI.enabled; GUI.enabled = wasEnabled && !automatic.Value;
        try
        {
            float value = InterfaceMenu.Slider(new(rect.x, rect.y + 87, Math.Max(100, rect.width - 90), 22), percent.Value, 75, 250);
            if (Math.Abs(value - percent.Value) > .1f) { percent.Value = MathF.Round(value); ClickSelect.Close(); }
            InterfaceMenu.Label(new(rect.xMax - 78, rect.y + 78, 78, 30), $"{percent.Value:F0}%", null, 13);
        }
        finally { GUI.enabled = wasEnabled; }
    }
}
