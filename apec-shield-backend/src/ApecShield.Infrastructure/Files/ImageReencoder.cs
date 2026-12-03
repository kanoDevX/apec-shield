using ApecShield.Application.Common.Results;
using SkiaSharp;

namespace ApecShield.Infrastructure.Files;

/// <summary>
/// Decodes and re-encodes images with SkiaSharp: metadata (EXIF, GPS) is dropped, the orientation
/// is applied, dimensions are capped and decompression bombs are refused before decoding pixels.
/// </summary>
internal static class ImageReencoder
{
    public const int MaxDimension = 4096;
    public const long MaxPixels = 4096L * 4096L;
    private const int JpegQuality = 90;
    private const int WebpQuality = 90;

    public static Result<ReencodedImage> Reencode(byte[] content, ImageFormat expected)
    {
        ArgumentNullException.ThrowIfNull(content);
        using var data = SKData.CreateCopy(content);
        using var codec = SKCodec.Create(data);
        if (codec is null || !Matches(codec.EncodedFormat, expected) || codec.FrameCount > 1)
        {
            return Error.Validation("FILE_TYPE_NOT_ALLOWED"); // undecodable, disguised or animated
        }

        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0 || info.Width > MaxDimension || info.Height > MaxDimension
            || (long)info.Width * info.Height > MaxPixels)
        {
            return Error.Validation("IMAGE_TOO_LARGE", detail: $"At most {MaxDimension}×{MaxDimension} pixels.");
        }

        using var decoded = new SKBitmap(new SKImageInfo(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        var status = codec.GetPixels(decoded.Info, decoded.GetPixels());
        if (status is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            return Error.Validation("FILE_TYPE_NOT_ALLOWED");
        }

        using var rotated = Rotate(decoded, codec.EncodedOrigin);
        var oriented = rotated ?? decoded;
        using var image = SKImage.FromBitmap(oriented);
        using var encoded = image.Encode(ToSkia(expected), expected == ImageFormat.Webp ? WebpQuality : JpegQuality);
        if (encoded is null)
        {
            return Error.Validation("FILE_TYPE_NOT_ALLOWED");
        }

        return new ReencodedImage(encoded.ToArray(), expected, oriented.Width, oriented.Height);
    }

    private static bool Matches(SKEncodedImageFormat actual, ImageFormat expected) => (actual, expected) switch
    {
        (SKEncodedImageFormat.Png, ImageFormat.Png) => true,
        (SKEncodedImageFormat.Jpeg, ImageFormat.Jpeg) => true,
        (SKEncodedImageFormat.Webp, ImageFormat.Webp) => true,
        _ => false,
    };

    private static SKEncodedImageFormat ToSkia(ImageFormat format) => format switch
    {
        ImageFormat.Png => SKEncodedImageFormat.Png,
        ImageFormat.Jpeg => SKEncodedImageFormat.Jpeg,
        _ => SKEncodedImageFormat.Webp,
    };

    /// <summary>Returns a rotated copy for the EXIF orientation (or <c>null</c> when upright) — re-encoding drops EXIF, so the rotation must be applied to the pixels.</summary>
    private static SKBitmap? Rotate(SKBitmap source, SKEncodedOrigin origin)
    {
        var degrees = origin switch
        {
            SKEncodedOrigin.BottomRight => 180,
            SKEncodedOrigin.RightTop => 90,
            SKEncodedOrigin.LeftBottom => 270,
            _ => 0,
        };

        if (degrees == 0)
        {
            return null;
        }

        var swap = degrees is 90 or 270;
        var rotated = new SKBitmap(swap ? source.Height : source.Width, swap ? source.Width : source.Height,
            source.ColorType, source.AlphaType);
        using var canvas = new SKCanvas(rotated);
        canvas.Translate(rotated.Width / 2f, rotated.Height / 2f);
        canvas.RotateDegrees(degrees);
        canvas.Translate(-source.Width / 2f, -source.Height / 2f);
        using var sourceImage = SKImage.FromBitmap(source);
        canvas.DrawImage(sourceImage, 0, 0, new SKSamplingOptions(SKFilterMode.Linear));
        return rotated;
    }
}
