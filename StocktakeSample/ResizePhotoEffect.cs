using CommunityToolkit.Maui.Core;
using SkiaSharp;

sealed class ResizePhotoEffect(int maximumSide) : CameraPhotoEffect
{
    public override async ValueTask<Stream> ApplyPhotoEffect(
        CameraPhoto photo, CancellationToken token = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumSide);

        using var input = new MemoryStream();
        await photo.Stream.CopyToAsync(input, token);

        using var data = SKData.CreateCopy(input.ToArray());
        using var codec = SKCodec.Create(data)
            ?? throw new InvalidDataException("Unable to read the captured JPEG.");

        var info = codec.Info;
        var longestSide = Math.Max(info.Width, info.Height);
        if (longestSide <= maximumSide || codec.EncodedOrigin != SKEncodedOrigin.TopLeft)
        {
            return new MemoryStream(input.ToArray(), writable: false);
        }

        token.ThrowIfCancellationRequested();
        using var bitmap = SKBitmap.Decode(codec)
            ?? throw new InvalidDataException("Unable to decode the captured JPEG.");

        var scale = (double)maximumSide / longestSide;
        var size = new SKSizeI(
            Math.Max(1, (int)Math.Round(info.Width * scale)),
            Math.Max(1, (int)Math.Round(info.Height * scale)));

        using var resized = bitmap.Resize(size, new SKSamplingOptions(SKFilterMode.Linear))
            ?? throw new InvalidOperationException("Unable to resize the captured JPEG.");
        using var jpeg = resized.Encode(SKEncodedImageFormat.Jpeg, 85)
            ?? throw new InvalidOperationException("Unable to encode the resized JPEG.");

        token.ThrowIfCancellationRequested();
        return new MemoryStream(jpeg.ToArray(), writable: false);
    }
}
