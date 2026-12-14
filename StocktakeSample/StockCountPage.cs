using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;
using static StocktakeSample.StocktakePage;

namespace StocktakeSample;

sealed class StockCountPage : ContentPage
{
    readonly StockItem item;
    readonly StockStore store;
    readonly StockCount? saved;
    readonly Func<StockItem, int, bool, byte[]?, Task> saveCount;
    readonly Entry quantity = new()
    {
        Keyboard = Keyboard.Numeric, Placeholder = "Enter counted quantity", MaxLength = 9,
        TextColor = Ink, PlaceholderColor = Muted
    };
    readonly Switch damaged = new() { OnColor = Accent };
    readonly Button startCamera = new() { Text = "Start photo camera" };
    readonly Button capture = new() { Text = "Take damage photo", IsVisible = false };
    readonly Button save = new() { Text = "Save count" };
    readonly Label status = new() { TextColor = Muted };
    readonly Label photoStatus = new() { TextColor = Muted };
    readonly Image photo = new() { HeightRequest = 145, Aspect = Aspect.AspectFit };
    readonly ContentView viewfinder = new() { HeightRequest = 240, BackgroundColor = Ink, IsVisible = false };
    readonly Slider saturation = new() { Minimum = 0, Maximum = 1, Value = 1 };
    readonly Border photoPanel;
    readonly CameraView camera = new() { PhotoEffect = new ResizePhotoEffect(1024) };
    CancellationTokenSource? cameraSession;
    byte[]? pendingPhoto;
    bool visible;
    bool saving;
    bool capturing;

    public StockCountPage(StockItem item, StockCount? saved, StockStore store,
        Func<StockItem, int, bool, byte[]?, Task> saveCount)
    {
        this.item = item;
        this.store = store;
        this.saved = saved;
        this.saveCount = saveCount;

        Title = "Count item";
        BackgroundColor = Color.FromArgb("#F3F7F4");
        var heading = new Label { Text = item.Name, TextColor = Ink, FontSize = 30, FontAttributes = FontAttributes.Bold };
        SemanticProperties.SetHeadingLevel(heading, SemanticHeadingLevel.Level1);
        SemanticProperties.SetDescription(quantity, "Counted quantity");
        SemanticProperties.SetDescription(damaged, "Item is damaged");
        SemanticProperties.SetDescription(saturation, "Viewfinder saturation");

        quantity.Text = saved?.Quantity.ToString() ?? "";
        damaged.IsToggled = saved?.IsDamaged ?? (saved?.PhotoName is not null);
        var damageRow = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        damageRow.Add(new Label { Text = "Item is damaged", TextColor = Ink, VerticalOptions = LayoutOptions.Center });
        damageRow.Add(damaged, 1);

        var previewSettings = new VerticalStackLayout
        {
            Spacing = 2,
            Children = { new Label { Text = "Viewfinder saturation", TextColor = Muted }, saturation }
        };
        var canFilter = ConfigurePreviewEffect();
        viewfinder.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(IsVisible))
                previewSettings.IsVisible = canFilter && viewfinder.IsVisible;
        };
        previewSettings.IsVisible = false;

        photoPanel = Card("Damage photo (optional)", photo, photoStatus, startCamera, viewfinder, previewSettings, capture);
        ConfigureButton(startCamera, primary: false);
        ConfigureButton(capture, primary: false);
        ConfigureButton(save, primary: true);

        damaged.Toggled += (_, args) =>
        {
            if (!args.Value)
            {
                StopCamera();
                pendingPhoto = null;
            }
            UpdatePhoto();
            UpdateControls();
        };
        startCamera.Clicked += async (_, _) => await StartCameraAsync();
        capture.Clicked += async (_, _) => await CapturePhotoAsync();
        save.Clicked += async (_, _) => await SaveAsync();
        camera.ErrorOccurred += (_, args) => Dispatcher.Dispatch(() =>
        {
            if (cameraSession is null)
                return;

            photoStatus.Text = args.Exception.Message;
            if (args.Exception is not CameraPreviewEffectException)
                StopCamera();
        });

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Margin = new Thickness(16, 20),
                MaximumWidthRequest = 680,
                Spacing = 14,
                Children =
                {
                    heading,
                    new Label { Text = $"{item.Sku} · {item.Location}", TextColor = Muted },
                    Card("Stock count", new Label { Text = $"Expected quantity: {item.Expected}", TextColor = Ink }, quantity, damageRow),
                    photoPanel,
                    save,
                    status
                }
            }
        };
        UpdatePhoto();
        UpdateControls();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        visible = true;
    }

    protected override void OnDisappearing()
    {
        visible = false;
        StopCamera();
        base.OnDisappearing();
    }

    protected override bool OnBackButtonPressed() => saving || base.OnBackButtonPressed();

    internal void StopCamera()
    {
        var session = cameraSession;
        cameraSession = null;
        session?.Cancel();
        session?.Dispose();
        if (camera.Handler is not null)
            camera.StopCameraPreview();
        viewfinder.Content = null;
        viewfinder.IsVisible = false;
        UpdateControls();
    }

    void UpdateControls()
    {
        photoPanel.IsVisible = damaged.IsToggled;
        damaged.IsEnabled = !saving && !capturing;
        quantity.IsEnabled = !saving;
        save.IsEnabled = !saving && !capturing;
        startCamera.IsVisible = !viewfinder.IsVisible;
        startCamera.IsEnabled = cameraSession is null && !saving && !capturing;
        capture.IsVisible = viewfinder.IsVisible;
        capture.IsEnabled = !saving && !capturing;
        NavigationPage.SetHasBackButton(this, !saving);
    }

    void UpdatePhoto()
    {
        var savedPath = saved?.PhotoName is { } name ? store.GetPhotoPath(name) : null;
        photo.Source = pendingPhoto is { } bytes
            ? ImageSource.FromStream(() => new MemoryStream(bytes, writable: false))
            : savedPath is not null ? ImageSource.FromFile(savedPath) : null;
        photo.IsVisible = photo.Source is not null;
        photoStatus.Text = pendingPhoto is not null ? "Photo ready to save." :
            savedPath is not null ? "Saved damage photo" : "";
    }

    async Task StartCameraAsync()
    {
        var session = new CancellationTokenSource();
        cameraSession = session;
        var token = session.Token;
        UpdateControls();
        try
        {
#if ANDROID || IOS || MACCATALYST
            if (await Permissions.RequestAsync<Permissions.Camera>() != PermissionStatus.Granted)
            {
                if (cameraSession == session)
                {
                    photoStatus.Text = "Allow camera access in device settings, then try again.";
                    StopCamera();
                }
                return;
            }
#endif
            token.ThrowIfCancellationRequested();
            // Connecting the handler starts the preview.
            viewfinder.Content = camera;
            viewfinder.IsVisible = true;
            UpdateControls();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (cameraSession == session)
            {
                photoStatus.Text = error.Message;
                StopCamera();
            }
        }
    }

    async Task CapturePhotoAsync()
    {
        if (cameraSession is not { } session)
            return;

        capturing = true;
        UpdateControls();
        photoStatus.Text = "Capturing photo…";
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(session.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            using var captured = await camera.CaptureImage(timeout.Token);
            using var buffer = new MemoryStream();
            await captured.CopyToAsync(buffer, timeout.Token);
            timeout.Token.ThrowIfCancellationRequested();
            pendingPhoto = buffer.ToArray();
            UpdatePhoto();
            StopCamera();
        }
        catch (Exception error)
        {
            if (cameraSession == session)
                photoStatus.Text = $"Could not capture a photo. {error.Message}";
        }
        finally
        {
            capturing = false;
            UpdateControls();
        }
    }

    async Task SaveAsync()
    {
        if (!int.TryParse(quantity.Text, out var counted) || counted < 0)
        {
            status.Text = "Enter a whole quantity of zero or more.";
            return;
        }

        saving = true;
        StopCamera();
        try
        {
            await saveCount(item, counted, damaged.IsToggled, pendingPhoto);
            if (visible)
                await Navigation.PopAsync();
        }
        catch (Exception error)
        {
            status.Text = $"Could not save the count. {error.Message}";
        }
        finally
        {
            saving = false;
            UpdateControls();
        }
    }

    bool ConfigurePreviewEffect()
    {
#if ANDROID
        if (!OperatingSystem.IsAndroidVersionAtLeast(31))
            return false;
#endif
#if ANDROID || IOS || MACCATALYST
        var effect = new SaturationPreviewEffect();
        camera.PreviewEffect = effect;
        saturation.ValueChanged += (_, args) =>
        {
#if ANDROID
            if (!OperatingSystem.IsAndroidVersionAtLeast(31))
                return;
#endif
            effect.Saturation = (float)args.NewValue;
        };
        return true;
#else
        return false;
#endif
    }
}
