using UnDeta.Core.Services;

namespace UnDeta.App.Services;

/// <summary>OS のダイアログ（MAUI の DisplayAlert / DisplayActionSheet）。文言は呼び出し側が渡す。</summary>
public sealed class MauiDialogService : IDialogService
{
    public Task AlertAsync(string title, string message, string ok) =>
        MainThread.InvokeOnMainThreadAsync(() => CurrentPage().DisplayAlertAsync(title, message, ok));

    public Task<bool> ConfirmAsync(string title, string message, string accept, string cancel) =>
        MainThread.InvokeOnMainThreadAsync(() => CurrentPage().DisplayAlertAsync(title, message, accept, cancel));

    public async Task<int?> ChooseAsync(string title, string cancel, IReadOnlyList<string> options, int? destructiveIndex = null)
    {
        var buttons = ActionSheetChoice.Split(options, destructiveIndex);
        var selected = await MainThread.InvokeOnMainThreadAsync(() =>
            CurrentPage().DisplayActionSheetAsync(title, cancel, buttons.Destruction, [.. buttons.Buttons]));
        return ActionSheetChoice.IndexOf(options, destructiveIndex, cancel, selected);
    }

    private static Page CurrentPage() =>
        Shell.Current?.CurrentPage
        ?? Application.Current?.Windows.FirstOrDefault()?.Page
        ?? throw new InvalidOperationException("No page is available to show a dialog.");
}
