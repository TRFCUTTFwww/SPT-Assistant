namespace LocalSpt5Esp;

internal readonly record struct RenderPixel(double R, double G, double B);

internal sealed record RenderingSettings(
    float Exposure = 0, float Brightness = 0, float Contrast = 1, float Gamma = 1,
    float Temperature = 6500, float Tint = 0, float Saturation = 1, float Vibrance = 0,
    float Hue = 0, float Shadows = 0, float Midtones = 0, float Highlights = 0,
    float BlackPoint = 0, float WhitePoint = 1, float Red = 1, float Green = 1,
    float Blue = 1, float Lift = 0, float Gain = 1, float Sepia = 0, bool Invert = false)
{
    static readonly RenderingSettings neutral = new();
    internal bool Neutral => this == neutral;
    internal bool Valid => Gamma > 0 && Temperature > 0 && WhitePoint > BlackPoint;
}

// CPU color transform shared by the native LUT builder and regression checks.
// The only clipping is the display-referred LUT's actual [0,1] output domain.
internal sealed class RenderingTransform(RenderingSettings settings)
{
    readonly double exposure = Math.Pow(2, settings.Exposure);
    readonly double red = Math.Pow(settings.Temperature / 6500d, -.25) * settings.Red;
    readonly double green = Math.Pow(2, settings.Tint) * settings.Green;
    readonly double blue = Math.Pow(settings.Temperature / 6500d, .25) * settings.Blue;
    readonly double cos = Math.Cos(settings.Hue % 360d * Math.PI / 180);
    readonly double sin = Math.Sin(settings.Hue % 360d * Math.PI / 180) / Math.Sqrt(3);

    static double Clip(double value) => double.IsNaN(value) || value <= 0 ? 0 : value >= 1 ? 1 : value;
    static double Multiply(double value, double factor) => value == 0 ? 0 : value * factor;

    internal RenderPixel Pixel(double r, double g, double b)
    {
        if (!settings.Valid) throw new ArgumentException("Invalid rendering settings");
        r = Multiply(r, exposure); g = Multiply(g, exposure); b = Multiply(b, exposure);
        r *= red; g = Multiply(g, green); b *= blue;
        double y = Clip(.2126 * r + .7152 * g + .0722 * b);
        double tones = settings.Shadows * (1 - y) * (1 - y) +
            settings.Midtones * (4 * y * (1 - y)) + settings.Highlights * y * y;
        double Channel(double value)
        {
            value = (value - settings.BlackPoint) / ((double)settings.WhitePoint - settings.BlackPoint);
            value = (value - .5) * settings.Contrast + .5 + settings.Brightness + tones + settings.Lift;
            value = Multiply(value, settings.Gain);
            return Math.Pow(Clip(value), 1d / settings.Gamma);
        }
        r = Channel(r); g = Channel(g); b = Channel(b);
        double average = (r + g + b) / 3, sum = average * (1 - cos);
        (r, g, b) = (r * cos + (b - g) * sin + sum,
            g * cos + (r - b) * sin + sum, b * cos + (g - r) * sin + sum);
        double luma = .2126 * r + .7152 * g + .0722 * b;
        double chroma = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
        double saturation = settings.Saturation * (1 + settings.Vibrance * (1 - chroma));
        r = luma + (r - luma) * saturation; g = luma + (g - luma) * saturation; b = luma + (b - luma) * saturation;
        if (settings.Sepia != 0)
        {
            double sr = .393 * r + .769 * g + .189 * b, sg = .349 * r + .686 * g + .168 * b, sb = .272 * r + .534 * g + .131 * b;
            r += (sr - r) * settings.Sepia; g += (sg - g) * settings.Sepia; b += (sb - b) * settings.Sepia;
        }
        if (settings.Invert) { r = 1 - r; g = 1 - g; b = 1 - b; }
        return new(Clip(r), Clip(g), Clip(b));
    }
}
