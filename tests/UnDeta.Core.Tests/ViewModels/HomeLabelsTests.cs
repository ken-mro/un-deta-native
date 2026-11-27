using System.ComponentModel;
using UnDeta.Core.Effects;
using UnDeta.Core.Records;
using UnDeta.Core.Storage;
using UnDeta.Core.Tests.Fakes;
using UnDeta.Core.Tests.Storage;
using UnDeta.Core.Time;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.ViewModels;

/// <summary>
/// ホーム画面に出す文字（SPEC「機能」1〜3、「データは端末内のみ」）。
/// HomeViewModel の状態から、今日の日付・状態・前回からの日数の文字を作り、状態が変わったら通知する。
/// 文言そのものは App が resx から作って <see cref="HomeTexts"/> で渡す。
/// </summary>
public sealed class HomeLabelsTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 11, 27);

    private readonly TempDirectory _dir = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 11, 27, 9, 30, 0, TimeSpan.FromHours(9)));
    private readonly RecordRepository _repo;

    public HomeLabelsTests()
    {
        _repo = new RecordRepository(_dir.File("undeta.db3"), _clock);
        _repo.Initialize();
    }

    public void Dispose() => _dir.Dispose();

    internal static HomeTexts Texts { get; } = new()
    {
        AppTitle = "app-title",
        LocalOnly = "local-only",
        TodayDate = d => "today:" + DateKey.ToKey(d),
        DoneButton = "done",
        DoneDescription = "done-description",
        LittleButton = "little",
        LittleDescription = "little-description",
        StatusNone = "status-none",
        StatusDone = "status-done",
        StatusLittle = "status-little",
        DaysSince = n => "since:" + n,
        UndoToday = "undo-today",
        StorageError = "storage-error",
        CelebrationDone = "celebrate-done",
        CelebrationLittle = "celebrate-little",
    };

    private (HomeViewModel Home, HomeLabels Labels) Create()
    {
        var home = new HomeViewModel(_repo, _clock, new FakeMotionPreferences());
        var labels = new HomeLabels(home, Texts);
        home.Refresh();
        return (home, labels);
    }

    private static List<string> TrackChanges(INotifyPropertyChanged o)
    {
        var names = new List<string>();
        o.PropertyChanged += (_, e) => names.Add(e.PropertyName ?? "");
        return names;
    }

    [Fact]
    public void Constructor_RejectsNull()
    {
        var home = new HomeViewModel(_repo, _clock, new FakeMotionPreferences());
        Assert.Throws<ArgumentNullException>(() => new HomeLabels(null!, Texts));
        Assert.Throws<ArgumentNullException>(() => new HomeLabels(home, null!));
    }

    [Fact]
    public void Exposes_home_and_texts_for_binding()
    {
        var (home, labels) = Create();

        Assert.Same(home, labels.Home);
        Assert.Same(Texts, labels.Texts);
    }

    [Fact]
    public void Before_loading_shows_today_and_not_recorded()
    {
        // 起動直後（DB の初期化前）でも日付は出せる
        var home = new HomeViewModel(new RecordRepository(_dir.File("other.db3"), _clock), _clock, new FakeMotionPreferences());
        var labels = new HomeLabels(home, Texts);

        Assert.Equal("today:2026-11-27", labels.TodayText);
        Assert.Equal("status-none", labels.StatusText);
        Assert.Equal("", labels.SinceText);
    }

    [Fact]
    public void Nothing_recorded()
    {
        var (_, labels) = Create();

        Assert.Equal("today:2026-11-27", labels.TodayText);
        Assert.Equal("status-none", labels.StatusText);
        Assert.Equal("", labels.SinceText);
    }

    [Theory]
    [InlineData(RecordStatus.Done, "status-done")]
    [InlineData(RecordStatus.Little, "status-little")]
    public void Status_text_follows_today_record(RecordStatus status, string expected)
    {
        _repo.Set(Day, status);

        var (_, labels) = Create();

        Assert.Equal(expected, labels.StatusText);
    }

    [Fact]
    public void Since_text_shows_days_from_last_record()
    {
        _repo.Set(Day.AddDays(-3), RecordStatus.Little);

        var (_, labels) = Create();

        Assert.Equal("since:3", labels.SinceText);
    }

    [Fact]
    public void Recording_updates_and_notifies_status_and_since()
    {
        _repo.Set(Day.AddDays(-2), RecordStatus.Done);
        var (home, labels) = Create();
        Assert.Equal("since:2", labels.SinceText);
        var changes = TrackChanges(labels);

        home.RecordDoneCommand.Execute(null);

        Assert.Equal("status-done", labels.StatusText);
        Assert.Equal("", labels.SinceText);
        Assert.Contains(nameof(HomeLabels.StatusText), changes);
        Assert.Contains(nameof(HomeLabels.SinceText), changes);

        changes.Clear();
        home.RecordLittleCommand.Execute(null);
        Assert.Equal("status-little", labels.StatusText);
        Assert.Contains(nameof(HomeLabels.StatusText), changes);

        changes.Clear();
        home.UndoTodayCommand.Execute(null);
        Assert.Equal("status-none", labels.StatusText);
        Assert.Equal("since:2", labels.SinceText);
        Assert.Contains(nameof(HomeLabels.StatusText), changes);
        Assert.Contains(nameof(HomeLabels.SinceText), changes);
    }

    [Fact]
    public void Date_change_updates_and_notifies_today_text()
    {
        var (home, labels) = Create();
        var changes = TrackChanges(labels);

        _clock.Advance(TimeSpan.FromDays(1));
        home.RefreshIfDateChanged();

        Assert.Equal("today:2026-11-28", labels.TodayText);
        Assert.Contains(nameof(HomeLabels.TodayText), changes);
    }

    [Fact]
    public void Unrelated_changes_do_not_notify_texts()
    {
        var (home, labels) = Create();
        var changes = TrackChanges(labels);

        home.Refresh(); // 何も変わらない

        Assert.Empty(changes);
    }

    [Fact]
    public void Dispose_stops_following_home()
    {
        var (home, labels) = Create();
        var changes = TrackChanges(labels);

        labels.Dispose();
        home.RecordDoneCommand.Execute(null);

        Assert.Empty(changes);
        labels.Dispose(); // 2回目も安全
    }

    [Fact]
    public void Texts_reject_null_functions()
    {
        Assert.Throws<ArgumentNullException>(() => Texts with { TodayDate = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { DaysSince = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { StatusDone = null! });
    }

    [Theory]
    [InlineData(false, "celebrate-done", true)]
    [InlineData(true, "celebrate-done", false)]
    public void Recording_done_shows_celebration_effect(bool reduceMotion, string text, bool animated)
    {
        var motion = new FakeMotionPreferences { IsReduceMotionEnabled = reduceMotion };
        var home = new HomeViewModel(_repo, _clock, motion);
        using var labels = new HomeLabels(home, Texts);
        home.Refresh();
        var effects = new List<CelebrationEffect>();
        labels.CelebrationShown += (_, e) => effects.Add(e);

        home.RecordDoneCommand.Execute(null);

        var effect = Assert.Single(effects);
        Assert.Equal(text, effect.Text);
        Assert.Equal(CelebrationKind.Done, effect.Kind);
        Assert.Equal(animated, effect.IsAnimated);
    }

    [Fact]
    public void Recording_little_shows_little_celebration_effect()
    {
        var (home, labels) = Create();
        var effects = new List<CelebrationEffect>();
        labels.CelebrationShown += (_, e) => effects.Add(e);

        home.RecordLittleCommand.Execute(null);

        var effect = Assert.Single(effects);
        Assert.Equal("celebrate-little", effect.Text);
        Assert.Equal(CelebrationKind.Little, effect.Kind);
        Assert.Equal(3, effect.Sparkles.Count);
    }

    [Fact]
    public void Undo_does_not_show_celebration()
    {
        _repo.Set(Day, RecordStatus.Done);
        var (home, labels) = Create();
        var effects = new List<CelebrationEffect>();
        labels.CelebrationShown += (_, e) => effects.Add(e);

        home.UndoTodayCommand.Execute(null);

        Assert.Empty(effects);
    }

    [Fact]
    public void Dispose_stops_celebrations()
    {
        var (home, labels) = Create();
        var effects = new List<CelebrationEffect>();
        labels.CelebrationShown += (_, e) => effects.Add(e);

        labels.Dispose();
        home.RecordDoneCommand.Execute(null);

        Assert.Empty(effects);
    }

    [Fact]
    public void Texts_reject_null_celebrations()
    {
        Assert.Throws<ArgumentNullException>(() => Texts with { CelebrationDone = null! });
        Assert.Throws<ArgumentNullException>(() => Texts with { CelebrationLittle = null! });
    }
}
