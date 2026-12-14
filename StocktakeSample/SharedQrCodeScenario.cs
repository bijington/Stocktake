using CommunityToolkit.Maui.Core;
using ZXing;

namespace StocktakeSample;

class SharedQrCodeScenario(Action<string> reportCode, Action<Action> dispatch) : FrameAnalysisCameraScenario
{
    ScanSession? activeSession;

    protected override void OnAttached()
    {
        Volatile.Write(ref activeSession, new ScanSession());
    }

    protected override void OnDetached()
    {
        Volatile.Write(ref activeSession, null);
    }

    public override void AnalyzeFrame(CameraFrame frame)
    {
        var session = Volatile.Read(ref activeSession);
        if (session is null)
            return;

        var pixelCount = checked(frame.Width * frame.Height);
        if (session.Pixels.Length != pixelCount)
            session.Pixels = new byte[pixelCount];

        frame.CopyPixelsTo(session.Pixels, CameraFrameFormat.Gray8);
        var source = new PlanarYUVLuminanceSource(
            session.Pixels, frame.Width, frame.Height,
            0, 0, frame.Width, frame.Height, false);

        var code = session.Decoder.Decode(source)?.Text;
        if (code is null || code == session.LastCode)
            return;

        session.LastCode = code;
        dispatch(() =>
        {
            if (ReferenceEquals(session, Volatile.Read(ref activeSession)))
                reportCode(code);
        });
    }

    sealed class ScanSession
    {
        public byte[] Pixels { get; set; } = [];
        public string? LastCode { get; set; }

        public BarcodeReaderGeneric Decoder { get; } = new()
        {
            Options = new ZXing.Common.DecodingOptions
            {
                PossibleFormats = [BarcodeFormat.QR_CODE]
            }
        };
    }
}
