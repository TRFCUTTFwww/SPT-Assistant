using System;
namespace LocalSpt5Esp;

internal static class UiScaleRules
{
    // Scene projections stay in physical pixels until entering the GUI scope.
    internal static float Logical(float physical,float scale) => physical / SafeScale(scale);
    internal static float Physical(float logical,float scale) => logical * SafeScale(scale);
    static float SafeScale(float scale) => float.IsFinite(scale) && scale > 0 ? scale : 1;
    internal static float Resolve(int width, int height, bool automatic, float percent)
    {
        if (width <= 0 || height <= 0) return 1;
        float requested = automatic ? Math.Max(1, Math.Min(width / 1920f, height / 1080f))
            : float.IsFinite(percent) ? Math.Clamp(percent / 100, .75f, 2.5f) : 1;
        float fit = Math.Max(.5f, Math.Min(width / 960f, height / 640f));
        return Math.Clamp(requested, .5f, Math.Min(3, fit));
    }
}
