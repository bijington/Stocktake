#if ANDROID || IOS || MACCATALYST
using CommunityToolkit.Maui.Core;
#if ANDROID
using System.Runtime.Versioning;
using Android.Graphics;
#else
using CoreImage;
#endif

#if ANDROID
[SupportedOSPlatform("android31.0")]
#endif
sealed class SaturationPreviewEffect : CameraPreviewEffect
{
    float saturation = 1f;

    public float Saturation
    {
        get => saturation;
        set
        {
            saturation = value;
            InvalidatePreviewEffect();
        }
    }

#if ANDROID
    protected override RenderEffect? CreateRenderEffect()
    {
        using var matrix = new ColorMatrix();
        matrix.SetSaturation(Saturation);
        using var filter = new ColorMatrixColorFilter(matrix);
        return RenderEffect.CreateColorFilterEffect(filter);
    }
#else
    public override CIImage? ApplyPreviewEffect(CIImage frame)
    {
        using var filter = new CIColorControls
        {
            InputImage = frame,
            Saturation = Saturation
        };
        return filter.OutputImage;
    }
#endif
}
#endif
