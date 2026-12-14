# Stocktake with CameraView

A .NET MAUI sample for the CameraView v9.0.0 article. Scan an item, record the quantity on hand, and attach a photo if stock is damaged. The app includes three sample items and stores counts and photos in local app data.

## Run the app

Install the .NET 11 SDK and the .NET MAUI workload for your target platform. The project references .NET MAUI 11.0.10 and `CommunityToolkit.Maui.Camera` 9.0.0.

From this folder on a Mac with Xcode:

```sh
dotnet build StocktakeSample.csproj -t:Run -f net11.0-maccatalyst \
  -p:TrimMode=copy -p:Registrar=dynamic
```

The Mac command uses the dynamic registrar for the local debug build to avoid a managed registrar error with the current Apple SDK.

For other targets, choose `net11.0-android` on a camera-enabled Android device, `net11.0-ios` on a signed iPhone build, or `net11.0-windows10.0.19041.0` on Windows. Select the target device and configure signing in your IDE as needed.

## Try a stocktake

1. Open this README on another screen or print the labels below.
2. Select **Start camera**, grant access, and point the viewfinder at a QR label. Check the item name, SKU, shelf location, and expected quantity in the confirmation, then select **Count item**. Manual lookup opens the same confirmation.
3. On the count page, enter the total counted quantity. Turn on **Item is damaged** to mark damage. To add an optional photo, select **Start photo camera** and then **Take damage photo**. Turning the switch off and saving clears any previous damage attachment for the item.
4. Select **Save count** to return to the scanner and see the variance. Select **Scan next item** when you’re ready. Reopen the item to check that its count, damage status, and photo are still there.

| Storage bin · BIN-101 | Packing tape · TAPE-204 | Work gloves · GLOVE-310 |
| --- | --- | --- |
| ![QR code for BIN-101](StocktakeSample/labels/bin-101.png) | ![QR code for TAPE-204](StocktakeSample/labels/tape-204.png) | ![QR code for GLOVE-310](lStocktakeSample/labels/glove-310.png) |

## Find the camera examples

- [SharedQrCodeScenario.cs](StocktakeSample/SharedQrCodeScenario.cs) reads grayscale frames through `FrameAnalysisCameraScenario` and decodes QR codes using ZXing.Net.
- [QrCodeScenario.cs](StocktakeSample/QrCodeScenario.cs) uses `PlatformCameraScenario` to add an AVFoundation metadata output. On iOS or Mac Catalyst, select **Native · AVFoundation** to scan the same labels through it.
- [ResizePhotoEffect.cs](StocktakeSample/ResizePhotoEffect.cs) resizes upright JPEGs to fit within 1,024 pixels on the longest edge. Small photos and photos with a non-default EXIF orientation keep their original bytes.
- [SaturationPreviewEffect.cs](StocktakeSample/SaturationPreviewEffect.cs) changes the viewfinder on Android 12 and later, iOS, and Mac Catalyst. Start the photo camera, drag the slider to zero, and take a damage photo to see that the saved photo retains its original colors.

[Camera v9.0.0 release notes](https://github.com/CommunityToolkit/Maui/releases#release-9.0.0-camera)

## Run the unit tests

From this folder, run:

```sh
dotnet test ../StocktakeSample.Tests/StocktakeSample.Tests.csproj
```

The tests feed synthetic camera frames into the shared QR scanner and exercise its session lifecycle and local count and photo storage. They run on .NET 11 without a camera or MAUI workload. For AVFoundation, live preview effects, and photo capture, follow the walkthrough on a device.
