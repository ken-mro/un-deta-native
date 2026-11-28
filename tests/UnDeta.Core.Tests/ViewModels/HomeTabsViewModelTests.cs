using System.ComponentModel;
using System.Globalization;
using UnDeta.Core.Resources.Strings;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.ViewModels;

/// <summary>
/// 2列（幅 600 以上）の右の列のタブ「カレンダー｜これまでの記録」（SPEC「折りたたみ端末・大画面・回転」）。
/// 2列ではタブで片方だけを出し、1列ではタブを出さずに両方を縦に並べる。選んだタブはサイズが変わっても保つ。
/// 読み上げではタブとして、選んでいる方は「選択中」と伝える。
/// </summary>
public sealed class HomeTabsViewModelTests
{
    internal static HomeTabsTexts Texts { get; } = new()
    {
        Calendar = "calendar",
        History = "history",
        TabHint = "tab",
        TabSelectedHint = "tab-selected",
    };

    private static List<string> TrackChanges(INotifyPropertyChanged o)
    {
        var list = new List<string>();
        o.PropertyChanged += (_, e) => list.Add(e.PropertyName ?? "");
        return list;
    }

    [Fact]
    public void One_column_shows_both_without_tabs()
    {
        var tabs = new HomeTabsViewModel(Texts);

        Assert.False(tabs.IsTwoColumn);
        Assert.False(tabs.ShowTabs);
        Assert.True(tabs.ShowCalendar);
        Assert.True(tabs.ShowHistory);
    }

    [Fact]
    public void Two_columns_show_tabs_and_only_the_selected_one_calendar_first()
    {
        var tabs = new HomeTabsViewModel(Texts) { IsTwoColumn = true };

        Assert.True(tabs.ShowTabs);
        Assert.Equal(HomeTab.Calendar, tabs.Selected);
        Assert.True(tabs.ShowCalendar);
        Assert.False(tabs.ShowHistory);
        Assert.True(tabs.IsCalendarSelected);
        Assert.False(tabs.IsHistorySelected);
    }

    [Fact]
    public void Selecting_history_switches_the_shown_section_and_notifies()
    {
        var tabs = new HomeTabsViewModel(Texts) { IsTwoColumn = true };
        var changes = TrackChanges(tabs);

        tabs.SelectHistoryCommand.Execute(null);

        Assert.Equal(HomeTab.History, tabs.Selected);
        Assert.False(tabs.ShowCalendar);
        Assert.True(tabs.ShowHistory);
        Assert.True(tabs.IsHistorySelected);
        foreach (var name in new[] { nameof(HomeTabsViewModel.Selected), nameof(HomeTabsViewModel.ShowCalendar), nameof(HomeTabsViewModel.ShowHistory),
            nameof(HomeTabsViewModel.IsCalendarSelected), nameof(HomeTabsViewModel.IsHistorySelected),
            nameof(HomeTabsViewModel.CalendarTabHint), nameof(HomeTabsViewModel.HistoryTabHint) })
        {
            Assert.Contains(name, changes);
        }

        tabs.SelectCalendarCommand.Execute(null);
        Assert.True(tabs.ShowCalendar);
        Assert.False(tabs.ShowHistory);
    }

    [Fact]
    public void Selecting_the_same_tab_again_does_not_notify()
    {
        var tabs = new HomeTabsViewModel(Texts) { IsTwoColumn = true };
        var changes = TrackChanges(tabs);

        tabs.SelectCalendarCommand.Execute(null);

        Assert.Empty(changes);
    }

    [Fact]
    public void Selected_tab_survives_going_to_one_column_and_back()
    {
        var tabs = new HomeTabsViewModel(Texts) { IsTwoColumn = true };
        tabs.SelectHistoryCommand.Execute(null);

        tabs.IsTwoColumn = false; // 閉じる・回転
        Assert.True(tabs.ShowCalendar);
        Assert.True(tabs.ShowHistory);
        Assert.False(tabs.ShowTabs);

        tabs.IsTwoColumn = true; // 開く
        Assert.Equal(HomeTab.History, tabs.Selected);
        Assert.False(tabs.ShowCalendar);
        Assert.True(tabs.ShowHistory);
    }

    [Fact]
    public void Column_change_notifies_visibility()
    {
        var tabs = new HomeTabsViewModel(Texts);
        var changes = TrackChanges(tabs);

        tabs.IsTwoColumn = true;

        Assert.Contains(nameof(HomeTabsViewModel.ShowTabs), changes);
        Assert.Contains(nameof(HomeTabsViewModel.ShowHistory), changes);
    }

    [Fact]
    public void Tabs_are_announced_as_tabs_with_the_selected_one_marked()
    {
        var tabs = new HomeTabsViewModel(Texts) { IsTwoColumn = true };

        Assert.Equal("calendar", tabs.Texts.Calendar);
        Assert.Equal("history", tabs.Texts.History);
        Assert.Equal("tab-selected", tabs.CalendarTabHint);
        Assert.Equal("tab", tabs.HistoryTabHint);

        tabs.SelectHistoryCommand.Execute(null);

        Assert.Equal("tab", tabs.CalendarTabHint);
        Assert.Equal("tab-selected", tabs.HistoryTabHint);
    }

    [Fact]
    public void Selection_changed_event_fires_only_on_change()
    {
        var tabs = new HomeTabsViewModel(Texts) { IsTwoColumn = true };
        var fired = 0;
        tabs.SelectionChanged += (_, _) => fired++;

        tabs.SelectCalendarCommand.Execute(null);
        tabs.SelectHistoryCommand.Execute(null);

        Assert.Equal(1, fired);
    }

    [Fact]
    public void Constructor_and_texts_reject_null()
    {
        Assert.Throws<ArgumentNullException>(() => new HomeTabsViewModel(null!));
        Assert.Throws<ArgumentNullException>(() => Texts with { Calendar = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { History = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { TabHint = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { TabSelectedHint = null! });
    }

    [Fact]
    public void Texts_are_localized()
    {
        var ja = LocalizedTexts.HomeTabs(new CultureInfo("ja-JP"));
        var en = LocalizedTexts.HomeTabs(new CultureInfo("en-US"));

        Assert.Equal("カレンダー", ja.Calendar);
        Assert.Equal("これまでの記録", ja.History);
        Assert.Equal("タブ", ja.TabHint);
        Assert.Equal("タブ、選択中", ja.TabSelectedHint);
        Assert.Equal("Calendar", en.Calendar);
        Assert.Equal("History", en.History);
        Assert.Equal("Tab", en.TabHint);
        Assert.Equal("Tab, selected", en.TabSelectedHint);
        // タブの名前は各欄の見出しと同じ
        Assert.Equal(LocalizedTexts.CalendarView(new CultureInfo("ja-JP")).SectionTitle, ja.Calendar);
        Assert.Equal(LocalizedTexts.HeatmapSection(new CultureInfo("en-US")).SectionTitle, en.History);
    }

    [Fact]
    public void Heatmap_hint_does_not_say_the_calendar_is_above()
    {
        // 2列ではカレンダーは上ではなく隣のタブなので、位置を言わない
        Assert.DoesNotContain("上の", LocalizedTexts.HeatmapSection(new CultureInfo("ja-JP")).Hint);
        Assert.DoesNotContain("above", LocalizedTexts.HeatmapSection(new CultureInfo("en-US")).Hint);
    }
}
