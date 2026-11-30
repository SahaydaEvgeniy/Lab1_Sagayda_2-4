using System.ComponentModel;
using Lab1_Sagayda_2_4.ViewModels;
using Microsoft.Extensions.Logging;

namespace Lab1_Sagayda_2_4.Views;
public partial class InspectionMapPage : ContentPage
{
    private readonly InspectionMapViewModel _viewModel;
    private readonly ILogger<InspectionMapPage> _logger;
    public InspectionMapPage(InspectionMapViewModel viewModel, ILogger<InspectionMapPage> logger)
    {
        InitializeComponent(); BindingContext = _viewModel = viewModel; _logger = logger;
        MapWebView.UserAgent = "StudentCabinetLab7/1.0 (+https://github.com/SahaydaEvgeniy/Lab1_Sagayda_2-4)";
        UpdateLayout();
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing(); _viewModel.PropertyChanged -= OnViewModelChanged;
        _viewModel.PropertyChanged += OnViewModelChanged;
        await _viewModel.LoadAsync();
    }
    protected override void OnDisappearing()
    {
        _viewModel.PropertyChanged -= OnViewModelChanged; base.OnDisappearing();
    }
    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(InspectionMapViewModel.MapHtml))
            MapWebView.Source = new HtmlWebViewSource { Html = _viewModel.MapHtml };
        if (args.PropertyName == nameof(InspectionMapViewModel.ShowMap)) UpdateLayout();
    }
    private void UpdateLayout()
    {
        MapRow.Height = _viewModel.ShowMap ? GridLength.Star : new GridLength(0);
        ListRow.Height = _viewModel.ShowMap ? new GridLength(220) : GridLength.Star;
    }
    private async void OnMapNavigating(object? sender, WebNavigatingEventArgs e)
    {
        if (e.Url == "inspectionmap://tiles-unavailable/")
        {
            e.Cancel = true;
            _logger.LogWarning("OpenStreetMap tiles unavailable; local inspection markers retained");
            return;
        }
        if (e.Url is null || e.Url.StartsWith("about:", StringComparison.OrdinalIgnoreCase)
            || e.Url.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
            || e.Url.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase)) return;
        e.Cancel = true;
        // Keep the embedded page local. Attribution opens only after the user clicks its link.
        if (Uri.TryCreate(e.Url, UriKind.Absolute, out var uri) && uri.Scheme == "https"
            && uri.Host is "www.openstreetmap.org" or "leafletjs.com")
        {
            try { await Browser.Default.OpenAsync(uri, BrowserLaunchMode.SystemPreferred); }
            catch (Exception ex) { _logger.LogWarning(ex, "Could not open map attribution link"); }
        }
    }
    private void OnMapNavigated(object? sender, WebNavigatedEventArgs e)
    {
        if (e.Result != WebNavigationResult.Success)
            _logger.LogWarning("Embedded Leaflet map navigation failed: {Result}", e.Result);
    }
}
