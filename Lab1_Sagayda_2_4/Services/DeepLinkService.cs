using System.Diagnostics;
using Lab1_Sagayda_2_4.ViewModels;

namespace Lab1_Sagayda_2_4.Services;

public class DeepLinkService
{
    private readonly Repositories.IStudentRepository _repository;
    private readonly Queue<Uri> _pendingLinks = new();
    private Shell? _shell;
    private bool _isProcessing;

    public DeepLinkService(Repositories.IStudentRepository repository)
    {
        _repository = repository;
    }

    public void ReceiveLink(Uri uri)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            _pendingLinks.Enqueue(uri);
            _ = ProcessPendingLinksAsync();
        });
    }

    public void SetShellReady(Shell shell)
    {
        _shell = shell;
        _ = ProcessPendingLinksAsync();
    }

    public void ResetShell()
    {
        _shell = null;
        _pendingLinks.Clear();
    }

    private async Task ProcessPendingLinksAsync()
    {
        // Cold-start links wait until the main page and Shell navigation are ready.
        if (_shell is null || _isProcessing)
            return;

        _isProcessing = true;
        try
        {
            while (_shell is not null && _pendingLinks.TryDequeue(out var uri))
            {
                try
                {
                    await OpenStudentAsync(uri);
                }
                catch (Exception ex)
                {
                    // External requests must not terminate the app via an unobserved task.
                    Debug.WriteLine($"[Deep Link] Error: {ex}");
                    try
                    {
                        await _shell.DisplayAlertAsync("Помилка відкриття",
                            "Не вдалося прочитати дані студента. Спробуйте ще раз.", "OK");
                    }
                    catch (Exception alertError)
                    {
                        Debug.WriteLine($"[Deep Link] Alert error: {alertError.Message}");
                    }
                }
            }
        }
        finally
        {
            _isProcessing = false;
        }
    }

    private async Task OpenStudentAsync(Uri uri)
    {
        var shell = _shell!;
        if (!StudentDeepLink.TryGetStudentId(uri, out var id))
        {
            await shell.DisplayAlertAsync("Некоректне посилання",
                "Посилання має містити коректний ідентифікатор студента.", "OK");
            return;
        }

        var student = await _repository.GetByIdAsync(id);
        if (_shell != shell) return;
        if (student is null)
        {
            await shell.DisplayAlertAsync("Студента не знайдено",
                "Цього студента немає у списку на цьому пристрої. Можливо, його видалено.", "OK");
            return;
        }

        if (shell.CurrentPage?.BindingContext is StudentDetailViewModel current
            && current.StudentId == id)
            return;

        // Start from the list so Back and Save return to its ViewModel.
        await shell.GoToAsync("//MainPage");
        await shell.GoToAsync("studentdetail", new ShellNavigationQueryParameters
        {
            { "SelectedStudent", student }
        });
        Debug.WriteLine($"[Deep Link] Opened student: {id}.");
    }
}
