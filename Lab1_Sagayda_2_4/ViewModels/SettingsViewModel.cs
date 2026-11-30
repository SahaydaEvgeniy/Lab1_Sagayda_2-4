using System.ComponentModel;
using System.Windows.Input;
using Lab1_Sagayda_2_4.Services;
using Microsoft.Extensions.Logging;

namespace Lab1_Sagayda_2_4.ViewModels;

public class SettingsViewModel : INotifyPropertyChanged
{
    private readonly ThemeService _themeService;
    private readonly ExceptionDiagnosticsService _diagnostics;
    private readonly ILogger<SettingsViewModel> _logger;
    public CrashReportingService CrashReporting { get; }
    private readonly AuthorizationService _authorization;
    public bool CanViewDiagnostics => _authorization.CanManageStudents;
    public bool CanRunDiagnostics => CanViewDiagnostics && IsDebugBuild;
    private bool _isTesting;
    private readonly IAuthService _auth;
    private bool _isLoggingOut;
    public string SessionDescription { get; }

    public SettingsViewModel(ThemeService themeService, ExceptionDiagnosticsService diagnostics,
        ILogger<SettingsViewModel> logger, CrashReportingService crashReporting,
        IAuthService auth, ISessionService session, AuthorizationService authorization)
    {
        _themeService = themeService;
        _diagnostics = diagnostics;
        _logger = logger;
        _auth = auth;
        LockCommand = new Command(() => session.End());
        _authorization = authorization;
        SessionDescription = $"Користувач: {session.Username}. Роль: {(session.CurrentRole == Models.UserRole.Administrator ? "Адміністратор" : "Студент")}";
        LogoutCommand = new Command(async () => await LogoutAsync(), () => !_isLoggingOut);
        CrashReporting = crashReporting;
        GoBackCommand = new Command(async () =>
            await Shell.Current.GoToAsync(".."));
        OpenLogsCommand = new Command(async () =>
        {
            if (!await _authorization.RequireAdministratorAsync()) return;
            try { await Shell.Current.GoToAsync("logs"); }
            catch (Exception ex) { _logger.LogError(ex, "Failed to open local log viewer"); }
        });
        TestTaskExceptionCommand = new Command(async () => await TestExceptionAsync(false), () => CanRunDiagnostics && !IsTesting);
        TestFatalExceptionCommand = new Command(async () => await TestExceptionAsync(true), () => CanRunDiagnostics && !IsTesting);
        TestFirebaseCrashCommand = new Command(async () => await TestFirebaseCrashAsync(),
            () => CanRunDiagnostics && !IsTesting && CrashReporting.IsEnabled);
    }

    public ICommand GoBackCommand { get; }
    public ICommand LogoutCommand { get; }
    public ICommand LockCommand { get; }

    private async Task LogoutAsync()
    {
        if (_isLoggingOut) return;
        _isLoggingOut = true;
        ((Command)LogoutCommand).ChangeCanExecute();
        try { await _auth.LogoutAsync(); }
        catch (Exception ex)
        {
            _logger.LogError("Logout failed: {ErrorType}", ex.GetType().Name);
            if (Shell.Current is { } shell)
                await shell.DisplayAlertAsync("Помилка виходу", "Не вдалося видалити збережену сесію. Повторіть спробу.", "OK");
        }
        finally { _isLoggingOut = false; ((Command)LogoutCommand).ChangeCanExecute(); }
    }
    public ICommand OpenLogsCommand { get; }
    public ICommand TestTaskExceptionCommand { get; }
    public ICommand TestFatalExceptionCommand { get; }
    public ICommand TestFirebaseCrashCommand { get; }

    private async Task TestFirebaseCrashAsync()
    {
        if (!await _authorization.RequireAdministratorAsync()) return;
        var shell = Shell.Current;
        if (!IsDebugBuild || IsTesting || !CrashReporting.IsEnabled || shell?.Window is null) return;
        IsTesting = true;
        try
        {
            if (await shell.DisplayAlertAsync("Тест Firebase Crashlytics",
                "Застосунок навмисно закриється. Після цього відкрийте його знову з інтернетом для надсилання звіту.",
                "Викликати краш", "Скасувати") && await _authorization.RequireAdministratorAsync())
                CrashReporting.TestCrash();
        }
        catch (Exception ex) { _logger.LogError(ex, "Firebase diagnostic crash could not start"); }
        finally { IsTesting = false; }
    }

    public bool IsDebugBuild
    {
        get
        {
#if DEBUG
            return true;
#else
            return false;
#endif
        }
    }

    public bool IsTesting
    {
        get => _isTesting;
        private set
        {
            _isTesting = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsTesting)));
            ((Command)TestTaskExceptionCommand).ChangeCanExecute();
            ((Command)TestFatalExceptionCommand).ChangeCanExecute();
            ((Command)TestFirebaseCrashCommand).ChangeCanExecute();
        }
    }

    private async Task TestExceptionAsync(bool fatal)
    {
        if (!await _authorization.RequireAdministratorAsync()) return;
        var shell = Shell.Current;
        if (!IsDebugBuild || IsTesting || shell?.Window is null)
            return;

        IsTesting = true;
        try
        {
            if (fatal)
            {
                var confirmed = await shell.DisplayAlertAsync("Тест аварійного завершення",
                    "Застосунок навмисно закриється. Збережіть редаговані дані перед тестом. Продовжити?",
                    "Викликати краш", "Скасувати");
                if (confirmed && await _authorization.RequireAdministratorAsync())
                    _diagnostics.TestFatalException();
            }
            else
            {
                var success = await _diagnostics.TestUnobservedTaskAsync();
                if (shell.Window is null || Shell.Current != shell)
                    return;
                await shell.DisplayAlertAsync("Перевірка Task", success
                    ? "Виняток записано в журнал як Error. Застосунок продовжує працювати."
                    : "Подію не підтверджено. Запустіть без відлагоджувача через Ctrl+F5 і повторіть тест.", "OK");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception diagnostic could not complete");
        }
        finally
        {
            IsTesting = false;
        }
    }

    public bool IsDarkTheme
    {
        get => _themeService.SelectedTheme == AppTheme.Dark;
        set
        {
            if (IsDarkTheme == value)
                return;

            _themeService.SetTheme(value ? AppTheme.Dark : AppTheme.Light);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsDarkTheme)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ThemeDescription)));
        }
    }

    public string ThemeDescription => IsDarkTheme ? "Обрано темну тему" : "Обрано світлу тему";

    public event PropertyChangedEventHandler? PropertyChanged;
}
