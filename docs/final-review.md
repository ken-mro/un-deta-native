# 最終レビュー: SPEC.md と実装・テストの照合表

SPEC.md の各項目を、実装（`src/`）とテスト（`tests/UnDeta.Core.Tests/`）・`scripts/verify.sh`・スクリーンショット（`docs/screenshots/`）と1つずつ照合した結果です（2026-11-28）。

判定の言葉:
- **満たす** … 実装があり、テスト・verify.sh・スクリーンショットのどれかで確認済み
- **満たす（実機確認は人間）** … 実装とテストはあるが、実機・シミュレータの操作が必要な確認が残る（`HUMAN_TODO.md` に記載）
- **人間の判断** … 仕様の解釈や公開に関わる判断が必要（`HUMAN_TODO.md` に記載）

照合の中で見つかった未実装は1つ: カレンダーのマスの押せる範囲が、すき間と今日の外枠の余白のぶん小さく、幅 390pt の iPhone でも約 36pt だった。PLAN.md の「7. 仕上げ」にタスクを追記し、すき間と外枠も押せる範囲に含めるよう直した（`src/UnDeta.Core/Layout/CalendarTapTarget.cs`、確認 `docs/screenshots/calendar-tap-target-android.png`）。

再確認（2026-11-28）: 上の修正の後に SPEC.md の全項目を改めて照合し、新たな未実装はなかった。`bash scripts/verify.sh` は全体で PASS。

## コンセプト

| SPEC 項目 | 判定 | 実装 | テスト・確認 |
|--|--|--|--|
| 1タップで記録する日記アプリ | 満たす | `src/UnDeta.Core/ViewModels/HomeViewModel.cs`、`src/UnDeta.App/MainPage.xaml` | `tests/UnDeta.Core.Tests/ViewModels/HomeViewModelTests.cs` |
| 記録は「出た」「ちょっと出た」のみ（「出てない」は記録しない） | 満たす | `src/UnDeta.Core/Records/RecordStatus.cs` | `tests/UnDeta.Core.Tests/Records/RecordStatusTests.cs` |
| PWA 版の SVG のキャラクターボタン | 満たす | `src/UnDeta.Core/Characters/CharacterShapes.cs`、`src/UnDeta.App/Controls/PooView.cs` | `tests/UnDeta.Core.Tests/Characters/PooCharacterTests.cs`、`tests/UnDeta.Core.Tests/Characters/SvgPathTests.cs` |
| 効能をうたわない（日英） | 満たす | resx・規約・ストアの下書き | verify.sh の効能表現の検査、`tests/UnDeta.Core.Tests/Store/StoreDraftsTests.cs`、`tests/UnDeta.Core.Tests/Docs/ReadmeTests.cs` |
| UI は日本語と英語 | 満たす | `src/UnDeta.Core/Resources/Strings/AppResources.resx`、`src/UnDeta.Core/Resources/Strings/AppResources.ja.resx` | `tests/UnDeta.Core.Tests/Resources/AppResourcesTests.cs` |

## 技術方針

| SPEC 項目 | 判定 | 実装 | テスト・確認 |
|--|--|--|--|
| .NET 10（global.json で固定）、iOS 15 以上・Android API 24 以上 | 満たす | `global.json`、`src/UnDeta.App/UnDeta.App.csproj` | `tests/UnDeta.Core.Tests/Docs/ReadmeTests.cs`（SDK 版・対象 OS の一致） |
| Core / App / Tests の構成、Core は MAUI を参照しない | 満たす | `src/UnDeta.Core/UnDeta.Core.csproj` | `tests/UnDeta.Core.Tests/SkeletonTests.cs`、verify.sh |
| CommunityToolkit.Mvvm、OS 機能はインターフェースで注入 | 満たす | `src/UnDeta.Core/Services/`、`src/UnDeta.App/Services/` | `tests/UnDeta.Core.Tests/Services/ServiceContractsTests.cs`、`tests/UnDeta.Core.Tests/Fakes/` |
| コンパイル済みバインディング（x:DataType） | 満たす | 各 XAML | ビルド（XC0022/XC0023/XC0025 はエラー扱い） |
| 依存は Directory.Packages.props の5パッケージだけ | 満たす | `Directory.Packages.props` | verify.sh の許可リスト検査 |
| 外部通信なし（INTERNET 権限なし・ネットワーク API なし・解析 SDK なし） | 満たす | `src/UnDeta.App/Platforms/Android/AndroidManifest.xml` | `tests/UnDeta.Core.Tests/Legal/LegalImplementationConsistencyTests.cs`、verify.sh |
| ユーザーがタップしたリンクだけ OS のブラウザ／メールで開く、WebView は同梱 HTML のみ | 満たす | `src/UnDeta.App/Services/MauiLauncherService.cs`、`src/UnDeta.App/LegalPage.xaml.cs`、`src/UnDeta.Core/Legal/LegalLinkPolicy.cs` | `tests/UnDeta.Core.Tests/Legal/LegalLinkPolicyTests.cs`、`tests/UnDeta.Core.Tests/Security/SourceSecurityTests.cs` |
| 「このアプリについて」に「データはこの端末の中だけに保存されます」（ホームには出さない） | 満たす | resx の About_LocalOnly、`src/UnDeta.App/AboutPage.xaml` | `tests/UnDeta.Core.Tests/Layout/HomeNoticeTests.cs`、`docs/screenshots/about-light-android.png`、`docs/screenshots/home-no-notice-ja-android.png` |
| 日付の境界はローカル時刻、開いたまま日付が変わったとき・復帰時に更新 | 満たす | `src/UnDeta.Core/Time/DateChangeSchedule.cs`、`src/UnDeta.App/App.xaml.cs` | `tests/UnDeta.Core.Tests/Time/DateChangeScheduleTests.cs`、`tests/UnDeta.Core.Tests/Startup/AppSessionTests.cs`、`docs/screenshots/date-after-midnight-android.png` |

## データ

| SPEC 項目 | 判定 | 実装 | テスト・確認 |
|--|--|--|--|
| SQLite、AppDataDirectory/undeta.db3 | 満たす | `src/UnDeta.Core/Startup/AppPaths.cs`、`src/UnDeta.Core/Storage/RecordRepository.cs` | `tests/UnDeta.Core.Tests/Startup/AppSessionTests.cs` |
| user_version（現在 1）と移行の仕組み | 満たす | `src/UnDeta.Core/Storage/SchemaMigrator.cs` | `tests/UnDeta.Core.Tests/Storage/SchemaMigratorTests.cs` |
| records（CHECK status IN (1,3)）と meta のスキーマ | 満たす | `src/UnDeta.Core/Storage/RecordRepository.cs` | `tests/UnDeta.Core.Tests/Storage/RecordRepositoryTests.cs` |
| 状態値 0/1/3、旧値 2 は未記録として捨てる | 満たす | `src/UnDeta.Core/Records/RecordStatuses.cs` | `tests/UnDeta.Core.Tests/Records/RecordStatusTests.cs` |
| SQL はパラメータ化、書き込みはトランザクション | 満たす | `src/UnDeta.Core/Storage/RecordRepository.cs` | `tests/UnDeta.Core.Tests/Security/SourceSecurityTests.cs`、`tests/UnDeta.Core.Tests/Storage/RecordImportApplyTests.cs` |
| 記録データをログに出さない | 満たす | ログ API を使わない | `tests/UnDeta.Core.Tests/Security/SourceSecurityTests.cs` |

## 機能

| SPEC 項目 | 判定 | 実装 | テスト・確認 |
|--|--|--|--|
| 1. 今日の日付（言語に合わせた表記） | 満たす | `src/UnDeta.Core/Formatting/DisplayFormat.cs` | `tests/UnDeta.Core.Tests/Formatting/DisplayFormatTests.cs` |
| 1. 大きな「出た」・小さめの「ちょっと出た」のキャラクターボタン、押すと縮む | 満たす | `src/UnDeta.App/MainPage.xaml`、`src/UnDeta.App/Controls/PooView.cs` | `docs/screenshots/home-pressed-android.png` |
| 1. 押したときの演出（「すっきり！」／「ちょっとすっきり」） | 満たす | `src/UnDeta.Core/Effects/CelebrationEffect.cs` | `tests/UnDeta.Core.Tests/Effects/CelebrationEffectTests.cs`、`docs/screenshots/celebration-done-android.png` |
| 1. 視差効果を減らす／アニメーションを削除で演出を控えめに | 満たす | `src/UnDeta.App/Services/MotionPreferences.cs`、`src/UnDeta.Core/Services/ReduceMotion.cs` | `tests/UnDeta.Core.Tests/Services/ReduceMotionTests.cs`、`docs/screenshots/celebration-reduced-android.png` |
| 2. 今日の記録の状態表示と「今日の記録を取り消す」 | 満たす | `src/UnDeta.Core/ViewModels/HomeViewModel.cs` | `tests/UnDeta.Core.Tests/ViewModels/HomeViewModelTests.cs` |
| 3. 「前回の『出た』から N日」（since.js と同じ仕様） | 満たす | `src/UnDeta.Core/Records/SinceLastDone.cs` | `tests/UnDeta.Core.Tests/Records/SinceLastDoneTests.cs` |
| 4. 月の見出し・その月の「出た N日（ちょっと M日）」 | 満たす | `src/UnDeta.Core/ViewModels/CalendarLabels.cs` | `tests/UnDeta.Core.Tests/ViewModels/CalendarLabelsTests.cs` |
| 4. 前後の月へ移動（今月より先へは進めない）、日曜始まり | 満たす | `src/UnDeta.Core/Calendar/MonthCalendar.cs` | `tests/UnDeta.Core.Tests/Calendar/MonthCalendarTests.cs`、`tests/UnDeta.Core.Tests/ViewModels/CalendarViewModelTests.cs` |
| 4. 「出た」は塗り、「ちょっと出た」は薄い塗り＋枠、今日を強調、未来は押せない | 満たす | `src/UnDeta.Core/Theme/CalendarCellAppearance.cs` | `tests/UnDeta.Core.Tests/Theme/CalendarCellAppearanceTests.cs`、`docs/screenshots/calendar-light-android.png` |
| 4. 日付をタップしてその日の記録シート（下から出る。見出しは日付、ホームと同じキャラクターボタン、記録済みの強調、記録を消す／キャンセル、ホームと同じ演出の後に閉じてマスが弾む、動きを減らす設定では控えめ） | 満たす（実機確認は人間） | `src/UnDeta.Core/ViewModels/DayRecordSheetViewModel.cs`、`src/UnDeta.Core/ViewModels/CalendarViewModel.cs`、`src/UnDeta.App/DayRecordSheetPage.xaml` | `tests/UnDeta.Core.Tests/ViewModels/DayRecordSheetViewModelTests.cs`、`tests/UnDeta.Core.Tests/ViewModels/CalendarViewModelTests.cs`、`tests/UnDeta.Core.Tests/Layout/DayRecordSheetXamlTests.cs`、`docs/screenshots/day-sheet-recorded-android.png`。iOS の画面は未確認（HUMAN_TODO） |
| 4. 記録がある日は日付の数字の下にホームと同じキャラクターを小さく出す（「出た」は大きめ・「ちょっと出た」は小さめ、塗り分けは残す、外枠・押せる範囲は変えない。SPEC 4. に追記済み） | 満たす（実機確認は人間） | `src/UnDeta.Core/Theme/CalendarCellIcon.cs`、`src/UnDeta.App/Controls/CalendarView.xaml.cs` | `tests/UnDeta.Core.Tests/Theme/CalendarCellIconTests.cs`、`docs/screenshots/calendar-icons-ja-android.png`、`docs/screenshots/calendar-icons-font-large-ja-android.png`。iOS の画面は未確認（HUMAN_TODO） |
| 4. 「まとめて記録」（見出し付近のボタンで入り、出た／ちょっと出たの選択と完了。タップで記録・解除、なぞってまとめて記録（なぞり始めのマスで記録か解除かを決める）、未来は対象外、なぞる間はスクロールしない、変わったマスが弾む、読み上げでもタップで記録・解除。SPEC 4. に追記済み） | 満たす（実機確認は人間） | `src/UnDeta.Core/ViewModels/CalendarViewModel.cs`、`src/UnDeta.Core/ViewModels/CalendarLabels.cs`、`src/UnDeta.App/Controls/CalendarView.xaml`、`src/UnDeta.App/Controls/CalendarPaintSurface.cs` | `tests/UnDeta.Core.Tests/ViewModels/CalendarBulkModeTests.cs`、`tests/UnDeta.Core.Tests/ViewModels/CalendarBulkLabelsTests.cs`、`tests/UnDeta.Core.Tests/Layout/CalendarBulkXamlTests.cs`、`docs/screenshots/calendar-bulk-ja-android.png`。iOS の画面と TalkBack / VoiceOver での操作は未確認（HUMAN_TODO） |
| 4. マスは 44pt（iOS）／48dp（Android）以上 | 人間の判断 | `src/UnDeta.Core/Layout/CalendarTapTarget.cs`、`src/UnDeta.App/Controls/CalendarView.xaml.cs` | `tests/UnDeta.Core.Tests/Layout/CalendarTapTargetTests.cs`（高さ 58、幅は 390pt で約 45pt・411dp で約 48dp）。幅は7等分のため 375pt 以下・360dp 以下の端末では下回る（HUMAN_TODO） |
| 4・5. 説明文は「ⓘ」の吹き出し（まとめて記録の使い方はモード中だけ見出しの右の ⓘ、「これまでの記録」の説明も ⓘ。タップで開閉、外側のタップで閉じる、重ねて表示し下をずらさない、読み上げは「説明」ボタンで開くと説明を読む） | 満たす | `src/UnDeta.Core/ViewModels/InfoBubbleViewModel.cs`、`src/UnDeta.Core/Layout/InfoBubblePlacement.cs`、`src/UnDeta.App/Controls/InfoBubble.xaml`、`src/UnDeta.App/Controls/InfoButton.xaml`、`src/UnDeta.App/Controls/OverlayLayout.cs` | `tests/UnDeta.Core.Tests/ViewModels/InfoBubbleTests.cs`、`tests/UnDeta.Core.Tests/Layout/InfoBubbleXamlTests.cs`、`docs/screenshots/info-bubble-calendar-ja-android.png`、`docs/screenshots/info-bubble-heatmap-ja-android.png`、`docs/screenshots/info-bubble-calendar-dark-ja-android.png`、`docs/screenshots/info-bubble-calendar-font-large-ja-android.png` |
| 5. 1年（1月〜12月）ごとのヒートマップ（見るだけ。最初は今年、‹ ›「YYYY年」で切り替え、戻れるのはいちばん古い記録の年まで・今年より先へは進めない、今年の未来の日は薄く、表示中の年の「出た N日（ちょっと M日）」、2列のタブ切り替え・サイズ変更でも年を保つ、復元で古い年がなくなったら詰める） | 満たす | `src/UnDeta.Core/Heatmap/YearHeatmap.cs`、`src/UnDeta.Core/ViewModels/HeatmapViewModel.cs`、`src/UnDeta.Core/ViewModels/HeatmapLabels.cs`、`src/UnDeta.Core/Theme/HeatmapScrollAnchor.cs`、`src/UnDeta.Core/Storage/RecordRepository.cs`（GetOldestDate）、`src/UnDeta.App/Controls/HeatmapView.xaml` | `tests/UnDeta.Core.Tests/Heatmap/YearHeatmapTests.cs`、`tests/UnDeta.Core.Tests/ViewModels/HeatmapViewModelTests.cs`、`tests/UnDeta.Core.Tests/Theme/HeatmapScrollAnchorTests.cs`、`tests/UnDeta.Core.Tests/Layout/HeatmapYearXamlTests.cs`、`docs/screenshots/heatmap-year-current-ja-android.png`、`docs/screenshots/heatmap-year-past-ja-android.png`、`docs/screenshots/heatmap-year-two-column-ja-android.png`。iOS は未確認（HUMAN_TODO） |
| 5. 読み上げ用のまとめ「YYYY年に『出た』日: N日（ちょっと M日）」（英語は単数／複数を書き分け） | 満たす | `src/UnDeta.Core/ViewModels/HeatmapLabels.cs`、`src/UnDeta.Core/Resources/Strings/LocalizedTexts.cs` | `tests/UnDeta.Core.Tests/ViewModels/HeatmapLabelsTests.cs`、`tests/UnDeta.Core.Tests/Resources/LocalizedTextsTests.cs` |
| 5. 凡例は「出た」「ちょっと出た」「未記録」 | 満たす | `src/UnDeta.Core/ViewModels/HeatmapLabels.cs` | `tests/UnDeta.Core.Tests/ViewModels/HeatmapLabelsTests.cs` |
| 6. ダークモード（OS に追従、PWA 版の色） | 満たす | `src/UnDeta.Core/Theme/AppPalette.cs`、`src/UnDeta.App/Resources/Styles/Colors.xaml` | `tests/UnDeta.Core.Tests/Theme/AppPaletteTests.cs`、`docs/screenshots/theme-dark-android.png` |
| 7. このアプリについて（規約・ポリシー、問い合わせ、バージョン、端末内だけ） | 満たす | `src/UnDeta.Core/ViewModels/AboutViewModel.cs`、`src/UnDeta.App/AboutPage.xaml` | `tests/UnDeta.Core.Tests/ViewModels/AboutViewModelTests.cs`、`docs/screenshots/about-light-android.png` |

## バックアップ（DB の ZIP）

| SPEC 項目 | 判定 | 実装 | テスト・確認 |
|--|--|--|--|
| 書き出しを OS の共有シートで渡す | 満たす | `src/UnDeta.App/Services/MauiFileShareService.cs`、`src/UnDeta.Core/ViewModels/BackupViewModel.cs` | `tests/UnDeta.Core.Tests/ViewModels/BackupViewModelTests.cs`、`docs/screenshots/backup-share-android.png` |
| 実際に「ファイル」／ドライブへ保存できること | 満たす（実機確認は人間） | 同上 | HUMAN_TODO（エミュレータに保存先アプリなし） |
| ファイル名 undeta-backup-YYYYMMDD-HHmmss.zip（ローカル時刻） | 満たす | `src/UnDeta.Core/Backup/BackupFormat.cs` | `tests/UnDeta.Core.Tests/Backup/BackupExporterTests.cs` |
| 中身は manifest.json と undeta.db3 の2つ、manifest の項目 | 満たす | `src/UnDeta.Core/Backup/BackupManifest.cs`、`src/UnDeta.Core/Backup/BackupExporter.cs` | `tests/UnDeta.Core.Tests/Backup/BackupExporterTests.cs` |
| DB は VACUUM INTO のスナップショット | 満たす | `src/UnDeta.Core/Storage/RecordRepository.cs` | `tests/UnDeta.Core.Tests/Backup/BackupExporterTests.cs` |
| 一時ファイルは CacheDirectory、共有後または次回起動時に消す | 満たす | `src/UnDeta.Core/Backup/BackupExporter.cs`、`src/UnDeta.Core/Startup/AppSession.cs` | `tests/UnDeta.Core.Tests/ViewModels/BackupViewModelTests.cs`、`tests/UnDeta.Core.Tests/Startup/AppSessionTests.cs` |
| 成功したら last_backup_at を更新 | 満たす | `src/UnDeta.Core/Backup/BackupExporter.cs` | `tests/UnDeta.Core.Tests/Backup/BackupExporterTests.cs` |
| 復元: FilePicker で選ぶ | 満たす | `src/UnDeta.App/Services/MauiFilePickerService.cs` | `tests/UnDeta.Core.Tests/ViewModels/BackupViewModelRestoreTests.cs`、`docs/screenshots/backup-picker-android.png` |
| ZIP として読める・20MB 以下 | 満たす | `src/UnDeta.Core/Backup/BackupReader.cs` | `tests/UnDeta.Core.Tests/Backup/BackupReaderTests.cs` |
| エントリは2つだけ、`..`・パス区切りの拒否、エントリ名を展開先に使わない | 満たす | `src/UnDeta.Core/Backup/BackupReader.cs` | `tests/UnDeta.Core.Tests/Backup/BackupReaderTests.cs` |
| 展開サイズの上限（64KB / 50MB）を読みながら打ち切る | 満たす | `src/UnDeta.Core/Backup/BackupReader.cs` | `tests/UnDeta.Core.Tests/Backup/BackupReaderTests.cs` |
| format / formatVersion、未知の版は「アプリを最新に」 | 満たす | `src/UnDeta.Core/Backup/BackupManifest.cs` | `tests/UnDeta.Core.Tests/Backup/BackupReaderTests.cs`、`tests/UnDeta.Core.Tests/Resources/LocalizedTextsTests.cs` |
| SHA-256 とサイズの一致 | 満たす | `src/UnDeta.Core/Backup/BackupReader.cs` | `tests/UnDeta.Core.Tests/Backup/BackupReaderTests.cs` |
| 読み取り専用で integrity_check・user_version・列の検証 | 満たす | `src/UnDeta.Core/Backup/BackupDatabaseReader.cs` | `tests/UnDeta.Core.Tests/Backup/BackupDatabaseReaderTests.cs` |
| 全行の日付・状態の検証（2 は捨てる、それ以外は拒否） | 満たす | `src/UnDeta.Core/Backup/BackupDatabaseReader.cs` | `tests/UnDeta.Core.Tests/Backup/BackupDatabaseReaderTests.cs` |
| 内容（件数・最初と最後の日付）を見せて上書き／統合、衝突の確認 | 満たす | `src/UnDeta.Core/ViewModels/BackupViewModel.cs`、`src/UnDeta.Core/Records/ImportMerge.cs` | `tests/UnDeta.Core.Tests/ViewModels/BackupViewModelRestoreTests.cs`、`tests/UnDeta.Core.Tests/Records/ImportMergeTests.cs` |
| 適用前に backups/before-restore.zip（最新1つ）へ退避、1つのトランザクションで適用 | 満たす | `src/UnDeta.Core/Backup/BackupRestorer.cs` | `tests/UnDeta.Core.Tests/Backup/BackupRestorerTests.cs` |
| PWA 版の文字列からの引っ越し（テストベクタで互換性） | 満たす | `src/UnDeta.Core/Backup/PwaBackupString.cs` | `tests/UnDeta.Core.Tests/Backup/PwaBackupStringTests.cs`、`tests/UnDeta.Core.Tests/ViewModels/BackupViewModelPwaStringTests.cs` |
| 30日たったら催促（記録1件以上のみ） | 満たす | `src/UnDeta.Core/Backup/BackupReminder.cs` | `tests/UnDeta.Core.Tests/Backup/BackupReminderTests.cs`、`docs/screenshots/backup-reminder-android.png` |
| 機種変更の手順の表示 | 満たす | resx の BackupSection_DeviceChange* | `docs/screenshots/backup-steps-android.png` |
| 機種変更の流れを実機で通す | 満たす（実機確認は人間） | 同上 | HUMAN_TODO |
| OS のバックアップは既定のまま、その扱いをポリシーに書く | 満たす | `src/UnDeta.App/Platforms/Android/AndroidManifest.xml` | `tests/UnDeta.Core.Tests/Legal/LegalImplementationConsistencyTests.cs`（含めない場合の判断は HUMAN_TODO） |

## 折りたたみ端末・大画面・回転

| SPEC 項目 | 判定 | 実装 | テスト・確認 |
|--|--|--|--|
| 幅で3段階（Compact / Medium / Expanded）を Core の純粋関数で判定 | 満たす | `src/UnDeta.Core/Layout/AdaptiveLayout.cs` | `tests/UnDeta.Core.Tests/Layout/AdaptiveLayoutTests.cs` |
| Compact 1列の並び順（今日・ボタン・N日・カレンダー・ヒートマップ・導線） | 満たす | `src/UnDeta.Core/Layout/HomeLayoutPlan.cs` | `tests/UnDeta.Core.Tests/Layout/HomeLayoutPlanTests.cs`、`docs/screenshots/phone-compact-ja-android.png` |
| Medium・Expanded 同じ幅の2列、すき間 24 以上。左にホームとバックアップ・このアプリについての導線 | 満たす | `src/UnDeta.Core/Layout/HomeLayoutPlan.cs`、`src/UnDeta.App/MainPage.xaml.cs` | `tests/UnDeta.Core.Tests/Layout/HomeLayoutPlanTests.cs`、`tests/UnDeta.Core.Tests/Layout/AdaptiveLayoutXamlTests.cs`、`docs/screenshots/fold-two-column-calendar-ja-android.png`、`docs/screenshots/iphone-duo-inner-two-column-ios.png` |
| 2列の右はタブ「カレンダー｜これまでの記録」で切り替え（選択中を強調、読み上げはタブと選択中、サイズが変わっても保つ。600〜840 ではマスが 48dp を下回ってよい） | 満たす | `src/UnDeta.Core/ViewModels/HomeTabsViewModel.cs`、`src/UnDeta.App/MainPage.xaml` | `tests/UnDeta.Core.Tests/ViewModels/HomeTabsViewModelTests.cs`、`tests/UnDeta.Core.Tests/Layout/CalendarTapTargetTests.cs`、`docs/screenshots/fold-two-column-heatmap-ja-android.png`、`docs/screenshots/fold-two-column-bulk-ja-android.png`、`docs/screenshots/fold-landscape-expanded-heatmap-ja-android.png` |
| 高さ < 480 の横向きでボタンを横に並べる | 満たす | `src/UnDeta.Core/Layout/AdaptiveLayout.cs` | `tests/UnDeta.Core.Tests/Layout/AdaptiveLayoutTests.cs`、`docs/screenshots/adaptive-short-landscape-android.png` |
| 実行中のサイズ変化に状態を保って追従 | 満たす | `src/UnDeta.App/MainPage.xaml.cs` | `tests/UnDeta.Core.Tests/Layout/SizeChangeStateTests.cs`、`docs/screenshots/resize-foldopen-android.png` |
| Android の ConfigurationChanges・ResizeableActivity・向きを固定しない | 満たす | `src/UnDeta.App/Platforms/Android/MainActivity.cs` | `tests/UnDeta.Core.Tests/Layout/PlatformWindowSettingsTests.cs` |
| iOS の UIRequiresFullScreen なし、iPhone 縦横・iPad 4方向 | 満たす | `src/UnDeta.App/Platforms/iOS/Info.plist` | `tests/UnDeta.Core.Tests/Layout/PlatformWindowSettingsTests.cs` |
| 固定の幅・高さでレイアウトしない、幅 320〜1400・文字サイズ 200% | 満たす（実機確認は人間） | 各 XAML | `tests/UnDeta.Core.Tests/Layout/AdaptiveLayoutXamlTests.cs`、`docs/screenshots/a11y-font200-home-android.png`（iPhone 横向き・iPad 分割は HUMAN_TODO） |
| セーフエリアを守る | 満たす | `src/UnDeta.Core/Layout/SafeAreaPolicy.cs` | `tests/UnDeta.Core.Tests/Layout/SafeAreaTests.cs`、`docs/screenshots/safearea-landscape-android.png` |
| iPhone Duo（外画面・内画面・半開き）、iPad の分割表示・Stage Manager | 満たす（実機確認は人間） | 同上 | `tests/UnDeta.Core.Tests/Layout/DeviceMatrixScreenshotTests.cs`（シミュレータで操作できず HUMAN_TODO） |

## 多言語（日本語・英語）

| SPEC 項目 | 判定 | 実装 | テスト・確認 |
|--|--|--|--|
| 表示文字列は Core の resx（XAML・C# に直書きしない） | 満たす | `src/UnDeta.Core/Resources/Strings/AppResources.resx` | verify.sh の直書き検査、`tests/UnDeta.Core.Tests/Resources/LocalizedTextsTests.cs` |
| 強い型付けクラスを MSBuild のメタデータで生成 | 満たす | `src/UnDeta.Core/UnDeta.Core.csproj` | ビルド、`tests/UnDeta.Core.Tests/Resources/AppResourcesTests.cs` |
| 端末の言語で切り替え、CFBundleLocalizations、Android 13 のアプリごとの言語 | 満たす | `src/UnDeta.App/Platforms/iOS/Info.plist`、`src/UnDeta.App/Platforms/Android/Resources/xml/locales_config.xml` | `tests/UnDeta.Core.Tests/Resources/IosLocalizationTests.cs`、`tests/UnDeta.Core.Tests/Resources/AndroidLocalizationTests.cs` |
| アプリ名（うん、出た。／Un-deta） | 満たす | `src/UnDeta.App/Platforms/Android/Resources/values-ja/strings.xml`、`src/UnDeta.App/Platforms/iOS/Resources/ja.lproj/InfoPlist.strings` | 同上（ランチャーで省略される件の判断は HUMAN_TODO） |
| 日付・月・曜日の表記、英語の単数・複数 | 満たす | `src/UnDeta.Core/Formatting/DisplayFormat.cs` | `tests/UnDeta.Core.Tests/Formatting/DisplayFormatTests.cs` |
| 2つの resx のキー一致・言語別に引ける | 満たす | resx | `tests/UnDeta.Core.Tests/Resources/AppResourcesTests.cs` |
| 英語・日本語の実機表示 | 満たす（実機確認は人間） | resx | `tests/UnDeta.Core.Tests/Resources/LocalizationScreenshotTests.cs`、`docs/screenshots/l10n-device-ja-home-android.png`（iOS の下の方は HUMAN_TODO） |

## 利用規約・プライバシーポリシー

| SPEC 項目 | 判定 | 実装 | テスト・確認 |
|--|--|--|--|
| 日英の HTML を同梱してオフライン表示（言語で切り替え） | 満たす | `src/UnDeta.App/Resources/Raw/legal/`、`src/UnDeta.Core/Legal/LegalDocument.cs` | `tests/UnDeta.Core.Tests/Legal/LegalDocumentsTests.cs`、`tests/UnDeta.Core.Tests/ViewModels/LegalPageViewModelTests.cs` |
| 外部資源なし・インラインのスタイル・ダークでも読める | 満たす | 同上 | `tests/UnDeta.Core.Tests/Legal/LegalImplementationConsistencyTests.cs`、`docs/screenshots/legal-privacy-dark-android.png` |
| 英語版に「日本語版が正本」、運営者 ken_mro・問い合わせ先、制定日 | 満たす | 同上 | `tests/UnDeta.Core.Tests/Legal/TermsContentTests.cs`、`tests/UnDeta.Core.Tests/Legal/PrivacyContentTests.cs` |
| 利用規約の必須項目（医療機器でない・免責・禁止事項・変更・準拠法） | 満たす | `src/UnDeta.App/Resources/Raw/legal/terms.ja.html` | `tests/UnDeta.Core.Tests/Legal/TermsContentTests.cs` |
| プライバシーポリシーの必須項目（収集しない・端末内・配信元・OS バックアップ等） | 満たす | `src/UnDeta.App/Resources/Raw/legal/privacy.ja.html` | `tests/UnDeta.Core.Tests/Legal/PrivacyContentTests.cs` |
| 規約・ポリシーの内容の確定（法的確認・制定日） | 人間の判断 | 同上 | HUMAN_TODO |
| 実装と矛盾しない | 満たす | 同上 | `tests/UnDeta.Core.Tests/Legal/LegalImplementationConsistencyTests.cs` |

## 品質

| SPEC 項目 | 判定 | 実装 | テスト・確認 |
|--|--|--|--|
| README（日本語）の必須項目 | 満たす | `README.md` | `tests/UnDeta.Core.Tests/Docs/ReadmeTests.cs` |
| すべてのボタンに読み上げの説明、見出しに HeadingLevel、コントラスト、文字サイズ拡大 | 満たす | 各 XAML、`src/UnDeta.Core/Theme/ColorContrast.cs` | `tests/UnDeta.Core.Tests/Accessibility/AccessibilityXamlTests.cs`、`tests/UnDeta.Core.Tests/Theme/AppPaletteTests.cs` |
| VoiceOver / TalkBack で主要操作ができる | 満たす（実機確認は人間） | 同上 | HUMAN_TODO（通し操作は未実施） |
| 起動が速い（DB の初期化はバックグラウンド） | 満たす | `src/UnDeta.Core/Startup/AppSession.cs`、`src/UnDeta.App/App.xaml.cs` | `tests/UnDeta.Core.Tests/Startup/AppSessionTests.cs` |
| 署名・ストア申請・公開はエージェントが行わない | 人間の判断 | `docs/store/` の下書きのみ | HUMAN_TODO（アプリ ID・署名・申告） |
