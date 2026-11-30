using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using Lab1_Sagayda_2_4.Models;
using Lab1_Sagayda_2_4.Repositories;
using Lab1_Sagayda_2_4.Services;
using Microsoft.Extensions.Logging;

namespace Lab1_Sagayda_2_4.ViewModels;

public sealed class InspectionMapViewModel : INotifyPropertyChanged
{
    private readonly IInspectionRepository _repository;
    private readonly IInspectionMapsService _maps;
    private readonly ILogger<InspectionMapViewModel> _logger;
    private readonly LeafletMapDocument _document;
    public string MapHtml { get; private set; } = string.Empty;
    public ObservableCollection<InspectionPinItem> Pins { get; } = new();
    public InspectionMapViewport? Viewport { get; private set; }
    public bool ShowMap => Pins.Count > 0;
    public string Summary => $"Актів із координатами: {Pins.Count}";
    public string StatusMessage { get; private set; } = string.Empty;
    public bool IsBusy { get; private set; }
    public ICommand ReloadCommand { get; }
    public ICommand OpenExternalCommand { get; }
    public ICommand OpenDetailsCommand { get; }

    public InspectionMapViewModel(IInspectionRepository repository, IInspectionMapsService maps, ILogger<InspectionMapViewModel> logger, LeafletMapDocument document)
    {
        _repository = repository; _maps = maps; _logger = logger; _document = document;
        ReloadCommand = new Command(async () => await LoadAsync(), () => !IsBusy);
        OpenExternalCommand = new Command<InspectionPinItem>(async pin => await RunAsync(async () =>
        {
            if (pin is not null) await _maps.OpenExternalAsync(pin.Inspection);
        }), pin => pin is not null && !IsBusy);
        OpenDetailsCommand = new Command<InspectionPinItem>(async pin => await RunAsync(async () =>
        {
            if (pin is not null) await Shell.Current.GoToAsync("inspectiondetail", new ShellNavigationQueryParameters { ["InspectionId"] = pin.Id });
        }), pin => pin is not null && !IsBusy);
    }
    public Task LoadAsync() => RunAsync(async () =>
    {
        var items = (await _repository.GetAllAsync()).Where(x => x.HasLocation).ToArray();
        Pins.Clear(); foreach (var item in items) Pins.Add(new(item));
        Viewport = InspectionMapViewportCalculator.Calculate(items);
        MapHtml = _document.Render(Pins, Viewport);
        Notify(nameof(MapHtml));
        StatusMessage = Pins.Count == 0 ? "Ще немає збережених актів із координатами." : string.Empty;
        Notify(nameof(Viewport)); Notify(nameof(Summary)); Notify(nameof(ShowMap));
    });
    private async Task RunAsync(Func<Task> operation)
    {
        if (IsBusy) return;
        IsBusy = true; StatusMessage = string.Empty; Refresh();
        try { await operation(); }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Inspection map action failed");
            StatusMessage = "Не вдалося виконати дію з картою. Перевірте інтернет і наявність застосунку карт та повторіть спробу.";
        }
        finally { IsBusy = false; Refresh(); }
    }
    private void Refresh()
    {
        Notify(nameof(IsBusy)); Notify(nameof(StatusMessage));
        ((Command)ReloadCommand).ChangeCanExecute(); ((Command)OpenExternalCommand).ChangeCanExecute(); ((Command)OpenDetailsCommand).ChangeCanExecute();
    }
    private void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    public event PropertyChangedEventHandler? PropertyChanged;
}
