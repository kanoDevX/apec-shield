using System.Buffers.Binary;
using System.IO.Compression;
using ApecShield.Infrastructure.Files;
using SkiaSharp;

namespace ApecShield.UnitTests.Content;

public sealed class ImageReencoderTests
{
    [Fact]
    public void Png_IsReencoded()
    {
        var png = Encode(SKEncodedImageFormat.Png, 32, 16);

        var result = ImageReencoder.Reencode(png, ImageFormat.Png);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Width.ShouldBe(32);
        result.Value.Height.ShouldBe(16);
        FileSignatures.DetectImage(result.Value.Content).ShouldBe(ImageFormat.Png);
    }

    [Fact]
    public void ExecutableRenamedToPng_IsNotDetectedAsImage() =>
        FileSignatures.DetectImage([0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00]).ShouldBeNull();

    [Fact]
    public void JpegContentWithPngExtension_IsRejected()
    {
        var jpeg = Encode(SKEncodedImageFormat.Jpeg, 8, 8);
        var detected = FileSignatures.DetectImage(jpeg);

        detected.ShouldBe(ImageFormat.Jpeg);
        FileSignatures.ExtensionMatches(detected!.Value, ".png").ShouldBeFalse();
    }

    [Fact]
    public void DecompressionBomb_IsRefusedBeforeDecoding()
    {
        var bomb = PngHeaderOnly(width: 50_000, height: 50_000);

        var result = ImageReencoder.Reencode(bomb, ImageFormat.Png);

        result.IsSuccess.ShouldBeFalse();
        result.Error.Code.ShouldBeOneOf("IMAGE_TOO_LARGE", "FILE_TYPE_NOT_ALLOWED");
    }

    private static byte[] Encode(SKEncodedImageFormat format, int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.CornflowerBlue);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }

    /// <summary>A valid PNG whose header claims a huge canvas, with one tiny compressed row.</summary>
    private static byte[] PngHeaderOnly(int width, int height)
    {
        using var output = new MemoryStream();
        output.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), height);
        ihdr[8] = 8; // bit depth
        ihdr[9] = 2; // truecolor
        WriteChunk(output, "IHDR", ihdr);

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            zlib.Write(new byte[1 + (width * 3)]);
        }

        WriteChunk(output, "IDAT", compressed.ToArray());
        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    private static void WriteChunk(Stream output, string type, byte[] data)
    {
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        output.Write(length);
        var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        output.Write(typeBytes);
        output.Write(data);
        Span<byte> crc = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, Crc32([.. typeBytes, .. data]));
        output.Write(crc);
    }

    private static uint Crc32(byte[] bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var k = 0; k < 8; k++)
            {
                crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
            }
        }

        return ~crc;
    }
}
