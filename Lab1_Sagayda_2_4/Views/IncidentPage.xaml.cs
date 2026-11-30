using Lab1_Sagayda_2_4.ViewModels;
namespace Lab1_Sagayda_2_4.Views;
public partial class IncidentPage : ContentPage
{
 private readonly IncidentViewModel _viewModel;
 public IncidentPage(IncidentViewModel viewModel){InitializeComponent();BindingContext=_viewModel=viewModel;}
 protected override async void OnAppearing(){base.OnAppearing();await _viewModel.LoadAsync();}
}
