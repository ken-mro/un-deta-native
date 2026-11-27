using UnDeta.Core.Time;
using UnDeta.Core.ViewModels;

namespace UnDeta.Core.Tests.ViewModels;

/// <summary>バックアップ画面のテスト用の文言（どの文言が出たかを見分けられるよう、すべて別の値にする）。</summary>
internal static class TestBackupTexts
{
    public static BackupTexts Default { get; } = new()
    {
        ShareTitle = "share-title",
        ErrorTitle = "error-title",
        ExportFailed = "export-failed",
        ShareFailed = "share-failed",
        Ok = "ok",
        PickTitle = "pick-title",
        OpenFailed = "open-failed",
        ValidationFailed = error => "invalid:" + error,
        RestoreSummary = (count, first, last) =>
            $"summary:{count}:{(first is { } f ? DateKey.ToKey(f) : "-")}:{(last is { } l ? DateKey.ToKey(l) : "-")}",
        Overwrite = "overwrite",
        Merge = "merge",
        Cancel = "cancel",
        ConflictSummary = count => "conflicts:" + count,
        PreferIncoming = "prefer-incoming",
        PreferCurrent = "prefer-current",
        SafetyBackupFailed = "safety-failed",
        RestoreFailed = "restore-failed",
        RestoreCompletedTitle = "restored-title",
        RestoreCompleted = "restored",
        PwaStringInvalid = error => "pwa-invalid:" + error,
    };
}
