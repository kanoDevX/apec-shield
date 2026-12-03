namespace ApecShield.Infrastructure.Files;

internal sealed record ReencodedImage(byte[] Content, ImageFormat Format, int Width, int Height);
