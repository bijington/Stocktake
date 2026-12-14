using CommunityToolkit.Maui;

namespace StocktakeSample;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp() =>
        MauiApp.CreateBuilder()
            .UseMauiApp<App>()
            .UseMauiCommunityToolkitCamera()
            .Build();
}
