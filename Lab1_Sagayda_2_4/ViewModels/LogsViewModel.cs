using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using Lab1_Sagayda_2_4.Models;
using Lab1_Sagayda_2_4.Services;
using Microsoft.Extensions.Logging;

namespace Lab1_Sagayda_2_4.ViewModels;

public sealed class LogsViewModel : INotifyPropertyChanged
{
    private readonly AuthorizationService _authorization;
    private readonly LocalLogService _logs;
    private readonly ILogger<LogsViewModel> _logger;
    private CancellationTokenSource? _loading;
    private string _selectedLevel = "Усі";
    private bool _isBusy;
    private string _errorMessage = string.Empty;
    public ObservableCollection<LogEntry> Entries { get; } = new();
    public IReadOnlyList<string> Levels { get; } = new[] { "Усі", "Trace", "Debug", "Information", "Warning", "Error", "Critical" };
    public ICommand RefreshCommand { get; }
    public string SelectedLevel
    {
        get => _selectedLevel;
        set
        {
            if (value is null || _selectedLevel == value) return;
            _selectedLevel = value;
            Notify(nameof(SelectedLevel));
            _ = LoadAsync();
        }
    }
    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            _isBusy = value;
            Notify(nameof(IsBusy));
            Notify(nameof(ShowEmpty));
            ((Command)RefreshCommand).ChangeCanExecute();
        }
    }
    public string ErrorMessage => _errorMessage;
    public bool HasError => !string.IsNullOrEmpty(_errorMessage);
    public bool ShowEmpty => !IsBusy && !HasError && Entries.Count == 0;
    public string Summary => $"Показано записів: {Entries.Count}. Останні 200 для обраного рівня, новіші зверху.";

    public LogsViewModel(LocalLogService logs, ILogger<LogsViewModel> logger, AuthorizationService authorization)
    {
        _authorization = authorization;
        _logs = logs;
        _logger = logger;
        RefreshCommand = new Command(async () => await LoadAsync(), () => !IsBusy);
    }

    public async Task LoadAsync()
    {
        if (!_authorization.CanManageStudents)
        {
            CancelLoading();
            Entries.Clear();
            await _authorization.RequireAdministratorAsync();
            return;
        }
        _loading?.Cancel();
        using var request = new CancellationTokenSource();
        _loading = request;
        IsBusy = true;
        _errorMessage = string.Empty;
        Notify(nameof(ErrorMessage));
        Notify(nameof(HasError));
        try
        {
            var level = SelectedLevel switch
            {
                "Trace" => "VRB", "Debug" => "DBG", "Information" => "INF", "Warning" => "WRN",
                "Error" => "ERR", "Critical" => "FTL", _ => null
            };
            var entries = await _logs.ReadLatestAsync(level, cancellationToken: request.Token);
            if (request.IsCancellationRequested || !_authorization.CanManageStudents) return;
            Entries.Clear();
            foreach (var entry in entries) Entries.Add(entry);
            Notify(nameof(Summary));
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!request.IsCancellationRequested)
            {
                _logger.LogError(ex, "Failed to read local log files");
                _errorMessage = "Не вдалося прочитати журнал. Натисніть «Оновити», щоб повторити.";
                Notify(nameof(ErrorMessage));
                Notify(nameof(HasError));
            }
        }
        finally
        {
            if (_loading == request)
            {
                _loading = null;
                IsBusy = false;
            }
        }
    }

    public void CancelLoading() => _loading?.Cancel();
    private void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    public event PropertyChangedEventHandler? PropertyChanged;
}
