using System.ComponentModel;
using System.Windows.Input;
using Lab1_Sagayda_2_4.Services;
using Microsoft.Extensions.Logging;

namespace Lab1_Sagayda_2_4.ViewModels;

public sealed class LoginViewModel : INotifyPropertyChanged
{
    private readonly IAuthService _auth;
    private readonly ILogger<LoginViewModel> _logger;
    private string _username = string.Empty;
    private string _password = string.Empty;
    public string Username { get => _username; set { _username = value; Notify(nameof(Username)); ((Command)LoginCommand).ChangeCanExecute(); } }
    public string Password { get => _password; set { _password = value; Notify(nameof(Password)); ((Command)LoginCommand).ChangeCanExecute(); } }
    public bool IsBusy { get; private set; }
    public string ErrorMessage { get; private set; } = string.Empty;
    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    public ICommand LoginCommand { get; }
    public LoginViewModel(IAuthService auth, ILogger<LoginViewModel> logger)
    {
        _auth = auth;
        _logger = logger;
        LoginCommand = new Command(async () => await LoginAsync(),
            () => !IsBusy && !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrEmpty(Password));
    }
    private async Task LoginAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorMessage = string.Empty;
        Refresh();
        try
        {
            if (!await _auth.LoginAsync(Username, Password))
                ErrorMessage = "Неправильний логін або пароль.";
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning("Authentication connection failed: {ErrorType}", ex.GetType().Name);
            ErrorMessage = ex.StatusCode == System.Net.HttpStatusCode.TooManyRequests
                ? "Забагато спроб входу. Зачекайте хвилину й повторіть."
                : "Не вдалося з’єднатися з сервером входу. Перевірте запуск API та HTTPS.";
        }
        catch (OperationCanceledException) { ErrorMessage = "Час очікування сервера минув. Спробуйте ще раз."; }
        catch (Exception ex)
        {
            _logger.LogError("Authentication could not complete: {ErrorType}; stack: {ErrorStack}",
                ex.GetType().Name, ex.StackTrace);
            ErrorMessage = "Не вдалося безпечно зберегти або відкрити сесію. Спробуйте ще раз.";
        }
        finally
        {
            Password = string.Empty;
            IsBusy = false;
            Refresh();
        }
    }
    private void Refresh()
    {
        Notify(nameof(IsBusy)); Notify(nameof(ErrorMessage)); Notify(nameof(HasError));
        ((Command)LoginCommand).ChangeCanExecute();
    }
    private void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    public event PropertyChangedEventHandler? PropertyChanged;
}
