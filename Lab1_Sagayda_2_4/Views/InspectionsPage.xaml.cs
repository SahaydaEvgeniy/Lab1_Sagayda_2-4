using Lab1_Sagayda_2_4.ViewModels;
namespace Lab1_Sagayda_2_4.Views;
public partial class InspectionsPage : ContentPage
{
    private readonly InspectionsViewModel _viewModel;
    public InspectionsPage(InspectionsViewModel viewModel)
    {
        InitializeComponent(); BindingContext = _viewModel = viewModel;
    }
    protected override async void OnAppearing() { base.OnAppearing(); await _viewModel.LoadAsync(); }
    protected override void OnDisappearing() { _viewModel.CancelLocation(); base.OnDisappearing(); }
}
