using CommunityToolkit.Maui.Core;
using Xunit;
using ZXing;
using ZXing.QrCode;

namespace StocktakeSample.Tests;

public sealed class SharedQrCodeScenarioTests
{
    [Theory]
    [InlineData("BIN-101")]
    [InlineData("TAPE-204")]
    [InlineData("GLOVE-310")]
    public void ReportsStockLabelFromPaddedGrayscaleFrame(string sku)
    {
        var reported = new List<string>();
        var scenario = new TestScenario(reported.Add, callback => callback());
        scenario.Attach();

        scenario.AnalyzeFrame(CreateQrFrame(sku));

        Assert.Equal([sku], reported);
    }

    [Fact]
    public void IgnoresBlankFramesAndConsecutiveDuplicates()
    {
        var reported = new List<string>();
        var scenario = new TestScenario(reported.Add, callback => callback());
        var bin = CreateQrFrame("BIN-101");
        var tape = CreateQrFrame("TAPE-204");
        var blank = new CameraFrame(new byte[32 * 32], 32, 32, CameraFrameFormat.Gray8, 32);
        scenario.Attach();

        scenario.AnalyzeFrame(blank);
        scenario.AnalyzeFrame(bin);
        scenario.AnalyzeFrame(bin);
        scenario.AnalyzeFrame(tape);
        scenario.AnalyzeFrame(bin);

        Assert.Equal(["BIN-101", "TAPE-204", "BIN-101"], reported);
    }

    [Fact]
    public void DropsQueuedResultsFromStoppedSessionAndAllowsSameCodeAfterRestart()
    {
        var reported = new List<string>();
        var callbacks = new Queue<Action>();
        var scenario = new TestScenario(reported.Add, callbacks.Enqueue);
        var frame = CreateQrFrame("BIN-101");
        scenario.AnalyzeFrame(frame);
        Assert.Empty(callbacks);

        scenario.Attach();
        scenario.AnalyzeFrame(frame);
        var previousSessionResult = Assert.Single(callbacks);
        callbacks.Clear();

        scenario.Detach();
        scenario.AnalyzeFrame(frame);
        Assert.Empty(callbacks);

        scenario.Attach();
        previousSessionResult();
        Assert.Empty(reported);

        scenario.AnalyzeFrame(frame);
        Assert.Single(callbacks)();
        Assert.Equal(["BIN-101"], reported);
    }

    static CameraFrame CreateQrFrame(string sku)
    {
        var matrix = new QRCodeWriter().encode(sku, BarcodeFormat.QR_CODE, 120, 120);
        var stride = matrix.Width + 8;
        var pixels = new byte[stride * matrix.Height];
        for (var y = 0; y < matrix.Height; y++)
        {
            for (var x = 0; x < matrix.Width; x++)
                pixels[y * stride + x] = matrix[x, y] ? (byte)0 : (byte)255;
        }

        return new CameraFrame(pixels, matrix.Width, matrix.Height, CameraFrameFormat.Gray8, stride);
    }

    sealed class TestScenario(Action<string> report, Action<Action> dispatch)
        : SharedQrCodeScenario(report, dispatch)
    {
        public void Attach() => OnAttached();
        public void Detach() => OnDetached();
    }
}
