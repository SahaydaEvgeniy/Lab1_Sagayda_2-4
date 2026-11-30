using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using Lab1_Sagayda_2_4.Models;
using Lab1_Sagayda_2_4.Repositories;
using Lab1_Sagayda_2_4.Services;
using Microsoft.Extensions.Logging;

namespace Lab1_Sagayda_2_4.ViewModels;

public sealed class InspectionsViewModel : INotifyPropertyChanged
{
    private readonly IInspectionRepository _repository;
    private readonly IInspectionPhotoService _photos;
    private readonly IDeviceLocationService _location;
    private readonly AuthorizationService _authorization;
    private readonly ILogger<InspectionsViewModel> _logger;
    private readonly IShakeDetectionService _shake;
    private bool _pageActive;
    private bool _openingIncident;
    public NetworkStatusService Network { get; }
    public string ShakeStatus { get; private set; } = string.Empty;
    public ICommand OpenIncidentCommand { get; }
    private CancellationTokenSource? _locationRequest;
    private Guid _draftId = Guid.NewGuid();
    private string _wagonNumber = string.Empty;
    private string _description = string.Empty;
    private InspectionLocation? _position;
    public string WagonNumber { get => _wagonNumber; set { _wagonNumber = value; Notify(nameof(WagonNumber)); RefreshSave(); } }
    public string DefectDescription { get => _description; set { _description = value; Notify(nameof(DefectDescription)); RefreshSave(); } }
    public string PhotoPath { get; private set; } = string.Empty;
    public bool HasPhoto => !string.IsNullOrEmpty(PhotoPath);
    public string CoordinatesText => _position is null ? "Координати ще не визначено" : new WagonInspection
    { Latitude = _position.Latitude, Longitude = _position.Longitude, AccuracyMeters = _position.Accuracy, IsCachedLocation = _position.IsCached }.CoordinatesText;
    public bool CanCreate => _authorization.CanManageStudents;
    public bool IsBusy { get; private set; }
    public bool IsIdle => !IsBusy;
    public string StatusMessage { get; private set; } = string.Empty;
    public bool HasStatus => !string.IsNullOrEmpty(StatusMessage);
    public ObservableCollection<WagonInspection> Inspections { get; } = new();
    public ICommand TakePhotoCommand { get; }
    public ICommand PickPhotoCommand { get; }
    public ICommand GetLocationCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand ReloadCommand { get; }
    public ICommand OpenMapCommand { get; }
    public ICommand OpenDetailsCommand { get; }

    public InspectionsViewModel(IInspectionRepository repository, IInspectionPhotoService photos,
        IDeviceLocationService location, AuthorizationService authorization, ILogger<InspectionsViewModel> logger, IShakeDetectionService shake, NetworkStatusService network)
    {
        _repository = repository; _photos = photos; _location = location; _authorization = authorization; _logger = logger;
        _shake = shake; Network = network;
        OpenIncidentCommand = new Command(async () => await OpenIncidentAsync(false), () => !IsBusy && CanCreate);
        TakePhotoCommand = new Command(async () => await RunAsync(() => GetPhotoAsync(true)), () => !IsBusy && CanCreate);
        PickPhotoCommand = new Command(async () => await RunAsync(() => GetPhotoAsync(false)), () => !IsBusy && CanCreate);
        GetLocationCommand = new Command(async () => await RunAsync(GetLocationAsync), () => !IsBusy && CanCreate);
        SaveCommand = new Command(async () => await RunAsync(SaveAsync), CanSave);
        OpenMapCommand = new Command(async () => await RunAsync(() => Shell.Current.GoToAsync("inspectionmap")), () => !IsBusy);
        ReloadCommand = new Command(async () => await LoadAsync(), () => !IsBusy);
        OpenDetailsCommand = new Command<WagonInspection>(async item => await RunAsync(async () =>
        {
            if (item is not null) await Shell.Current.GoToAsync("inspectiondetail", new ShellNavigationQueryParameters { ["InspectionId"] = item.Id });
        }), item => item is not null && !IsBusy);
    }
    public void ActivateSensors()
    {
        if (_pageActive) return;
        _pageActive = true;
        if (CanCreate)
        {
            _shake.ShakeDetected += OnShake;
            _shake.Start();
            ShakeStatus = _shake.StatusMessage;
        }
        else ShakeStatus = "Створювати інциденти може лише адміністратор.";
        Notify(nameof(ShakeStatus));
    }
    public void DeactivateSensors()
    {
        _pageActive = false;
        _shake.ShakeDetected -= OnShake;
        _shake.Stop();
        ShakeStatus = _shake.StatusMessage;
        Notify(nameof(ShakeStatus));
    }
    private void OnShake(object? sender, EventArgs args) => MainThread.BeginInvokeOnMainThread(async () =>
    {
        if (_pageActive && !IsBusy && CanCreate) await OpenIncidentAsync(true);
    });
    private async Task OpenIncidentAsync(bool fromShake)
    {
        if (!_pageActive || IsBusy || _openingIncident) return;
        _openingIncident = true;
        try
        {
            if (!await _authorization.RequireAdministratorAsync() || !_pageActive) return;
            await Shell.Current.GoToAsync("incidentnew", new ShellNavigationQueryParameters
            { ["OpenedByShake"] = fromShake, ["WagonNumber"] = WagonNumber });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not open incident form");
            SetStatus("Не вдалося відкрити повідомлення про інцидент. Спробуйте ще раз.");
        }
        finally { _openingIncident = false; }
    }
    public void CancelLocation() => _locationRequest?.Cancel();
    public Task LoadAsync() => RunAsync(ReloadAsync);
    private async Task ReloadAsync()
    {
        var items = await _repository.GetAllAsync();
        Inspections.Clear();
        foreach (var item in items) Inspections.Add(item);
    }
    private async Task GetPhotoAsync(bool capture)
    {
        if (!await _authorization.RequireAdministratorAsync()) return;
        var photo = await _photos.GetPhotoAsync(capture);
        if (photo is null) { SetStatus("Вибір фото скасовано. Дані форми збережено."); return; }
        PhotoPath = photo;
        Notify(nameof(PhotoPath)); Notify(nameof(HasPhoto)); RefreshSave();
        SetStatus("Фото додано до акта.");
    }
    private async Task GetLocationAsync()
    {
        if (!await _authorization.RequireAdministratorAsync()) return;
        using var request = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        _locationRequest = request;
        try
        {
            _position = await _location.GetCurrentAsync(request.Token);
            Notify(nameof(CoordinatesText)); RefreshSave();
            SetStatus(_position.IsCached ? "Використано останню відому позицію не старшу за 5 хвилин." : "Поточні координати отримано.");
        }
        finally { _locationRequest = null; }
    }
    private bool CanSave() => !IsBusy && CanCreate && !string.IsNullOrWhiteSpace(WagonNumber)
        && !string.IsNullOrWhiteSpace(DefectDescription) && HasPhoto && _position is not null;
    private async Task SaveAsync()
    {
        if (!await _authorization.RequireAdministratorAsync()) return;
        if (_position is null || !HasPhoto || string.IsNullOrWhiteSpace(WagonNumber) || string.IsNullOrWhiteSpace(DefectDescription))
        { SetStatus("Заповніть номер, опис, додайте фото та визначте координати."); return; }
        var inspection = new WagonInspection
        {
            Id = _draftId, WagonNumber = WagonNumber.Trim(), DefectDescription = DefectDescription.Trim(), PhotoPath = PhotoPath,
            Latitude = _position.Latitude, Longitude = _position.Longitude, AccuracyMeters = _position.Accuracy,
            LocationTimestampUtc = _position.TimestampUtc, IsCachedLocation = _position.IsCached
        };
        await _repository.SaveAsync(inspection);
        _draftId = Guid.NewGuid(); WagonNumber = string.Empty; DefectDescription = string.Empty;
        PhotoPath = string.Empty; _position = null;
        Notify(nameof(PhotoPath)); Notify(nameof(HasPhoto)); Notify(nameof(CoordinatesText));
        SetStatus("Акт збережено на пристрої. Його можна відкрити у списку нижче.");
        await ReloadAsync();
    }
    private async Task RunAsync(Func<Task> operation)
    {
        if (IsBusy) return;
        IsBusy = true; SetStatus(string.Empty); Refresh();
        try { await operation(); }
        catch (FeatureNotEnabledException)
        {
            _logger.LogWarning("Inspection location unavailable: GPS disabled");
            SetStatus("GPS вимкнено. Увімкніть місцеперебування в налаштуваннях Android і повторіть запит.");
        }
        catch (FeatureNotSupportedException)
        {
            _logger.LogWarning("Inspection device feature not supported");
            SetStatus("Ця функція недоступна на пристрої. Для фото спробуйте галерею.");
        }
        catch (PermissionException)
        {
            _logger.LogWarning("Inspection device action permission denied");
            SetStatus("Немає дозволу на цю дію. Перевірте дозволи застосунку в налаштуваннях пристрою.");
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Inspection device action canceled or timed out");
            SetStatus("Дію скасовано або час очікування минув. Дані форми збережено.");
        }
        catch (DeviceActionException ex)
        {
            _logger.LogWarning("Inspection device action could not complete: {Reason}", ex.Message);
            SetStatus(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Inspection operation failed");
            SetStatus("Не вдалося виконати дію. Дані форми залишено для повторної спроби.");
        }
        finally { IsBusy = false; Refresh(); }
    }
    private void SetStatus(string text) { StatusMessage = text; Notify(nameof(StatusMessage)); Notify(nameof(HasStatus)); }
    private void RefreshSave() { if (SaveCommand is Command command) command.ChangeCanExecute(); }
    private void Refresh()
    {
        Notify(nameof(IsBusy)); Notify(nameof(IsIdle));
        foreach (var command in new[] { TakePhotoCommand, PickPhotoCommand, GetLocationCommand, SaveCommand, ReloadCommand, OpenDetailsCommand, OpenMapCommand, OpenIncidentCommand })
            ((Command)command).ChangeCanExecute();
    }
    private void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    public event PropertyChangedEventHandler? PropertyChanged;
}
