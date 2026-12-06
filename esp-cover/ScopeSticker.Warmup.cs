using Comfort.Common;
using EFT;
using EFT.CameraControl;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace LocalSpt5Esp;

internal static partial class ScopeSticker
{
    private static readonly bool variantWarmupSupported =
        IL2CPP.il2cpp_resolve_icall("UnityEngine.ShaderVariantCollection::AddVariant_Injected") != IntPtr.Zero;
    private sealed record WarmImage(byte[]? Bytes, string Error);
    private static CancellationTokenSource? warmStop;
    private static Task<WarmImage>? warmRead;
    private static string warmImage = "";
    private static bool warmMask, warmContrast, warmImageDone, warmMaskDone, warmDrawDone, warmEffectsDone;
    private static float warmAfter;
    private static int warmShader;
    private static readonly string[] warmShaders = {
        "UI/Default", "Hidden/Internal-Colored", "Hidden/Grayscale", "Hidden/ColorCorrectionCurves", "UI/Unlit/Detail"
    };

    private static void InitializeWarmup()
    {
        ShutdownWarmup();
        warmImageDone = warmMaskDone = warmDrawDone = warmEffectsDone = false;
        warmMask = warmContrast = false;
        warmShader = 0;
        warmAfter = Time.unscaledTime + 1;
        if (store == null || !enabled.Value) return;
        // Warm only the image most frequently selected by saved optic profiles.
        // Retain the existing single-image cache, rather than loading the library.
        var selected = store.Profiles.Values.Where(p => p.Enabled && p.Opacity > 0 && ScopeStickerStore.ValidImageId(p.Image))
            .GroupBy(p => p.Image).OrderByDescending(p => p.Count()).FirstOrDefault();
        if (selected == null) return;
        warmImage = selected.Key;
        warmMask = selected.Any(p => p.AutoContrast || p.HitFlash || p.ColorMode != 0 && p.ColorUseMask);
        warmContrast = selected.Any(p => p.AutoContrast);
        string imagePath = store.ImagePath(warmImage);
        warmStop = new();
        var token = warmStop.Token;
        warmRead = Task.Run(async () => {
            try {
                if (new FileInfo(imagePath).Length > ScopeStickerStore.MaximumImageBytes) return new WarmImage(null, "图片过大。");
                byte[] bytes = await File.ReadAllBytesAsync(imagePath, token).ConfigureAwait(false);
                if (!ScopeStickerImage.TrySize(bytes, out _, out _, out _)) return new WarmImage(null, "图片尺寸或格式无效。");
                return new WarmImage(bytes, "");
            } catch (OperationCanceledException) { return new WarmImage(null, ""); }
            catch (Exception error) { return new WarmImage(null, error.Message); }
        });
    }

    private static void TickWarmup()
    {
        if (!enabled.Value || Editing || Time.unscaledTime < warmAfter ||
            Singleton<GameWorld>.Instance?.MainPlayer?.ProceduralWeaponAnimation?.IsAiming == true) return;
        // Never move a Unity object onto the file-reading worker. Decode, alpha
        // preparation and individual shader warmups run on separate idle frames.
        if (!warmImageDone && warmRead?.IsCompleted == true) {
            warmImageDone = true;
            var result = warmRead.GetAwaiter().GetResult();
            warmRead = null;
            if (texture == null && result.Bytes != null) LoadImage(warmImage, result.Bytes);
            if (result.Error.Length > 0) Plugin.Self.Log.LogWarning("Scope sticker preload: " + result.Error);
            return;
        }
        if (!warmMaskDone && warmImageDone) {
            warmMaskDone = true;
            if (warmMask && texture != null && loadedImage == warmImage) WhiteMask();
            return;
        }
        if (!warmDrawDone && warmImageDone) {
            warmDrawDone = true;
            if (texture != null) PrepareDrawResources();
            return;
        }
        if (!warmEffectsDone && warmDrawDone) {
            if (!warmContrast || texture == null || loadedImage != warmImage) warmEffectsDone = true;
            else {
                var target = CameraManager.Instance?.OpticCameraManager?.Camera;
                if (target != null && target.pixelWidth > 0 && target.pixelHeight > 0) {
                    warmEffectsDone = true;
                    ContrastResources(target);
                    return;
                }
            }
        }
        if (warmShader >= warmShaders.Length) return;
        string name = warmShaders[warmShader++];
        // Only the small set of overlay shaders, never WarmupAllShaders.
        var shader = Shader.Find(name);
        if (shader == null || !shader.isSupported || !variantWarmupSupported) return;
        var variants = new ShaderVariantCollection { hideFlags = HideFlags.HideAndDontSave };
        try {
            if (variants.AddVariant(shader, PassType.Normal, new Il2CppStringArray(0))) variants.WarmUp();
        } catch (Exception error) {
            Plugin.Self.Log.LogDebug("Scope overlay shader preload " + name + ": " + error.Message);
        } finally { UnityEngine.Object.Destroy(variants); }
    }

    private static void ShutdownWarmup()
    {
        warmStop?.Cancel();
        warmStop?.Dispose();
        warmStop = null; warmRead = null; warmImage = "";
    }
}
