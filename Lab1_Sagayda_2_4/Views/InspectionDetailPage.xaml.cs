using Lab1_Sagayda_2_4.ViewModels;
namespace Lab1_Sagayda_2_4.Views;
public partial class InspectionDetailPage : ContentPage
{
    private readonly InspectionDetailViewModel _viewModel;
    public InspectionDetailPage(InspectionDetailViewModel viewModel)
    {
        InitializeComponent(); BindingContext = _viewModel = viewModel;
    }
    protected override async void OnAppearing() { base.OnAppearing(); await _viewModel.LoadAsync(); }
}
