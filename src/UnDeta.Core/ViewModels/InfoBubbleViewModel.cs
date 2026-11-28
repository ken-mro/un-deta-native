using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace UnDeta.Core.ViewModels;

/// <summary>
/// 説明文の「ⓘ」の吹き出し（SPEC「機能」4・5）。ⓘ をタップすると開き、もう一度タップするか外側をタップすると閉じる。
/// 開いたら <see cref="Opened"/> で説明を渡す（画面はそれを読み上げる）。画面は ⓘ と吹き出しをこれにバインドするだけ。
/// </summary>
public sealed partial class InfoBubbleViewModel : ObservableObject
{
    private bool _isOpen;
    private bool _isAvailable = true;

    public InfoBubbleViewModel(string text, string buttonDescription)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(buttonDescription);
        Text = text;
        ButtonDescription = buttonDescription;
    }

    /// <summary>吹き出しの説明文。</summary>
    public string Text { get; }

    /// <summary>ⓘ ボタンの読み上げ（「説明」/「About this」）。</summary>
    public string ButtonDescription { get; }

    /// <summary>吹き出しを開いているか。</summary>
    public bool IsOpen
    {
        get => _isOpen;
        private set
        {
            if (SetProperty(ref _isOpen, value) && value)
            {
                Opened?.Invoke(this, Text);
            }
        }
    }

    /// <summary>ⓘ を出しているか（出していないときは開かない。出さなくしたら閉じる）。</summary>
    public bool IsAvailable
    {
        get => _isAvailable;
        set
        {
            if (SetProperty(ref _isAvailable, value) && !value)
            {
                Close();
            }
        }
    }

    /// <summary>閉じた状態から開いたとき（読み上げる説明文を渡す）。</summary>
    public event EventHandler<string>? Opened;

    public void Open() => IsOpen = IsAvailable;

    public void Close() => IsOpen = false;

    /// <summary>ⓘ のタップ: 閉じていれば開き、開いていれば閉じる。</summary>
    [RelayCommand]
    private void Toggle() => IsOpen = !IsOpen && IsAvailable;
}

/// <summary>
/// 同じ画面の吹き出しのまとまり。開くのは1つだけ（1つ開いたらほかを閉じる）。外側のタップでは <see cref="CloseAll"/>。
/// </summary>
public sealed class InfoBubbleGroup : IDisposable
{
    private readonly InfoBubbleViewModel[] _bubbles;
    private bool _disposed;

    public InfoBubbleGroup(params InfoBubbleViewModel[] bubbles)
    {
        ArgumentNullException.ThrowIfNull(bubbles);
        _bubbles = [.. bubbles];
        foreach (var bubble in _bubbles)
        {
            ArgumentNullException.ThrowIfNull(bubble);
            bubble.Opened += OnOpened;
        }
    }

    /// <summary>どれかが開いているか。</summary>
    public bool AnyOpen => _bubbles.Any(b => b.IsOpen);

    /// <summary>すべて閉じる（吹き出しの外側をタップしたとき）。</summary>
    public void CloseAll()
    {
        foreach (var bubble in _bubbles)
        {
            bubble.Close();
        }
    }

    private void OnOpened(object? sender, string text)
    {
        foreach (var bubble in _bubbles)
        {
            if (!ReferenceEquals(bubble, sender))
            {
                bubble.Close();
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (var bubble in _bubbles)
        {
            bubble.Opened -= OnOpened;
        }
    }
}
