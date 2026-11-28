using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace UnDeta.Core.ViewModels;

/// <summary>2列の右の列のタブ。</summary>
public enum HomeTab
{
    /// <summary>月のカレンダー。</summary>
    Calendar = 0,

    /// <summary>これまでの記録（直近1年のヒートマップ）。</summary>
    History = 1,
}

/// <summary>
/// 2列（幅 600 以上）の右の列のタブ「カレンダー｜これまでの記録」（SPEC「折りたたみ端末・大画面・回転」）。
/// 2列ではタブを出して選んだ方だけを出し、1列ではタブを出さずに両方を出す（縦に並べる）。
/// 選んだタブはサイズが変わっても保つ（シングルトンで持つ）。画面は大きさが変わるたびに <see cref="IsTwoColumn"/> を当てるだけ。
/// </summary>
public sealed partial class HomeTabsViewModel : ObservableObject
{
    private static readonly string[] SelectionDependents =
    [
        nameof(Selected), nameof(IsCalendarSelected), nameof(IsHistorySelected),
        nameof(ShowCalendar), nameof(ShowHistory), nameof(CalendarTabHint), nameof(HistoryTabHint),
    ];

    private HomeTab _selected = HomeTab.Calendar;
    private bool _isTwoColumn;

    public HomeTabsViewModel(HomeTabsTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        Texts = texts;
    }

    public HomeTabsTexts Texts { get; }

    /// <summary>選んでいるタブ（最初はカレンダー）。</summary>
    public HomeTab Selected => _selected;

    /// <summary>2列表示か（画面が大きさの判定から当てる）。</summary>
    public bool IsTwoColumn
    {
        get => _isTwoColumn;
        set
        {
            if (SetProperty(ref _isTwoColumn, value))
            {
                OnPropertyChanged(nameof(ShowTabs));
                OnPropertyChanged(nameof(ShowCalendar));
                OnPropertyChanged(nameof(ShowHistory));
            }
        }
    }

    /// <summary>タブを出すか（2列のときだけ）。</summary>
    public bool ShowTabs => IsTwoColumn;

    public bool IsCalendarSelected => Selected == HomeTab.Calendar;

    public bool IsHistorySelected => Selected == HomeTab.History;

    /// <summary>カレンダーを出すか（1列では常に、2列ではカレンダーのタブを選んでいるとき）。</summary>
    public bool ShowCalendar => !IsTwoColumn || IsCalendarSelected;

    /// <summary>これまでの記録を出すか（1列では常に、2列ではそのタブを選んでいるとき）。</summary>
    public bool ShowHistory => !IsTwoColumn || IsHistorySelected;

    /// <summary>カレンダーのタブの読み上げのヒント（「タブ」/「タブ、選択中」）。</summary>
    public string CalendarTabHint => IsCalendarSelected ? Texts.TabSelectedHint : Texts.TabHint;

    /// <summary>これまでの記録のタブの読み上げのヒント。</summary>
    public string HistoryTabHint => IsHistorySelected ? Texts.TabSelectedHint : Texts.TabHint;

    /// <summary>選んでいるタブが変わったとき（画面は開いている吹き出しを閉じる）。</summary>
    public event EventHandler? SelectionChanged;

    [RelayCommand]
    private void SelectCalendar() => Select(HomeTab.Calendar);

    [RelayCommand]
    private void SelectHistory() => Select(HomeTab.History);

    private void Select(HomeTab tab)
    {
        if (_selected == tab)
        {
            return;
        }

        _selected = tab;
        foreach (var name in SelectionDependents)
        {
            OnPropertyChanged(name);
        }

        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }
}
