using PainT.Core;
using PainT.Core.Persistence;
using PainT.Core.Raster;

namespace PainT.Core.Tests;

public class CodecTests
{
    private static PixelBuffer Sample()
    {
        var buf = new PixelBuffer(16, 8);
        buf.Fill(new IntRect(0, 0, 8, 8), new Rgba32(255, 0, 0, 255));
        buf.Fill(new IntRect(8, 0, 4, 8), new Rgba32(0, 128, 255, 128));
        return buf;
    }

    private static byte[] BuildPngHeader(int width, int height)
    {
        var bytes = new List<byte> { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        var ihdr = new List<byte>();
        ihdr.AddRange("IHDR"u8.ToArray());
        ihdr.AddRange(BitConverter.GetBytes(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(width)));
        ihdr.AddRange(BitConverter.GetBytes(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(height)));
        ihdr.AddRange([8, 6, 0, 0, 0]);
        bytes.AddRange(BitConverter.GetBytes(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(13)));
        bytes.AddRange(ihdr);
        uint crc = Crc32(ihdr.ToArray());
        bytes.AddRange(BitConverter.GetBytes(System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(crc)));
        return [.. bytes];
    }

    private static uint Crc32(byte[] data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int k = 0; k < 8; k++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
            }
        }

        return ~crc;
    }

    [Fact]
    public void Png_RoundTrip_PreservesPixelsAndAlpha()
    {
        var src = Sample();
        var decoded = ImageCodec.Decode(ImageCodec.EncodePng(src));
        Assert.Equal(16, decoded.Width);
        Assert.Equal(8, decoded.Height);
        Assert.Equal(new Rgba32(255, 0, 0, 255), decoded.GetPixel(2, 2));
        var semi = decoded.GetPixel(9, 3);
        Assert.InRange(semi.A, 127, 129);
        Assert.InRange(semi.B, 250, 255);
        Assert.Equal(0, decoded.GetPixel(14, 3).A);
    }

    [Fact]
    public void Jpeg_Export_IsOpaqueAndDecodes()
    {
        var doc = Document.Create(32, 32, Rgba32.Transparent);
        doc.ActiveLayer!.Pixels.Fill(new IntRect(0, 0, 16, 32), new Rgba32(0, 0, 0, 255));
        var flat = Flattener.Flatten(doc, Rgba32.White);
        var jpeg = ImageCodec.EncodeJpeg(flat, 95);
        var decoded = ImageCodec.Decode(jpeg);
        Assert.Equal(32, decoded.Width);
        Assert.Equal(255, decoded.GetPixel(30, 5).A);
        Assert.InRange(decoded.GetPixel(30, 5).R, 240, 255);
        Assert.InRange(decoded.GetPixel(2, 5).R, 0, 15);
    }

    [Fact]
    public void Flatten_UsesBackgroundForTransparentAreas_AndLayerOpacity()
    {
        var doc = Document.Create(2, 1, Rgba32.Transparent);
        var top = doc.AddLayer("top");
        top.Pixels.SetPixel(0, 0, Rgba32.Black);
        top.Opacity = 0.5;
        var flat = Flattener.Flatten(doc, Rgba32.White);
        Assert.Equal(Rgba32.White, flat.GetPixel(1, 0));
        Assert.InRange(flat.GetPixel(0, 0).R, 127, 128);
        Assert.Equal(255, flat.GetPixel(0, 0).A);

        var transparent = Flattener.Flatten(doc);
        Assert.Equal(0, transparent.GetPixel(1, 0).A);
        Assert.InRange(transparent.GetPixel(0, 0).A, 127, 128);
    }

    [Fact]
    public void Flatten_SkipsHiddenLayers()
    {
        var doc = Document.Create(1, 1, Rgba32.White);
        var top = doc.AddLayer("top");
        top.Pixels.SetPixel(0, 0, Rgba32.Black);
        top.Visible = false;
        Assert.Equal(Rgba32.White, Flattener.Flatten(doc).GetPixel(0, 0));
    }

    [Fact]
    public void Decode_Garbage_ThrowsImageFormatException()
    {
        Assert.Throws<ImageFormatException>(() => ImageCodec.Decode([1, 2, 3, 4, 5, 6, 7, 8, 9, 10]));
        Assert.Throws<ImageFormatException>(() => ImageCodec.Decode([]));
    }

    [Fact]
    public void Decode_TruncatedPng_Throws()
    {
        var png = ImageCodec.EncodePng(Sample());
        var truncated = png.Take(png.Length / 2).ToArray();
        Assert.ThrowsAny<Exception>(() => ImageCodec.Decode(truncated));
    }

    [Fact]
    public void Decode_OversizedDimensions_AreRejectedBeforeAllocation()
    {
        var header = BuildPngHeader(100000, 100000);
        Assert.Throws<LimitExceededException>(() => ImageCodec.Decode(header));
    }

    [Fact]
    public void ImageHeader_ReadsPngAndJpegDimensions()
    {
        var png = ImageCodec.EncodePng(Sample());
        Assert.True(ImageHeader.TryReadDimensions(png, out int w, out int h));
        Assert.Equal((16, 8), (w, h));

        var jpeg = ImageCodec.EncodeJpeg(Flattener.Flatten(Document.Create(40, 30, Rgba32.White)));
        Assert.True(ImageHeader.TryReadDimensions(jpeg, out w, out h));
        Assert.Equal((40, 30), (w, h));

        Assert.False(ImageHeader.TryReadDimensions([1, 2, 3], out _, out _));
    }

    [Fact]
    public void FormatFromExtension_Works()
    {
        Assert.Equal(ImageFileFormat.Png, ImageCodec.FormatFromExtension("a.PNG"));
        Assert.Equal(ImageFileFormat.Jpeg, ImageCodec.FormatFromExtension("a.jpeg"));
        Assert.Equal(ImageFileFormat.Jpeg, ImageCodec.FormatFromExtension("a.jpg"));
        Assert.Null(ImageCodec.FormatFromExtension("a.gif"));
    }
}
