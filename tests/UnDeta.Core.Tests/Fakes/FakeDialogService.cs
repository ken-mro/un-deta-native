using UnDeta.Core.Services;

namespace UnDeta.Core.Tests.Fakes;

public sealed record DialogAlert(string Title, string Message, string Ok);

public sealed record DialogConfirm(string Title, string Message, string Accept, string Cancel);

public sealed record DialogChoice(string Title, string Cancel, IReadOnlyList<string> Options, int? DestructiveIndex);

/// <summary>
/// テスト用のダイアログ。出たダイアログを記録し、確認・選択には事前に積んだ答えを順に返す。
/// 答えを積んでいないのに確認・選択が出たら <see cref="InvalidOperationException"/>（想定外のダイアログ）。
/// </summary>
public sealed class FakeDialogService : IDialogService
{
    private readonly Queue<bool> confirmAnswers = new();
    private readonly Queue<int?> choiceAnswers = new();

    public List<DialogAlert> Alerts { get; } = new();

    public List<DialogConfirm> Confirms { get; } = new();

    public List<DialogChoice> Choices { get; } = new();

    /// <summary>まだ使われていない答えがあるか（テストの最後に false を確かめると、出るはずのダイアログが出なかったことに気づける）。</summary>
    public bool HasPendingAnswers => confirmAnswers.Count > 0 || choiceAnswers.Count > 0;

    public void EnqueueConfirm(bool answer) => confirmAnswers.Enqueue(answer);

    /// <summary>選択肢の添字、またはキャンセルの null を積む。</summary>
    public void EnqueueChoice(int? answer) => choiceAnswers.Enqueue(answer);

    public Task AlertAsync(string title, string message, string ok)
    {
        Alerts.Add(new DialogAlert(title, message, ok));
        return Task.CompletedTask;
    }

    public Task<bool> ConfirmAsync(string title, string message, string accept, string cancel)
    {
        Confirms.Add(new DialogConfirm(title, message, accept, cancel));
        if (!confirmAnswers.TryDequeue(out var answer))
        {
            throw new InvalidOperationException($"想定外の確認ダイアログ: {title}");
        }

        return Task.FromResult(answer);
    }

    public Task<int?> ChooseAsync(string title, string cancel, IReadOnlyList<string> options, int? destructiveIndex = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Count == 0)
        {
            throw new ArgumentException("選択肢がない", nameof(options));
        }

        if (destructiveIndex is { } d && (d < 0 || d >= options.Count))
        {
            throw new ArgumentOutOfRangeException(nameof(destructiveIndex));
        }

        Choices.Add(new DialogChoice(title, cancel, options.ToArray(), destructiveIndex));
        if (!choiceAnswers.TryDequeue(out var answer))
        {
            throw new InvalidOperationException($"想定外の選択ダイアログ: {title}");
        }

        if (answer is { } a && (a < 0 || a >= options.Count))
        {
            throw new InvalidOperationException($"積んだ答え {a} が選択肢の範囲外");
        }

        return Task.FromResult(answer);
    }
}
