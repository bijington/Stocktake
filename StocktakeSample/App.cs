namespace StocktakeSample;

sealed class App : Application
{
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var page = new StocktakePage();
        var navigation = new NavigationPage(page);
        var window = new Window(navigation) { Title = "Stocktake" };
        window.Stopped += (_, _) =>
        {
            page.SuspendPreview();
            if (navigation.CurrentPage is StockCountPage count)
                count.StopCamera();
        };
        window.Resumed += async (_, _) =>
        {
            if (navigation.CurrentPage == page)
                await page.ResumePreviewAsync();
        };
        return window;
    }
}
