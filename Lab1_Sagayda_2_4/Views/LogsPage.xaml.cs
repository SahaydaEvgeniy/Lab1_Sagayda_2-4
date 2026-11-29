using Lab1_Sagayda_2_4.ViewModels;

namespace Lab1_Sagayda_2_4.Views;

public partial class LogsPage : ContentPage
{
    private readonly LogsViewModel _viewModel;
    public LogsPage(LogsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }
    protected override void OnDisappearing()
    {
        _viewModel.CancelLoading();
        base.OnDisappearing();
    }
}
