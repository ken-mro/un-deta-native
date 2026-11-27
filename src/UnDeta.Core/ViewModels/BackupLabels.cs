using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace UnDeta.Core.ViewModels;

/// <summary>機種変更の手順の1つ（番号は 1 から）。</summary>
/// <param name="Number">手順の番号。</param>
/// <param name="Text">手順の文。</param>
public sealed record BackupStep(int Number, string Text)
{
    /// <summary>見た目の番号（「1.」）。</summary>
    public string NumberLabel => Number.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".";

    /// <summary>読み上げ（番号と文を1つに）。</summary>
    public string AccessibleText => NumberLabel + " " + Text;
}

/// <summary>
/// バックアップ画面とホームの催促に出す文字（最後のバックアップ日時・機種変更の手順）。
/// <see cref="BackupViewModel"/> の状態から作り、最後のバックアップ日時が変わったら作り直して通知する。
/// 画面はこれを BindingContext にし、操作は <see cref="Backup"/> のコマンド、固定の文言は <see cref="Texts"/> を使う。
/// </summary>
public sealed class BackupLabels : ObservableObject, IDisposable
{
    private string _lastBackupText;
    private bool _disposed;

    public BackupLabels(BackupViewModel backup, BackupSectionTexts texts)
    {
        ArgumentNullException.ThrowIfNull(backup);
        ArgumentNullException.ThrowIfNull(texts);

        Backup = backup;
        Texts = texts;
        DeviceChangeSteps = Array.AsReadOnly(
            texts.DeviceChangeSteps.Select((text, i) => new BackupStep(i + 1, text)).ToArray());
        _lastBackupText = MakeLastBackupText();
        backup.PropertyChanged += OnBackupChanged;
    }

    public BackupViewModel Backup { get; }

    public BackupSectionTexts Texts { get; }

    /// <summary>機種変更の手順（番号つき、順に）。</summary>
    public IReadOnlyList<BackupStep> DeviceChangeSteps { get; }

    /// <summary>「最後のバックアップ: …」またはまだバックアップしていないこと。</summary>
    public string LastBackupText
    {
        get => _lastBackupText;
        private set => SetProperty(ref _lastBackupText, value);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        Backup.PropertyChanged -= OnBackupChanged;
    }

    private void OnBackupChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BackupViewModel.LastBackupAt) or null or "")
        {
            LastBackupText = MakeLastBackupText();
        }
    }

    private string MakeLastBackupText() =>
        Backup.LastBackupAt is { } at ? Texts.LastBackup(at) : Texts.NeverBackedUp;
}
