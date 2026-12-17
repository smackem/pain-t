using PainT.Core.History;
using PainT.Core.Persistence;

namespace PainT.Core.Raster;

public static class FilterOps
{
    public const int MaximumIntensityPercent = 100;
    public const int MaximumRadius = 10;

    public static void Apply(Document document, LayerTransaction transaction, FilterKind filter, int parameter = 0)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(transaction);
        ValidateParameter(filter, parameter);

        var pixels = transaction.Layer.Pixels;
        var bounds = document.Selection.Bounds.Intersect(pixels.Bounds);
        if (bounds.IsEmpty)
        {
            return;
        }

        if (filter == FilterKind.GaussianBlur)
        {
            ApplyFiltered(document, transaction, bounds, GaussianBlur(document, pixels, bounds, parameter));
            return;
        }

        if (filter == FilterKind.MedianBlur)
        {
            ApplyFiltered(document, transaction, bounds, MedianBlur(document, pixels, bounds, parameter));
            return;
        }

        transaction.Touch(bounds);
        for (int y = bounds.Y; y < bounds.Bottom; y++)
        {
            for (int x = bounds.X; x < bounds.Right; x++)
            {
                byte coverage = document.Selection.Coverage(x, y);
                if (coverage == 0)
                {
                    continue;
                }

                var original = transaction.Original(x, y);
                var filtered = ApplyColorFilter(original, filter, parameter);
                pixels.SetPixel(x, y, coverage == 255 ? filtered : Mix(original, filtered, coverage));
            }
        }

        document.Invalidate(bounds);
    }

    private static void ApplyFiltered(Document document, LayerTransaction transaction, IntRect bounds, PixelBuffer filtered)
    {
        var pixels = transaction.Layer.Pixels;
        transaction.Touch(bounds);
        for (int y = bounds.Y; y < bounds.Bottom; y++)
        {
            for (int x = bounds.X; x < bounds.Right; x++)
            {
                byte coverage = document.Selection.Coverage(x, y);
                if (coverage == 0)
                {
                    continue;
                }

                var original = transaction.Original(x, y);
                var result = filtered.GetPixel(x - bounds.X, y - bounds.Y);
                pixels.SetPixel(x, y, coverage == 255 ? result : Mix(original, result, coverage));
            }
        }

        document.Invalidate(bounds);
    }

    private static Rgba32 ApplyColorFilter(Rgba32 color, FilterKind filter, int amount) => filter switch
    {
        FilterKind.InvertColors => new Rgba32((byte)(255 - color.R), (byte)(255 - color.G), (byte)(255 - color.B), color.A),
        FilterKind.BlackAndWhite => Grayscale(color),
        FilterKind.Brighten => new Rgba32(Brighten(color.R, amount), Brighten(color.G, amount), Brighten(color.B, amount), color.A),
        FilterKind.Darken => new Rgba32(Darken(color.R, amount), Darken(color.G, amount), Darken(color.B, amount), color.A),
        _ => throw new ArgumentOutOfRangeException(nameof(filter), filter, "The selected filter is not a colour-only filter."),
    };

    private static Rgba32 Grayscale(Rgba32 color)
    {
        byte luminance = (byte)Math.Clamp((int)Math.Round((0.299 * color.R) + (0.587 * color.G) + (0.114 * color.B)), 0, 255);
        return new Rgba32(luminance, luminance, luminance, color.A);
    }

    private static byte Brighten(byte channel, int amount) =>
        (byte)Math.Clamp((int)Math.Round(channel + ((255 - channel) * amount / 100.0)), 0, 255);

    private static byte Darken(byte channel, int amount) =>
        (byte)Math.Clamp((int)Math.Round(channel * (100 - amount) / 100.0), 0, 255);

    private static PixelBuffer GaussianBlur(Document document, PixelBuffer pixels, IntRect bounds, int radius)
    {
        var kernel = CreateGaussianKernel(radius);
        int firstY = Math.Max(0, bounds.Y - radius);
        int lastY = Math.Min(pixels.Height, bounds.Bottom + radius);
        long temporaryBytes = checked((long)bounds.Width * ((lastY - firstY) + bounds.Height) * 4);
        ValidateTemporaryMemory(document, temporaryBytes);
        var horizontal = new PixelBuffer(bounds.Width, lastY - firstY);
        for (int y = firstY; y < lastY; y++)
        {
            for (int x = bounds.X; x < bounds.Right; x++)
            {
                horizontal.SetPixel(x - bounds.X, y - firstY, ConvolveHorizontal(pixels, x, y, kernel));
            }
        }

        var filtered = new PixelBuffer(bounds.Width, bounds.Height);
        for (int y = bounds.Y; y < bounds.Bottom; y++)
        {
            for (int x = bounds.X; x < bounds.Right; x++)
            {
                filtered.SetPixel(x - bounds.X, y - bounds.Y, ConvolveVertical(horizontal, x - bounds.X, y, firstY, pixels.Height, kernel));
            }
        }

        return filtered;
    }

    private static double[] CreateGaussianKernel(int radius)
    {
        double sigma = Math.Max(0.5, radius / 2.0);
        var kernel = new double[(radius * 2) + 1];
        double sum = 0;
        for (int offset = -radius; offset <= radius; offset++)
        {
            double weight = Math.Exp(-(offset * offset) / (2 * sigma * sigma));
            kernel[offset + radius] = weight;
            sum += weight;
        }

        for (int i = 0; i < kernel.Length; i++)
        {
            kernel[i] /= sum;
        }

        return kernel;
    }

    private static Rgba32 ConvolveHorizontal(PixelBuffer pixels, int x, int y, double[] kernel)
    {
        int radius = kernel.Length / 2;
        var accumulator = new WeightedAccumulator();
        for (int offset = -radius; offset <= radius; offset++)
        {
            var sample = pixels.GetPixel(Math.Clamp(x + offset, 0, pixels.Width - 1), y);
            accumulator.Add(sample, kernel[offset + radius]);
        }

        return accumulator.ToColor();
    }

    private static Rgba32 ConvolveVertical(
        PixelBuffer horizontal,
        int x,
        int y,
        int firstY,
        int sourceHeight,
        double[] kernel)
    {
        int radius = kernel.Length / 2;
        var accumulator = new WeightedAccumulator();
        for (int offset = -radius; offset <= radius; offset++)
        {
            int sampleY = Math.Clamp(y + offset, 0, sourceHeight - 1);
            var sample = horizontal.GetPixel(x, sampleY - firstY);
            accumulator.Add(sample, kernel[offset + radius]);
        }

        return accumulator.ToColor();
    }

    private static PixelBuffer MedianBlur(Document document, PixelBuffer pixels, IntRect bounds, int radius)
    {
        int side = (radius * 2) + 1;
        int sampleCount = side * side;
        int middle = sampleCount / 2;
        long temporaryBytes = checked(((long)bounds.Width * bounds.Height * 4) + ((long)sampleCount * 13));
        ValidateTemporaryMemory(document, temporaryBytes);
        var alpha = new byte[sampleCount];
        var red = new int[sampleCount];
        var green = new int[sampleCount];
        var blue = new int[sampleCount];
        var filtered = new PixelBuffer(bounds.Width, bounds.Height);

        for (int y = bounds.Y; y < bounds.Bottom; y++)
        {
            for (int x = bounds.X; x < bounds.Right; x++)
            {
                if (document.Selection.Coverage(x, y) == 0)
                {
                    continue;
                }

                int index = 0;
                for (int sampleY = y - radius; sampleY <= y + radius; sampleY++)
                {
                    for (int sampleX = x - radius; sampleX <= x + radius; sampleX++)
                    {
                        var sample = pixels.GetPixel(
                            Math.Clamp(sampleX, 0, pixels.Width - 1),
                            Math.Clamp(sampleY, 0, pixels.Height - 1));
                        alpha[index] = sample.A;
                        red[index] = sample.R * sample.A;
                        green[index] = sample.G * sample.A;
                        blue[index] = sample.B * sample.A;
                        index++;
                    }
                }

                Array.Sort(alpha);
                Array.Sort(red);
                Array.Sort(green);
                Array.Sort(blue);
                byte medianAlpha = alpha[middle];
                if (medianAlpha == 0)
                {
                    filtered.SetPixel(x - bounds.X, y - bounds.Y, Rgba32.Transparent);
                    continue;
                }

                byte Channel(int[] values) => (byte)Math.Clamp((int)Math.Round(values[middle] / (double)medianAlpha), 0, 255);
                filtered.SetPixel(x - bounds.X, y - bounds.Y, new Rgba32(
                    Channel(red), Channel(green), Channel(blue), medianAlpha));
            }
        }

        return filtered;
    }

    private static Rgba32 Mix(Rgba32 original, Rgba32 filtered, byte coverage)
    {
        double amount = coverage / 255.0;
        double alpha = (original.A * (1 - amount)) + (filtered.A * amount);
        byte resultAlpha = (byte)Math.Clamp((int)Math.Round(alpha), 0, 255);
        if (alpha <= 0 || resultAlpha == 0)
        {
            return Rgba32.Transparent;
        }

        double premultipliedAlpha = alpha / 255.0;
        byte Channel(byte source, byte result) => (byte)Math.Clamp((int)Math.Round(
            (((source * original.A / 255.0) * (1 - amount)) + ((result * filtered.A / 255.0) * amount)) / premultipliedAlpha), 0, 255);
        return new Rgba32(
            Channel(original.R, filtered.R),
            Channel(original.G, filtered.G),
            Channel(original.B, filtered.B),
            resultAlpha);
    }

    private static void ValidateParameter(FilterKind filter, int parameter)
    {
        if (!Enum.IsDefined(filter))
        {
            throw new ArgumentOutOfRangeException(nameof(filter), filter, "Unknown filter.");
        }

        int minimum = filter switch
        {
            FilterKind.Brighten or FilterKind.Darken => 1,
            FilterKind.GaussianBlur or FilterKind.MedianBlur => 1,
            _ => 0,
        };
        int maximum = filter switch
        {
            FilterKind.Brighten or FilterKind.Darken => MaximumIntensityPercent,
            FilterKind.GaussianBlur or FilterKind.MedianBlur => MaximumRadius,
            _ => 0,
        };
        if (parameter < minimum || parameter > maximum)
        {
            throw new ArgumentOutOfRangeException(nameof(parameter), parameter, $"The parameter for {filter} must be between {minimum} and {maximum}.");
        }
    }

    private static void ValidateTemporaryMemory(Document document, long temporaryBytes)
    {
        long documentBytes = document.Layers.Sum(layer => (long)layer.Pixels.Data.LongLength);
        Limits.ValidateDocumentBytes(checked(documentBytes + temporaryBytes), document.MemoryLimitBytes);
    }

    private struct WeightedAccumulator
    {
        private double _weightSum;
        private double _alpha;
        private double _red;
        private double _green;
        private double _blue;

        public void Add(Rgba32 color, double weight)
        {
            _weightSum += weight;
            _alpha += color.A * weight;
            _red += color.R * color.A * weight / 255.0;
            _green += color.G * color.A * weight / 255.0;
            _blue += color.B * color.A * weight / 255.0;
        }

        public Rgba32 ToColor()
        {
            if (_weightSum <= 0)
            {
                return Rgba32.Transparent;
            }

            double alpha = _alpha / _weightSum;
            byte resultAlpha = (byte)Math.Clamp((int)Math.Round(alpha), 0, 255);
            if (alpha <= 0 || resultAlpha == 0)
            {
                return Rgba32.Transparent;
            }

            double premultipliedAlpha = alpha / 255.0;
            return new Rgba32(
                Channel(_red, _weightSum, premultipliedAlpha),
                Channel(_green, _weightSum, premultipliedAlpha),
                Channel(_blue, _weightSum, premultipliedAlpha),
                resultAlpha);
        }

        private static byte Channel(double value, double weightSum, double premultipliedAlpha) =>
            (byte)Math.Clamp((int)Math.Round((value / weightSum) / premultipliedAlpha), 0, 255);
    }
}