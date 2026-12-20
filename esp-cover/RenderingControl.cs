using BepInEx.Configuration;
using EFT.CameraControl;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using RenderStackStructure.Core;
using UnityEngine;
using UnityEngine.Rendering;
using NativeGrade = RenderStackStructure.ImageEffects.GradingPostFxStructure.GradingPostFx;

namespace LocalSpt5Esp;

internal static class RenderingControl
{
    const string Section = "80. 渲染";
    static ConfigEntry<bool> enabled = null!, invert = null!, fill = null!;
    static readonly List<ConfigEntry<float>> parameters = new();
    static ConfigEntry<float> exposure = null!, brightness = null!, contrast = null!, gamma = null!, temperature = null!, tint = null!, saturation = null!, vibrance = null!, hue = null!, shadows = null!, midtones = null!, highlights = null!, black = null!, white = null!, red = null!, green = null!, blue = null!, lift = null!, gain = null!, sepia = null!, fillStrength = null!;
    static readonly Dictionary<IntPtr, Camera> cameras = new();
    static readonly Dictionary<IntPtr, Resources> resources = new();
    static Texture2D? lut;
    static Material? reference;
    static Light? light;
    static long revision, builtRevision = -1, passes;
    static float changedAt, nextError;
    static string error = "";
    static RenderingSettings? cachedSettings;
    static Vector2 scroll;
    static IntPtr world;
    sealed class Resources(Material material)
    {
        internal readonly Material Material = new(material) { hideFlags = HideFlags.HideAndDontSave };
    }

    internal static void Initialize(Plugin plugin)
    {
        enabled = FeatureConfig.Bind(Section, "Enabled", "颜色调整", false);
        invert = FeatureConfig.Bind(Section, "Invert colors", "颜色反转", false);
        fill = FeatureConfig.Bind(Section, "Fill light", "黑暗环境补光", false);
        ConfigEntry<float> Add(string key, string name, float value, float low, float high)
        {
            var entry = FeatureConfig.Bind(Section, key, name, value, "", new AcceptableValueRange<float>(low, high));
            entry.SettingChanged += Changed; parameters.Add(entry); return entry;
        }
        exposure = Add("Exposure", "曝光度（EV）", 0, -5, 5);
        brightness = Add("Brightness", "亮度偏移", 0, -1, 1);
        contrast = Add("Contrast", "对比度", 1, 0, 3);
        gamma = Add("Gamma", "伽马值", 1, .1f, 4);
        temperature = Add("Temperature", "色温（K）", 6500, 1000, 15000);
        tint = Add("Tint", "色调偏移（绿／洋红）", 0, -1, 1);
        saturation = Add("Saturation", "饱和度", 1, 0, 3);
        vibrance = Add("Vibrance", "自然饱和度", 0, -1, 2);
        hue = Add("Hue", "色相旋转（度）", 0, -180, 180);
        shadows = Add("Shadows", "暗部提亮", 0, -1, 1);
        midtones = Add("Midtones", "中间调", 0, -1, 1);
        highlights = Add("Highlights", "高光", 0, -1, 1);
        black = Add("Black point", "黑场", 0, -1, 1);
        white = Add("White point", "白场", 1, 0, 2);
        lift = Add("Lift", "阴影基底", 0, -1, 1);
        gain = Add("Gain", "整体增益", 1, 0, 4);
        red = Add("Red gain", "红通道增益", 1, 0, 3);
        green = Add("Green gain", "绿通道增益", 1, 0, 3);
        blue = Add("Blue gain", "蓝通道增益", 1, 0, 3);
        sepia = Add("Sepia", "棕褐色调", 0, 0, 1);
        fillStrength = Add("Fill strength", "补光强度", .25f, 0, 3);
        invert.SettingChanged += Changed;
        plugin.Patches.Patch(AccessTools.Method(typeof(NativeGrade), nameof(NativeGrade.Render)), postfix: new HarmonyMethod(typeof(RenderingControl), nameof(AfterGrade)));
        plugin.Patches.Patch(AccessTools.PropertyGetter(typeof(NativeGrade), nameof(NativeGrade.IsEnabled)), postfix: new HarmonyMethod(typeof(RenderingControl), nameof(Enabled)));
    }

    static void Changed(object? sender, EventArgs args) { revision++; changedAt = Time.unscaledTime; cachedSettings = null; }
    static RenderingSettings Settings() => cachedSettings ??= new(exposure.Value, brightness.Value, contrast.Value, gamma.Value, temperature.Value, tint.Value, saturation.Value, vibrance.Value, hue.Value, shadows.Value, midtones.Value, highlights.Value, black.Value, white.Value, red.Value, green.Value, blue.Value, lift.Value, gain.Value, sepia.Value, invert.Value);
    internal static void ObserveGrade(Camera camera, NativeGrade grade) { cameras[grade.Pointer] = camera; reference = grade._material; }
    static bool Wants(Camera? camera) => enabled.Value && !Settings().Neutral && RaidClock.Active && camera != null && CameraManager.Instance?.Camera?.Pointer == camera.Pointer;
    static void Enabled(NativeGrade __instance, ref bool __result)
    {
        if (cameras.TryGetValue(__instance.Pointer, out var camera) && Wants(camera)) __result = true;
    }

    static void AfterGrade(NativeGrade __instance, ImageEffectContext __0, RenderResult __result)
    {
        try
        {
            if (__result != RenderResult.Execute || !Wants(__0.Camera)) return;
            if (!Settings().Valid) { error = "伽马值和色温须大于零，白场须大于黑场。"; return; }
            if (lut == null || builtRevision != revision && Time.unscaledTime >= changedAt + .12f) Rebuild();
            var source = __0.Destination;
            if (source == null || __instance._material == null || lut == null) return;
            if (!resources.TryGetValue(__instance.Pointer, out var owned)) resources[__instance.Pointer] = owned = new(__instance._material);
            owned.Material.SetTexture(NativeGrade.LutTextId, lut);
            owned.Material.SetFloat(NativeGrade.LutAmountId, 1);
            // The main camera receives the composed optic image. Apply once here,
            // after native PostFX/Nw11, so a scope does not receive the grade twice.
            var commands = __0.CommandBuffer;
            int temporary = Shader.PropertyToID("_SptAssistantRenderingCopy");
            var descriptor = source.descriptor; descriptor.depthBufferBits = 0; descriptor.msaaSamples = 1;
            commands.GetTemporaryRT(temporary, descriptor, FilterMode.Bilinear);
            commands.Blit(source, new RenderTargetIdentifier(temporary));
            commands.Blit(new RenderTargetIdentifier(temporary), new RenderTargetIdentifier(source), owned.Material, 8);
            commands.ReleaseTemporaryRT(temporary);
            passes++; error = "";
        }
        catch (Exception exception) { Warn(exception); }
    }

    static void Rebuild()
    {
        lut = BuildLut(Settings(), lut); builtRevision = revision;
    }
    static Texture2D BuildLut(RenderingSettings settings, Texture2D? texture = null)
    {
        if (!settings.Valid) throw new ArgumentException("伽马值和色温须大于零，白场须大于黑场。");
        var transform = new RenderingTransform(settings);
        const int edge = 64, width = 512;
        var pixels = new Color32[width * width];
        bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        for (int b = 0; b < edge; b++) for (int g = 0; g < edge; g++) for (int r = 0; r < edge; r++)
        {
            var input = new Color(Math.Clamp((r / 63f - .04f) / .95f, 0, 1), Math.Clamp((g / 63f - .04f) / .95f, 0, 1), Math.Clamp((b / 63f - .04f) / .95f, 0, 1));
            if (linear) input = input.gamma;
            var output = transform.Pixel(input.r, input.g, input.b);
            var color = new Color((float)output.R, (float)output.G, (float)output.B, 1);
            if (linear) color = color.linear;
            int x = b % 8 * edge + r, y = width - 1 - (b / 8 * edge + g);
            pixels[x + y * width] = new Color(.04f + .95f * color.r, .04f + .95f * color.g, .04f + .95f * color.b, 1);
        }
        bool created = texture == null;
        // Native pass 8 samples the tiled LUT with negative V coordinates.
        // Clamp pins every sample to an edge row and tints the whole frame.
        texture ??= new Texture2D(width, width, TextureFormat.RGBA32, false, true) { name = "Assistant rendering LUT", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat };
        try { texture.SetPixels32(new Il2CppStructArray<Color32>(pixels)); texture.Apply(false, false); return texture; }
        catch { if (created) UnityEngine.Object.Destroy(texture); throw; }
    }

    internal static void Tick()
    {
        try
        {
            var current = RaidClock.Active ? Comfort.Common.Singleton<EFT.GameWorld>.Instance : null;
            if (current == null) { Reset(); return; }
            if (world != current.Pointer) { Reset(); world = current.Pointer; }
            if (!enabled.Value || Settings().Neutral) ReleaseGrading();
            if (!fill.Value) { RemoveLight(); return; }
            if (fillStrength.Value < 0) { RemoveLight(); return; }
            var camera = CameraManager.Instance?.Camera;
            if (camera == null) { RemoveLight(); return; }
            if (light == null)
            {
                var go = new GameObject("Assistant rendering fill") { hideFlags = HideFlags.HideAndDontSave };
                try { light = go.AddComponent<Light>(); light.type = LightType.Directional; light.shadows = LightShadows.None; }
                catch { UnityEngine.Object.Destroy(go); throw; }
            }
            light.transform.rotation = camera.transform.rotation;
            light.color = Color.white; light.intensity = fillStrength.Value;
        }
        catch (Exception exception) { RemoveLight(); Warn(exception); }
    }

    static void RemoveLight() { if (light != null) { light.enabled = false; UnityEngine.Object.Destroy(light.gameObject); } light = null; }
    static void ReleaseGrading()
    {
        foreach (var owned in resources.Values) if (owned.Material != null) UnityEngine.Object.Destroy(owned.Material);
        resources.Clear();
        if (lut != null) UnityEngine.Object.Destroy(lut);
        lut = null; builtRevision = -1;
    }
    internal static void Reset() { RemoveLight(); ReleaseGrading(); cameras.Clear(); reference = null; world = IntPtr.Zero; }
    internal static void Shutdown() { Reset(); foreach (var entry in parameters) entry.SettingChanged -= Changed; invert.SettingChanged -= Changed; parameters.Clear(); }
    static void Warn(Exception exception) { error = exception.Message; if (Time.unscaledTime < nextError) return; nextError = Time.unscaledTime + 10; Plugin.Self.Log.LogWarning("Rendering: " + exception); }
    internal static object Diagnostics() => new { enabled = enabled.Value, neutral = Settings().Neutral, invert = invert.Value, fill = fill.Value, light = light != null, passes, revision, builtRevision, materials = resources.Count, shader = reference?.shader?.name, settings = Settings(), valid = Settings().Valid, error };

    internal static object Check()
    {
        if (reference == null) throw new InvalidOperationException("Native grading material is not loaded yet");
        var previous = RenderTexture.active;
        Texture2D? source = null, read = null, testLut = null;
        RenderTexture? target = null;
        Material? material = null;
        var results = new List<object>();
        try
        {
            material = new Material(reference) { hideFlags = HideFlags.HideAndDontSave };
            var inputs = new List<Color> { new(1, 0, 0, 1), new(0, 1, 0, 1), new(0, 0, 1, 1), new(.7f, .1f, .05f, 1), new(.15f, .4f, .8f, 1) };
            for (int i = 0; i <= 32; i++) { float value = i / 32f; inputs.Add(new(value, value, value, 1)); }
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            source = new Texture2D(inputs.Count, 1, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Point };
            source.SetPixels(new Il2CppStructArray<Color>(inputs.Select(c => linear ? c.linear : c).ToArray())); source.Apply();
            read = new Texture2D(inputs.Count, 1, TextureFormat.RGBAFloat, false, true);
            target = new RenderTexture(inputs.Count, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear); target.Create();
            foreach (var (name, settings) in new (string, RenderingSettings)[] {
                ("identity", new()), ("rgb-one", new(Red: 1, Green: 1, Blue: 1)), ("invert", new(Invert: true)), ("exposure", new(Exposure: 1)),
                ("red-gain", new(Red: 1.5f)), ("green-gain", new(Green: 1.5f)), ("blue-gain", new(Blue: 1.5f)),
                ("gamma", new(Gamma: 2)), ("contrast", new(Contrast: 1.5f)), ("warm", new(Temperature: 3000)),
                ("grayscale", new(Saturation: 0)), ("shadows", new(Shadows: .2f)), ("hue", new(Hue: 120)),
                ("combined", new(Exposure: .5f, Contrast: 1.2f, Gamma: 1.1f, Tint: -.1f, Vibrance: .3f, Blue: .8f)) })
            {
                testLut = BuildLut(settings, testLut);
                material.SetTexture(NativeGrade.LutTextId, testLut); material.SetFloat(NativeGrade.LutAmountId, 1);
                Graphics.Blit(source, target, material, 8); RenderTexture.active = target;
                read.ReadPixels(new Rect(0, 0, inputs.Count, 1), 0, 0); read.Apply();
                var actual = read.GetPixels(); var transform = new RenderingTransform(settings);
                double maximum = 0;
                for (int i = 0; i < inputs.Count; i++)
                {
                    var expected = transform.Pixel(inputs[i].r, inputs[i].g, inputs[i].b);
                    var output = linear ? actual[i].gamma : actual[i];
                    double delta = Math.Max(Math.Abs(output.r - expected.R), Math.Max(Math.Abs(output.g - expected.G), Math.Abs(output.b - expected.B)));
                    if (!double.IsFinite(delta)) delta = double.PositiveInfinity;
                    maximum = Math.Max(maximum, delta);
                }
                double tolerance = name is "identity" or "rgb-one" ? .005 : .06;
                results.Add(new { name, passed = maximum < tolerance, maximumError = maximum });
            }
            return new { passed = results.All(r => System.Text.Json.JsonSerializer.SerializeToElement(r).GetProperty("passed").GetBoolean()), samples = inputs.Count, checks = results, shader = material.shader.name, colorSpace = QualitySettings.activeColorSpace.ToString() };
        }
        finally
        {
            RenderTexture.active = previous;
            if (source != null) UnityEngine.Object.Destroy(source);
            if (read != null) UnityEngine.Object.Destroy(read);
            if (testLut != null) UnityEngine.Object.Destroy(testLut);
            if (material != null) UnityEngine.Object.Destroy(material);
            if (target != null) { target.Release(); UnityEngine.Object.Destroy(target); }
        }
    }

    internal static void Draw(Rect rect)
    {
        float w = rect.width - 24;
        int columns = w >= 660 ? 2 : 1;
        float card = (w - (columns - 1) * 12) / columns;
        string problem = !Settings().Valid ? "伽马值和色温须大于零，白场须大于黑场。" : fillStrength.Value < 0 ? "补光强度须大于或等于零。" : error;
        float start = problem.Length > 0 ? 120 : 88;
        float height = start + MathF.Ceiling(parameters.Count / (float)columns) * 104;
        scroll = GUI.BeginScrollView(rect, scroll, new Rect(0, 0, w, height));
        try
        {
            float third = (w - 16) / 3;
            if (InterfaceMenu.Button(new Rect(0, 0, third, 34), enabled.Value ? "颜色调整 · 开启" : "颜色调整 · 关闭", enabled.Value)) enabled.Value = !enabled.Value;
            if (InterfaceMenu.Button(new Rect(third + 8, 0, third, 34), invert.Value ? "颜色反转 · 开启" : "颜色反转 · 关闭", invert.Value)) invert.Value = !invert.Value;
            if (InterfaceMenu.Button(new Rect(2 * (third + 8), 0, third, 34), "恢复渲染默认值"))
            {
                enabled.Value = false; invert.Value = false; fill.Value = false;
                foreach (var entry in parameters) { entry.BoxedValue = entry.DefaultValue; InterfaceMenu.ClearDraft(entry); }
                Reset(); error = "";
            }
            if (InterfaceMenu.Button(new Rect(0, 44, w, 32), fill.Value ? "黑暗环境补光 · 开启" : "黑暗环境补光 · 关闭", fill.Value)) fill.Value = !fill.Value;
            if (problem.Length > 0) InterfaceMenu.Paragraph(new Rect(0, 84, w, 28), problem, Color.yellow, 12);
            for (int i = 0; i < parameters.Count; i++) InterfaceMenu.DrawEntry(parameters[i], new Rect(i % columns * (card + 12), start + i / columns * 104, card, 94));
        }
        finally { GUI.EndScrollView(); }
    }
}
