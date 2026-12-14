using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;

namespace StocktakeSample;

sealed class StocktakePage : ContentPage
{
    internal static readonly Color Ink = Color.FromArgb("#12342E");
    internal static readonly Color Muted = Color.FromArgb("#49645D");
    internal static readonly Color Accent = Color.FromArgb("#15645B");

    readonly StockStore store = new(Path.Combine(FileSystem.AppDataDirectory, "stocktake"));
    readonly Dictionary<string, StockCount> counts = new(StringComparer.OrdinalIgnoreCase);
    readonly CameraView camera = new();
    readonly ContentView viewfinder = new() { BackgroundColor = Ink, HeightRequest = 255 };
    readonly Label cameraStatus = new() { TextColor = Muted };
    readonly Label progress = new() { TextColor = Muted };
    readonly Picker catalog = new() { Title = "Select an item manually", TextColor = Ink, TitleColor = Muted };
    readonly Button enableCamera = new() { Text = "Start camera" };
    CancellationTokenSource? cameraOperation;
    Task starting = Task.CompletedTask;
    bool cameraRequested;
    bool previewReady;
    bool scanning;
    bool loaded;
    bool confirming;
    bool visible;
    readonly Label savedStatus = new() { TextColor = Muted };
    bool suspended;

    public StocktakePage()
    {
        Title = "Stocktake";
        BackgroundColor = Color.FromArgb("#F3F7F4");
        catalog.ItemsSource = StockStore.Catalog.Select(item => $"{item.Sku} · {item.Name}").ToList();
        catalog.SelectedIndexChanged += async (_, _) =>
        {
            if (catalog.SelectedIndex < 0)
                return;

            var item = StockStore.Catalog[catalog.SelectedIndex];
            catalog.SelectedIndex = -1;
            await ConfirmItemAsync(item);
        };

        enableCamera.Clicked += async (_, _) =>
        {
            cameraRequested = true;
            await StartPreviewAsync();
        };
        camera.ErrorOccurred += (_, args) => Dispatcher.Dispatch(() => HandleCameraError(args.Exception));

        var scannerMode = new Picker { Title = "QR scanner", TextColor = Ink, TitleColor = Muted };
        scannerMode.Items.Add("Shared C# · ZXing.Net");
#if IOS || MACCATALYST
        scannerMode.Items.Add("Native · AVFoundation");
#endif
        scannerMode.SelectedIndex = 0;
        scannerMode.SelectedIndexChanged += async (_, _) =>
        {
            UseNativeScanner = scannerMode.SelectedIndex == 1;
            if (cameraRequested)
                await StartPreviewAsync();
        };
        ScannerMode = scannerMode;

        var heading = new Label { Text = "Stocktake", TextColor = Ink, FontSize = 36, FontAttributes = FontAttributes.Bold };
        SemanticProperties.SetHeadingLevel(heading, SemanticHeadingLevel.Level1);
        ConfigureButton(enableCamera, primary: true);

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Margin = new Thickness(16, 20),
                MaximumWidthRequest = 680,
                HorizontalOptions = LayoutOptions.Fill,
                Spacing = 14,
                Children =
                {
                    heading,
                    progress,
                    savedStatus,
                    Card("Scan an item", viewfinder, cameraStatus, enableCamera, scannerMode),
                    Card("Look up an item", catalog)
                }
            }
        };
        cameraStatus.Text = "Start the camera to scan a stock label.";
        UpdateControls();
    }

    Picker ScannerMode { get; }
    bool UseNativeScanner { get; set; }

    internal static Border Card(string title, params View[] children)
    {
        var heading = new Label { Text = title, TextColor = Ink, FontSize = 17, FontAttributes = FontAttributes.Bold };
        SemanticProperties.SetHeadingLevel(heading, SemanticHeadingLevel.Level2);
        var stack = new VerticalStackLayout { Spacing = 9, Children = { heading } };
        foreach (var child in children)
            stack.Children.Add(child);

        return new Border
        {
            BackgroundColor = Colors.White,
            Stroke = Color.FromArgb("#DCE8E1"),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 16 },
            Padding = 16,
            Content = stack
        };
    }

    internal static void ConfigureButton(Button button, bool primary)
    {
        button.BackgroundColor = primary ? Accent : Color.FromArgb("#E3F0EA");
        button.TextColor = primary ? Colors.White : Ink;
        button.CornerRadius = 10;
        button.MinimumHeightRequest = 44;
    }

    async Task LoadCountsAsync()
    {
        if (loaded)
            return;

        try
        {
            foreach (var count in await store.LoadAsync())
                counts[count.Sku] = count;

            loaded = true;
            UpdateControls();
        }
        catch (Exception error)
        {
            savedStatus.Text = $"Could not load saved counts. {error.Message}";
        }
        UpdateControls();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        visible = true;
        await LoadCountsAsync();
        await ResumePreviewAsync();
    }

    protected override void OnDisappearing()
    {
        visible = false;
        SuspendPreview();
        base.OnDisappearing();
    }

    void UpdateControls()
    {
        progress.Text = $"{StockStore.Catalog.Count(item => counts.ContainsKey(item.Sku))} of {StockStore.Catalog.Count} items counted";
        catalog.IsEnabled = loaded && !confirming;
        enableCamera.IsVisible = !scanning;
        enableCamera.IsEnabled = loaded && !confirming && cameraOperation is null;
        ScannerMode.IsEnabled = !confirming && cameraOperation is null;
    }

    void ArmScanner()
    {
        scanning = true;
        cameraStatus.Text = "Point the camera at a stock label.";
        UpdateControls();
    }

    async void AcceptCode(string value)
    {
        if (!scanning || !loaded || confirming || suspended)
            return;

        var sku = value.Trim();
        var item = StockStore.Catalog.FirstOrDefault(item => item.Sku.Equals(sku, StringComparison.OrdinalIgnoreCase));
        if (item is not null)
            await ConfirmItemAsync(item);
        else
            cameraStatus.Text = "That QR code does not match a stock item.";
    }

    async Task ConfirmItemAsync(StockItem item)
    {
        if (confirming || !loaded || !visible)
            return;

        confirming = true;
        cameraRequested = false;
        SuspendPreview();
        enableCamera.Text = "Scan next item";
        cameraStatus.Text = "Ready when you are. Start the camera to scan another label.";
        try
        {
            var confirmed = await DisplayAlertAsync("Confirm item",
                $"{item.Name} · {item.Sku}\n{item.Location} · Expected {item.Expected}",
                "Count item", "Cancel");

            if (confirmed && visible)
            {
                await Navigation.PushAsync(new StockCountPage(item, counts.GetValueOrDefault(item.Sku),
                    store, SaveAsync));
            }
        }
        catch (Exception error)
        {
            savedStatus.Text = $"Could not open the item. {error.Message}";
        }
        finally
        {
            confirming = false;
            UpdateControls();
        }

        if (visible)
            await ResumePreviewAsync();
    }

    async Task SaveAsync(StockItem item, int quantity, bool damaged, byte[]? photo)
    {
        counts[item.Sku] = await store.SaveAsync(counts, item.Sku, quantity, damaged, photo);
        var difference = quantity - item.Expected;
        var variance = difference == 0 ? "matches expected stock" :
            $"{Math.Abs(difference)} {(difference < 0 ? "short" : "over")}";
        savedStatus.Text = $"{item.Name} saved · {variance}.";
        UpdateControls();
    }

    internal void SuspendPreview()
    {
        suspended = true;
        cameraOperation?.Cancel();
        previewReady = false;
        scanning = false;
        if (camera.Handler is not null)
            camera.StopCameraPreview();
        UpdateControls();
    }

    internal async Task ResumePreviewAsync()
    {
        if (!visible || confirming)
            return;

        suspended = false;
        await starting;
        if (cameraRequested && !previewReady && !suspended && visible)
            await StartPreviewAsync();
    }

    Task StartPreviewAsync()
    {
        if (!suspended && starting.IsCompleted)
            starting = RestartCameraAsync();
        return starting;
    }

    async Task RestartCameraAsync()
    {
        using var operation = new CancellationTokenSource();
        cameraOperation = operation;
        previewReady = false;
        scanning = false;
        cameraStatus.Text = "Starting camera…";
        UpdateControls();

        try
        {
#if ANDROID || IOS || MACCATALYST
            if (await Permissions.RequestAsync<Permissions.Camera>() != PermissionStatus.Granted)
            {
                cameraStatus.Text = "Allow camera access in your device settings, then try again.";
                return;
            }
#endif
            operation.Token.ThrowIfCancellationRequested();

            if (camera.Handler is not null)
                camera.StopCameraPreview();

#if IOS || MACCATALYST
            camera.Scenario = UseNativeScanner
                ? new QrCodeScenario(AcceptCode)
                : new SharedQrCodeScenario(AcceptCode, MainThread.BeginInvokeOnMainThread);
#else
            camera.Scenario = new SharedQrCodeScenario(AcceptCode, MainThread.BeginInvokeOnMainThread);
#endif
            previewReady = true;
            if (viewfinder.Content is null)
            {
                // Connecting the handler starts the first preview with this scenario.
                viewfinder.Content = camera;
            }
            else
            {
                await camera.StartCameraPreview(operation.Token);
            }
            if (previewReady && !suspended && cameraStatus.Text == "Starting camera…")
                ArmScanner();
        }
        catch (OperationCanceledException) when (operation.IsCancellationRequested)
        {
            previewReady = false;
        }
        catch (Exception error)
        {
            HandleCameraError(error);
        }
        finally
        {
            cameraOperation = null;
            UpdateControls();
        }
    }

    void HandleCameraError(Exception error)
    {
        if (suspended)
            return;

        cameraStatus.Text = error.Message;
        if (error is CameraScenarioException)
        {
            scanning = false;
            enableCamera.Text = "Retry scanner";
        }
        else if (error is not CameraPreviewEffectException)
        {
            previewReady = false;
            scanning = false;
            enableCamera.Text = "Retry camera";
        }
        UpdateControls();
    }
}
