using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using UnDeta.Core.Records;

namespace UnDeta.Core.ViewModels;

/// <summary>
/// ホーム画面に出す文字（今日の日付・今日の状態・前回の「出た」からの日数）。
/// <see cref="HomeViewModel"/> の状態から作り、変わったときだけ通知する。画面はこれを BindingContext にし、
/// 操作は <see cref="Home"/> のコマンドを、固定の文言は <see cref="Texts"/> を使う。
/// </summary>
public sealed class HomeLabels : ObservableObject, IDisposable
{
    private string _todayText;
    private string _statusText;
    private string _sinceText;
    private bool _disposed;

    public HomeLabels(HomeViewModel home, HomeTexts texts)
    {
        ArgumentNullException.ThrowIfNull(home);
        ArgumentNullException.ThrowIfNull(texts);

        Home = home;
        Texts = texts;
        _todayText = MakeTodayText();
        _statusText = MakeStatusText();
        _sinceText = MakeSinceText();
        home.PropertyChanged += OnHomeChanged;
    }

    public HomeViewModel Home { get; }

    public HomeTexts Texts { get; }

    /// <summary>今日の日付。</summary>
    public string TodayText
    {
        get => _todayText;
        private set => SetProperty(ref _todayText, value);
    }

    /// <summary>今日の記録の状態。</summary>
    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    /// <summary>「前回の『出た』から N日」。表示しないときは空文字（<see cref="HomeViewModel.HasDaysSinceLast"/>）。</summary>
    public string SinceText
    {
        get => _sinceText;
        private set => SetProperty(ref _sinceText, value);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        Home.PropertyChanged -= OnHomeChanged;
    }

    private void OnHomeChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(HomeViewModel.Today):
                TodayText = MakeTodayText();
                break;
            case nameof(HomeViewModel.TodayStatus):
                StatusText = MakeStatusText();
                break;
            case nameof(HomeViewModel.DaysSinceLast):
                SinceText = MakeSinceText();
                break;
            case null or "":
                TodayText = MakeTodayText();
                StatusText = MakeStatusText();
                SinceText = MakeSinceText();
                break;
        }
    }

    private string MakeTodayText() => Texts.TodayDate(Home.Today);

    private string MakeStatusText() => Home.TodayStatus switch
    {
        RecordStatus.Done => Texts.StatusDone,
        RecordStatus.Little => Texts.StatusLittle,
        _ => Texts.StatusNone,
    };

    private string MakeSinceText() => Home.DaysSinceLast is { } days ? Texts.DaysSince(days) : string.Empty;
}
