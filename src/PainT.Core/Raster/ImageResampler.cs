using PainT.Core.Persistence;

namespace PainT.Core.Raster;

public enum ImageResamplingMode
{
    NearestNeighbour,
    Bilinear,
    Bicubic,
}

public static class ImageResizer
{
    public static PixelBuffer Resize(PixelBuffer source, int width, int height, ImageResamplingMode mode)
    {
        ArgumentNullException.ThrowIfNull(source);
        Limits.ValidateDimensions(width, height);
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown image resampling mode.");
        }

        var result = new PixelBuffer(width, height);
        for (int y = 0; y < height; y++)
        {
            double sourceY = ((y + 0.5) * source.Height / height) - 0.5;
            for (int x = 0; x < width; x++)
            {
                double sourceX = ((x + 0.5) * source.Width / width) - 0.5;
                Rgba32 color = mode switch
                {
                    ImageResamplingMode.NearestNeighbour => Nearest(source, sourceX, sourceY),
                    ImageResamplingMode.Bilinear => Bilinear(source, sourceX, sourceY),
                    ImageResamplingMode.Bicubic => Bicubic(source, sourceX, sourceY),
                    _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown image resampling mode."),
                };
                result.SetPixel(x, y, color);
            }
        }

        return result;
    }

    private static Rgba32 Nearest(PixelBuffer source, double x, double y)
    {
        int sx = Math.Clamp((int)Math.Floor(x + 0.5), 0, source.Width - 1);
        int sy = Math.Clamp((int)Math.Floor(y + 0.5), 0, source.Height - 1);
        return source.GetPixel(sx, sy);
    }

    private static Rgba32 Bilinear(PixelBuffer source, double x, double y)
    {
        int x0 = (int)Math.Floor(x);
        int y0 = (int)Math.Floor(y);
        double fx = x - x0;
        double fy = y - y0;
        var accumulator = new SampleAccumulator();
        accumulator.Add(source, x0, y0, (1 - fx) * (1 - fy));
        accumulator.Add(source, x0 + 1, y0, fx * (1 - fy));
        accumulator.Add(source, x0, y0 + 1, (1 - fx) * fy);
        accumulator.Add(source, x0 + 1, y0 + 1, fx * fy);
        return accumulator.ToColor();
    }

    private static Rgba32 Bicubic(PixelBuffer source, double x, double y)
    {
        int x0 = (int)Math.Floor(x);
        int y0 = (int)Math.Floor(y);
        var accumulator = new SampleAccumulator();
        for (int sy = y0 - 1; sy <= y0 + 2; sy++)
        {
            double wy = CubicWeight(y - sy);
            for (int sx = x0 - 1; sx <= x0 + 2; sx++)
            {
                accumulator.Add(source, sx, sy, CubicWeight(x - sx) * wy);
            }
        }

        return accumulator.ToColor();
    }

    private struct SampleAccumulator
    {
        private double _weightSum;
        private double _alphaSum;
        private double _redPremultiplied;
        private double _greenPremultiplied;
        private double _bluePremultiplied;

        public void Add(PixelBuffer source, int x, int y, double weight)
        {
            var sample = source.GetPixel(Math.Clamp(x, 0, source.Width - 1), Math.Clamp(y, 0, source.Height - 1));
            _weightSum += weight;
            _alphaSum += sample.A * weight;
            _redPremultiplied += sample.R * sample.A * weight / 255.0;
            _greenPremultiplied += sample.G * sample.A * weight / 255.0;
            _bluePremultiplied += sample.B * sample.A * weight / 255.0;
        }

        public Rgba32 ToColor()
        {
            if (Math.Abs(_weightSum) < 1e-12)
            {
                return Rgba32.Transparent;
            }

            double alpha = _alphaSum / _weightSum;
            byte outputAlpha = (byte)Math.Clamp((int)Math.Round(alpha), 0, 255);
            if (alpha <= 0 || outputAlpha == 0)
            {
                return Rgba32.Transparent;
            }

            double premultipliedAlpha = alpha / 255.0;
            return new Rgba32(
                ToChannel(_redPremultiplied, _weightSum, premultipliedAlpha),
                ToChannel(_greenPremultiplied, _weightSum, premultipliedAlpha),
                ToChannel(_bluePremultiplied, _weightSum, premultipliedAlpha),
                outputAlpha);
        }

        private static byte ToChannel(double value, double weightSum, double premultipliedAlpha) =>
            (byte)Math.Clamp((int)Math.Round((value / weightSum) / premultipliedAlpha), 0, 255);
    }

    private static double CubicWeight(double distance)
    {
        const double a = -0.5;
        double x = Math.Abs(distance);
        if (x < 1)
        {
            return ((a + 2) * x * x * x) - ((a + 3) * x * x) + 1;
        }

        if (x < 2)
        {
            return (a * x * x * x) - (5 * a * x * x) + (8 * a * x) - (4 * a);
        }

        return 0;
    }
}