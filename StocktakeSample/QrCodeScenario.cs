#if IOS || MACCATALYST
using AVFoundation;
using CommunityToolkit.Maui.Core;
using CoreFoundation;

sealed class QrCodeScenario(Action<string> onCode) : PlatformCameraScenario
{
    AVCaptureMetadataOutput? output;
    QrCodeDelegate? receiver;

    protected override AVCaptureOutput CreateCaptureOutput(PlatformCameraSession session)
    {
        output = new AVCaptureMetadataOutput();
        return output;
    }

    protected override void OnAttached()
    {
        if (output is not { } metadataOutput)
            return;

        if ((metadataOutput.AvailableMetadataObjectTypes & AVMetadataObjectType.QRCode) == 0)
            throw new InvalidOperationException("This camera cannot read QR codes.");

        receiver = new QrCodeDelegate(onCode);
        metadataOutput.SetDelegate(receiver, DispatchQueue.MainQueue);
        metadataOutput.MetadataObjectTypes = AVMetadataObjectType.QRCode;
    }

    protected override void OnDetached()
    {
        output?.SetDelegate(null, null);
        output?.Dispose();
        output = null;

        receiver?.Dispose();
        receiver = null;
    }

    sealed class QrCodeDelegate(Action<string> reportCode)
        : AVCaptureMetadataOutputObjectsDelegate
    {
        string? lastCode;

        public override void DidOutputMetadataObjects(
            AVCaptureMetadataOutput captureOutput,
            AVMetadataObject[] metadataObjects,
            AVCaptureConnection connection)
        {
            foreach (var item in metadataObjects)
            {
                if (item is AVMetadataMachineReadableCodeObject { StringValue: { } code })
                {
                    if (code != lastCode)
                    {
                        lastCode = code;
                        reportCode(code);
                    }

                    return;
                }
            }
        }
    }
}
#endif
