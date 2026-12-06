# PROGRESS

各イテレーションの最後に「やったこと／判断したこと／次の人への申し送り」を3〜5行で追記する。

## 2026-11-27 キット作成（人間側）
- スケルトン（UnDeta.slnx、src/UnDeta.Core、src/UnDeta.App、tests/UnDeta.Core.Tests）と NuGet のセキュリティ設定（nuget.config、Directory.Build.props、Directory.Packages.props、packages.lock.json）を用意した
- キット作成時の確認: .NET SDK 10.0.401、maui ワークロード 10.0.110、Xcode 27.0、JDK 17（Homebrew）、Android SDK（API 36）で `dotnet restore --locked-mode`・`dotnet test`・Android / iOS シミュレータのビルドが成功し、iOS シミュレータで仮ページが起動した
- 依存は許可リストの5パッケージだけ（2026-11-27 時点で公開から7日以上・既知の脆弱性なし）
- 次: PLAN.md の 0. から

## 2026-11-27 0. スケルトンの確認
- やったこと: `dotnet restore --locked-mode`・`dotnet test --project tests/UnDeta.Core.Tests`（1件成功）・Android（net10.0-android）・iOS シミュレータ（net10.0-ios）のビルドがすべて成功。前後で packages.lock.json のハッシュが変わらないことを確認
- 環境: .NET SDK 10.0.401、maui ワークロード 10.0.110/10.0.100（maccatalyst 27.0.10722）、Xcode 27.0（27A266a）、OpenJDK 17.0.21（Homebrew `/opt/homebrew/opt/openjdk@17`）、Android SDK platform android-36
- verify.sh: 依存パッケージ・外部通信・ユニットテスト・アプリのビルド（Android Debug / Release / iOS）の各セクションは NG なし。NG は後続タスクで作るファイル（README、resx、規約 HTML、多言語設定）と PLAN の残タスクのみ
- 申し送り: `/usr/libexec/java_home -v 17` では JDK が見つからないため、手動ビルド時は `JAVA_HOME=/opt/homebrew/opt/openjdk@17/libexec/openjdk.jdk/Contents/Home` を指定する（verify.sh は自動設定）。次は `IClock`

## 2026-11-27 0. 時計の抽象（IClock）
- やったこと: `src/UnDeta.Core/Time/` に `IClock`（`Now`: ローカルのオフセット付き現在時刻、`Today`: ローカル日付）、`SystemClock`（`TimeProvider` を注入可、既定は `TimeProvider.System`）、テスト用の `FixedClock`（`Set` / `Advance` / `At(DateOnly)`）を追加。テスト7件（日付跨ぎ・うるう日・UTC との日付ずれ）
- 判断: 追加パッケージ（FakeTimeProvider）は使えないため、BCL の `TimeProvider` を受ける形にした。`Today` は `Now` のローカル日付から求める
- 申し送り: ViewModel には `IClock` をコンストラクタで注入する。MauiProgram では `SystemClock` をシングルトン登録する予定。次は日付ユーティリティ

## 2026-11-27 0. 日付ユーティリティ（DateKey）
- やったこと: `src/UnDeta.Core/Time/DateKey.cs` に `ToKey` / `IsValid` / `TryParse` / `Parse` / `AddDays` / `DiffDays`（b - a）を追加。`DateOnly` の DayNumber で計算し夏時間の影響なし。テスト63件追加（計70件）: 月末・うるう年（2000/1900/2024）・年跨ぎ・往復・不正形式
- 判断: 数字は ASCII の 0〜9 のみ受け付ける（.NET の `\d`・`char.IsDigit` は全角やアラビア数字も通すため）。末尾改行も拒否。年 0000 は `DateOnly` で表せないため無効（PWA は有効だが実用上影響なし）。範囲外の加算は `ArgumentOutOfRangeException`、不正キーは `FormatException`（メッセージに値を含めない）
- 申し送り: 今日のキーは `DateKey.ToKey(clock.Today)` で得る。次は記録の型（状態 0/1/3、旧値 2 の正規化）

## 2026-11-27 1. 記録の型（RecordStatus）
- やったこと: `src/UnDeta.Core/Records/` に `RecordStatus`（None=0 / Done=1 / Little=3、2 は定義しない）と `RecordStatuses`（`IsRecorded` / `IsDefined` / `IsValidStoredValue` / `TryNormalize` / `ToStoredValue` / `FromStoredValue` / `Normalize`）を追加。テスト51件追加（計121件）
- 判断: 外部入力は `TryNormalize(long)` で 0〜3 を受け付け、旧値 2 と 0 は None に、その他は false（呼び出し側で拒否）。DB 値は 1 / 3 のみ（SPEC の CHECK 制約と同じ）。`Normalize` は日付キー→生の値の集まりを検証し、不正な日付・状態は `FormatException`（メッセージに値を含めない、`ArgumentOutOfRangeException.ActualValue` も設定しない）
- 申し送り: SQLite リポジトリでは `ToStoredValue` / `FromStoredValue`、バックアップ ZIP・PWA 文字列の読み込みでは `TryNormalize` / `Normalize` を使う。次は「前回の『出た』から N日」（since.js）

## 2026-11-27 1. 「前回の『出た』から N日」（SinceLastDone）
- やったこと: `src/UnDeta.Core/Records/SinceLastDone.cs` に `DaysSinceLastDone`（since.js と同じ: 基準日以前で最後の「出た」/「ちょっと出た」からの日数、なければ null）と表示用の `ForDisplay`（今日記録済み＝0日、記録なしは null）を追加。`string` / `DateOnly` の両方を受ける。テスト27件追加（計148件）: 未来の記録・0／旧値 2／未知の値の無視・年跨ぎ・うるう年・夏時間跨ぎ
- 判断: 不正な基準日キーは `FormatException`（PWA は RangeError）。記録として扱う日のキーが不正なら常に `FormatException`（PWA は最後の日に選ばれたときだけ失敗するが、より厳しくした）。メッセージに値を含めない
- 申し送り: ホームの ViewModel では `SinceLastDone.ForDisplay(records, clock.Today)` が null なら非表示にする。次は月のカレンダーの組み立て（month-calendar.js）

## 2026-11-27 1. 月のカレンダーの組み立て（MonthCalendar）
- やったこと: `src/UnDeta.Core/Calendar/` に `MonthKey`（`IsValid` / `TryParse` / `ToKey` / `Of` / `FirstDay` / `AddMonths`）、`CalendarDay`（日付キー・日付・日・状態・今日・未来）、`MonthCalendar.Build`（文字列キー版／年月＋`DateOnly` 版／`ForToday`）を追加。month-calendar.js と同じ: 日曜始まり7マスの週、前後は null、未記録扱い（0・旧値 2・未知の値）、今日までの「出た」「ちょっと出た」日数、今月より先へは進めない。テスト86件追加（計234件）: 4週・5週・6週の月、うるう年（2024/1900）、年跨ぎ、月初・月末の今日、未来の記録は表示するが数えない
- 判断: 月キーの年は 1〜9999（DateKey と揃え、PWA の 0000 は無効）。`CanGoPrev` は PWA では常に true だが、0001-01 だけ false にした（AddMonths が範囲外になるため）。不正な月・日付キーは `FormatException`、範囲外の年月は `ArgumentOutOfRangeException`（メッセージに値を含めない）。Weeks は読み取り専用コレクション
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: CalendarViewModel では `MonthCalendar.Build(records, monthKey, DateKey.ToKey(clock.Today))` と `MonthKey.AddMonths` を使い、`CanGoNext` で次ボタンを無効化する。次はヒートマップのモデル（heatmap.js、`dayOfWeek` は `DateOnly.DayOfWeek` で代用可）

## 2026-11-27 1. ヒートマップのモデル（YearHeatmap）
- やったこと: `src/UnDeta.Core/Heatmap/` に `HeatmapDay`（日付キー・日付・状態・今日）と `YearHeatmap.Build`（文字列キー版／`DateOnly` 版）を追加。heatmap.js と同じ: 今日を含む直近365日を日曜始まり7マスの週の列に並べ、範囲外は null、未記録扱い（0・旧値 2・未知の値）、列数は JS のループと同じ。読み上げ用に範囲内の `DoneCount` / `LittleCount` / `RecordedCount`。テスト31件追加（計265件）: 今日が金・土・日曜、うるう日を含む範囲、範囲前後・未来の記録を数えない、月見出し
- 判断: 月見出しは PWA の「N月」文字列ではなく月の番号（int?）で持つ（言語別の書式化は後の「表示用の書式」タスクで）。9999-12-31 でもグリッドの先の日付を作らず null にする。グリッドの開始が 0001-01-01 より前になる今日は `ArgumentOutOfRangeException`、不正な今日キーは `FormatException`（値を含めない）
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: HeatmapViewModel では `YearHeatmap.Build(records, clock.Today)` を使い、読み上げ文言は `DoneCount` / `LittleCount` から作る。次はレイアウト判定 `AdaptiveLayout`（SPEC「折りたたみ端末・大画面・回転」の 600 / 840 / 高さ 480 の境界）

## 2026-11-27 1. レイアウト判定（AdaptiveLayout）
- やったこと: `src/UnDeta.Core/Layout/` に `LayoutWidthClass`（Compact / Medium / Expanded）と `AdaptiveLayout`（record struct、`For(width, height)`、`ColumnCount` / `IsTwoColumn` / `ContentMaxWidth`（Medium だけ 560）/ `ColumnGap`（Expanded だけ 24）/ `IsShortLandscape` / `ButtonsHorizontal`）を追加。テスト38件追加（計303件）: 599.99 / 600 / 839.99 / 840、高さ 479.99 / 480、正方形・縦長の低い窓、回転・開閉で値が変わること
- 判断: 「低い横向き」は 高さ < 480 かつ 幅 > 高さ（縦長の小さい窓は対象外）。MAUI の Window はレイアウト前に -1 を返すため、0 以下・NaN・無限大は例外にせず、幅なら Compact、高さなら低い横向きではないとして扱う。判定結果が等しければ組み直し不要にできるよう値型（record struct）にした
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: 画面側（PLAN「画面に AdaptiveLayout を適用」）では `Window.SizeChanged` で `AdaptiveLayout.For(Width, Height)` を呼び、前回と違うときだけ反映する。次は SQLite のリポジトリ

## 2026-11-27 1. SQLite のリポジトリ（RecordRepository）
- やったこと: `src/UnDeta.Core/Storage/` に `RecordRepository`（`Initialize` / `Get` / `Set` / `Delete` / `GetRange`（両端含む）/ `GetAll` / `Count` / `GetMeta` / `SetMeta` / `DeleteMeta`）、`SchemaMigrator`（`user_version` を読んで未適用の段を1段ずつトランザクションで適用）、`SchemaMigration`、`UnsupportedSchemaVersionException`、`MetaKeys.LastBackupAt` を追加。テスト52件追加（計355件）: 列定義・CHECK 制約（0/2/4/-1 を拒否）・新しい user_version の拒否・移行失敗時のロールバック・上書き時の updated_at・うるう日／年跨ぎの期間・SQL 風の meta 値・操作後にファイルを移動できること
- 判断: API は同期（Microsoft.Data.Sqlite の非同期は実質同期のため。ViewModel 側で必要なら Task.Run）。接続は操作ごとに開閉し `Pooling=false`（復元で DB ファイルを差し替えられるように）。PRAGMA はパラメータ化できないので、各移行の SQL 末尾に `PRAGMA user_version = N` をリテラルで書き、適用後に値を検証（設定し忘れはロールバック）。`updated_at` は JS の toISOString と同じ `yyyy-MM-ddTHH:mm:ss.fffZ`。DB 内の不正な日付・状態は `InvalidDataException`（値を含めない）。戻り値は日付順の読み取り専用辞書
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: 統合・上書きのタスクでは `internal OpenInitialized()` で接続を取り、1つのトランザクションで適用する。`FormatUtc` も internal で再利用可。App 側は `Path.Combine(FileSystem.AppDataDirectory, "undeta.db3")` で生成し、起動時に `Initialize` を例外を握りつぶさずに（起動は妨げずに）呼ぶ

## 2026-11-27 1. 統合・上書きのロジック（ImportMerge / ApplyOverwrite / ApplyMerge）
- やったこと: `src/UnDeta.Core/Records/ImportMerge.cs` に `ConflictResolution`（PreferIncoming / PreferCurrent）、`RecordConflict`、`ImportAnalysis`（Added / Same / Conflicts（日付順・読み取り専用）/ OnlyCurrent / HasConflicts）と `ImportMerge.Analyze` / `Overwrite` / `Merge`（import-merge.js と同じ）を追加。`RecordRepository` に `AnalyzeImport` / `ApplyOverwrite` / `ApplyMerge` を追加し、1つのトランザクションで今の記録を読み→差分（削除・追加・変更）だけ書く。テスト44件追加（計399件）: 両方向の衝突、空の入力、meta を変えない、変わらない行の updated_at を保つ、トリガーで途中失敗させて全体がロールバックされること
- 判断: 入力は正規化済み（正しい日付キー、状態は 出た／ちょっと出た のみ）を前提とし、違えば `ArgumentException`（値を含めない）。旧値 2・0 の除去は読み込み側（`RecordStatuses.Normalize`）の責務。統合の衝突時の扱いは PWA と同じく常に必須（衝突がなくても指定する）。上書きで空の入力は全削除（PWA と同じ。確認は UI 側で）
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: BackupViewModel では 検証→`AnalyzeImport` で件数・衝突を見せ→「上書き」なら `ApplyOverwrite`、「統合」で `HasConflicts` なら優先する側を確認して `ApplyMerge`。適用の前に before-restore.zip の退避を挟む（後続タスク）。次はバックアップ ZIP の書き出し

## 2026-11-27 1. バックアップ ZIP の書き出し（BackupExporter）
- やったこと: `src/UnDeta.Core/Backup/` に `BackupFormat`（定数・`FileNameFor`＝ローカル時刻の `undeta-backup-YYYYMMDD-HHmmss.zip`）、`BackupManifest` / `BackupFileEntry`（SPEC の順序の JSON、BOM なし）、`BackupResult`、`BackupExporter`（`Export(outputDirectory)`＝書き出し＋`last_backup_at` 更新、`WriteTo(zipPath)`＝同じ形式で meta を変えない、`DeleteTemporaryFiles`）を追加。`RecordRepository` に internal `CreateSnapshot`（`VACUUM INTO $path`＋コピーの user_version・件数）。テスト28件追加（計427件）: エントリがちょうど2つ・順序、SHA-256／サイズ一致、スナップショットの integrity_check と内容、空 DB、カルチャ非依存、失敗時に既存ファイルと meta が変わらない、一時ファイルが残らない、書き出し後に DB を掴まない
- 判断: スナップショットと書きかけ ZIP は出力先と同じディレクトリに `undeta-work-*` で作り、ZIP は `File.Move(overwrite)` で置き換える（失敗時は以前の before-restore.zip が残る）。`schemaVersion`・`recordCount` はスナップショット側から読む（一貫性）。`last_backup_at` はスナップショットの後に更新するのでバックアップ内には入らない。同じ秒の書き出しは上書き
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: 検証タスクでは `BackupFormat` の定数と `BackupManifest` を再利用し、manifest の読み取り（`Parse`）を追加する。App 側は `new BackupExporter(repo, clock, AppInfo.VersionString).Export(FileSystem.CacheDirectory)` → 共有後・起動時に `DeleteTemporaryFiles(FileSystem.CacheDirectory)`。退避は `WriteTo(Path.Combine(AppDataDirectory, "backups", "before-restore.zip"))`

## 2026-11-27 1. バックアップ ZIP の検証（分割1: ZIP の構造と manifest・DB の取り出し）
- やったこと: 大きいタスクを PLAN.md で2つに分割（親は残し、子2つを字下げで追加）。`src/UnDeta.Core/Backup/` に `BackupReader.Extract`（パス版／シーク不可のストリーム版）、`BackupError`、`BackupValidationException`、`ExtractedBackup`（DB の一時ファイル、Dispose で削除）、`BackupManifest.Parse` を追加。20MB は読みながら打ち切り、エントリ名は完全一致の2つだけ（重複・ディレクトリ・`..`・区切り・大文字違いを拒否、名前をパスに使わない）、manifest 64KB／DB 50MB を読みながら打ち切り、SHA-256 とサイズを照合。テスト80件追加（計507件）
- 判断: manifest は format → formatVersion を先に判定（新しい版は他の欄より先に NewerFormatVersion）、知らない最上位キーは無視、重複キーは拒否（`AllowDuplicateProperties=false`）、`files` は undeta.db3 の1件だけ。.NET 10 の ZipArchive は CRC を検証せず、宣言サイズに合わせて展開を切り詰めるため、壊れたデータ・宣言サイズの偽装は SHA-256 照合（ChecksumMismatch）でも止まる前提でテストした。ZIP 全体は 20MB 以下なのでメモリに読む。一時 DB は `undeta-work-*.db3`（`BackupExporter.DeleteTemporaryFiles` で掃除される）
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: 分割2では `using var extracted = BackupReader.Extract(...)` の `DatabasePath` を読み取り専用で開き、integrity_check・user_version（`RecordRepository.CurrentSchemaVersion` 以下）・records の列・全行の日付／状態（旧値 2 は捨てる）を検証して `IReadOnlyDictionary<string, RecordStatus>` と件数・最初と最後の日付を返す。エラーは `BackupError` に値を追加する

## 2026-11-27 1. バックアップ ZIP の検証（分割2: 取り出した DB の検証と読み込み）→ 親タスクも完了
- やったこと: `BackupDatabaseReader.Read(ExtractedBackup)`（読み取り専用・`trusted_schema=OFF` で開き、integrity_check が ok の1行だけ → user_version 1〜現在 → manifest の schemaVersion 一致 → records が普通のテーブルで列（名前・型・NOT NULL・主キー・隠し／生成列なし）が想定どおり → 全行 `typeof` が text / integer、日付キーが正しい、状態 1/3（2 は捨てる、0 を含むほかは拒否）→ 行数が manifest の recordCount と一致）と、`BackupContents`（Records（日付順・読み取り専用）/ Count / FirstDate / LastDate / Manifest）、`BackupReader.Load`（パス版／ストリーム版＝Extract→Read→一時ファイル削除）を追加。`BackupError` に CorruptDatabase / NewerSchemaVersion / InvalidSchema / ManifestMismatch / InvalidRecords。テスト68件追加（計575件）
- 判断: SPEC どおり DB の状態 0 は不正（PWA 文字列の Normalize とは別扱い）。recordCount は旧値 2 を含む生の行数と比べる。records のビュー・仮想テーブル・生成列は拒否（悪意ある DB 対策）。SqliteException はすべて CorruptDatabase（内側の例外に保持、SQLite のメッセージは値を含まない）。meta テーブルや余分なテーブルは見ない
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: BackupViewModel は `BackupReader.Load(stream, FileSystem.CacheDirectory)` → `contents.Count/FirstDate/LastDate` を確認表示 → `repo.AnalyzeImport(contents.Records)` → 適用。次は before-restore.zip の自動退避（`BackupExporter.WriteTo` を使い、退避に失敗したら適用しない）

## 2026-11-27 1. 復元前の自動退避（BackupRestorer）
- やったこと: `src/UnDeta.Core/Backup/BackupRestorer.cs`（`Overwrite` / `Merge`＝入力検証 → `BackupExporter.WriteTo` で `AppData/backups/before-restore.zip` に退避 → `RecordRepository.ApplyOverwrite/ApplyMerge`、`SafetyBackupPathFor` / `SafetyBackupPath` / `HasSafetyBackup`）と `SafetyBackupException`（パス・記録を含まない文言、原因は InnerException）を追加。`ImportMerge.Validate` を internal に。テスト19件追加（計594件）: 退避の中身と形式、最新1つだけ・ほかのファイルに触れない、退避失敗（backups がファイル／before-restore.zip がディレクトリ／DB 破損）なら適用しない・前回の退避が残る、適用失敗でも元データと退避が残る、退避から戻せる、last_backup_at を変えない
- 判断: 入力の検証は退避の前（不正な入力で前回の退避を消さない）。退避の失敗として IOException / UnauthorizedAccessException / SqliteException / InvalidOperationException を `SafetyBackupException` に包み、適用時の例外（SqliteException など）はそのまま投げる。退避から戻す操作も通常の `Overwrite`（その時点の状態が新しい退避になる）
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: BackupViewModel は `new BackupRestorer(repo, exporter, FileSystem.AppDataDirectory)` を使い、`SafetyBackupException` なら「退避に失敗したので復元していない」旨を出す。次は PWA 版バックアップ文字列のデコード（`reference/pwa/src/lib/backup-codec.js`、テストベクタ `backup-string-vectors.json`）

## 2026-11-27 1. PWA 版バックアップ文字列のデコード（PwaBackupString）
- やったこと: `src/UnDeta.Core/Backup/` に `PwaBackupString`（`Decode`＝旧値 2 を捨てた「出た」「ちょっと出た」だけ／`DecodeRaw`＝JS の decodeBackup と同じ生の 1/2/3、どちらも日付順・読み取り専用）、`PwaBackupStringError`（Empty / TooLong / Malformed / UnknownVersion / Checksum＝JS の code と1対1）、`PwaBackupStringException`（文言は PWA と同じ、入力を含めない）を追加。テストは `reference/pwa/backup-string-vectors.json` をテスト csproj でリンクして出力先にコピーし、cases 6・invalid 4・legacy 1 の全件を検証。ほかに空白・長さの境界（50,000／100,000）・版・余りビット・CRC・開始日／記録が 9999-12-31 を超える場合など、テスト65件追加（計659件）
- 判断: JS の `\s` と .NET の `\s`/`char.IsWhiteSpace` は U+0085・U+FEFF の扱いが違うため、空白は JS と同じ集合（Zs＋\t\n\v\f\r・U+2028/2029/FEFF）を自前で判定。base64url の文字も ASCII だけを受け付ける。エンコードはネイティブ版では使わないので移植しない（テストでは独立に実装した組み立てヘルパーで境界の文字列を作り、ベクタと一致することも確認）。文言の resx 化は後続の resx タスクで（Error から引く）
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: BackupViewModel の「PWA 文字列の読み込み」は `PwaBackupString.Decode(text)` → `PwaBackupStringException.Error` で文言を出し分け → 件数確認 → `repo.AnalyzeImport(records)` → `BackupRestorer.Overwrite/Merge`（ZIP の復元と同じ流れ）。次はバックアップ催促の判定（`reference/pwa/src/lib/backup-reminder.js`、`MetaKeys.LastBackupAt`）

## 2026-11-27 1. バックアップ催促の判定（BackupReminder）
- やったこと: `src/UnDeta.Core/Backup/BackupReminder.cs`（静的 `ShouldRemind`＝PWA の shouldRemindBackup と同じ引数の日付キー版／DateOnly 版、`LocalDateOf`＝`last_backup_at`（`yyyy-MM-ddTHH:mm:ss.fffZ`）をタイムゾーンのローカル日付に、インスタンスの `ShouldRemind()`／`Dismiss()`＝リポジトリの記録と meta から判定・「あとで」を記録）と `MetaKeys.BackupReminderDismissedOn`（`backup_reminder_dismissed_on`、ローカルの日付キー）を追加。テスト46件追加（計705件）: 30日の境界、記録0件・未記録だけなら出さない、未実施なら最初の記録日から、「あとで」との新しい方、不正な値の扱い、UTC→JST の日付またぎ、書き出し後は出ない、カルチャ非依存
- 判断: PWA と同じく、不正な最後のバックアップ日は「未実施」、不正な「あとで」の日は無視、起点が未来（時計を戻した）なら出さない。今日・記録のキーが不正なら FormatException（SinceLastDone と同じ、値を含めない）。タイムゾーンは省略時 `TimeZoneInfo.Local`（テストでは固定の JST を渡す）
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: HomeViewModel（またはバックアップ導線）は `new BackupReminder(repo, clock).ShouldRemind()` で「バックアップしておく？」を出し、「バックアップする」でバックアップ画面へ、「あとで」で `Dismiss()`。書き出し成功後（`BackupExporter.Export`）は自動で出なくなる。次はサービスのインターフェース（2. ViewModel の先頭）

## 2026-11-27 2. サービスのインターフェースとテスト用の偽物
- やったこと: `src/UnDeta.Core/Services/` に `IDialogService`（Alert / Confirm / Choose＝添字か null、破壊的な選択肢の添字）、`IFileShareService`、`IFilePickerService`＋`PickedFile`（表示名と OpenReadAsync）、`IMotionPreferences`、`ILauncherService`（ComposeEmail / OpenBrowser、開けなければ false）、`IAppInfoService`（MAUI の IAppInfo と別名）と、`ExternalLinks`（問い合わせ先、https・資格情報なしの URL だけ許可、ASCII の単純なメールアドレス、1行・200字以内の件名）、`BackupFormat.ContentType`（application/zip）を追加。偽物は `tests/UnDeta.Core.Tests/Fakes/`（答えを積む方式、積んでいないダイアログは例外、共有時にファイルがあったかを記録、Launcher は本物と同じく許可しないリンクを断る）。テスト89件追加（計794件）
- 判断: 偽物は製品に入れないようテスト側に置いた（FixedClock は既存どおり Core）。選択ダイアログは同じ文言でも区別できるよう添字を返す。設定保存（SPEC に例示）は meta テーブルで足りるので今回は作らない
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: App 側の実装（タスク 3 の DI）では Launcher 実装の先頭で `ExternalLinks.IsAllowedWebUri` / `IsValidEmailAddress` / `IsValidEmailSubject` を判定してから `Browser.OpenAsync` / `Email.ComposeAsync` を呼ぶ。次は HomeViewModel（`IClock`・`RecordRepository`・`IMotionPreferences` を注入）

## 2026-11-27 2. HomeViewModel
- やったこと: `src/UnDeta.Core/ViewModels/` に `HomeViewModel`（CommunityToolkit.Mvvm の部分プロパティ: Today / TodayStatus / DaysSinceLast / HasStorageError、IsRecorded・IsDone・IsLittle・HasDaysSinceLast、`RecordDoneCommand` / `RecordLittleCommand` / `UndoTodayCommand`（記録済みのときだけ実行可）、`Refresh()` / `RefreshIfDateChanged()`、`TimeUntilNextDay`、イベント `Celebrated` / `RecordsChanged`）と `Celebration`（Kind＝Done/Little、Style＝Normal/Reduced）を追加。テスト40件追加（計834件）
- 判断: コンストラクタでは DB に触れない（読み込みは Refresh、起動を妨げない）。記録は押した時点の `clock.Today` に行う（表示が前日のままでも）。取り消しは表示中の日と今日が違えば消さずに表示を新しい日にする。演出の強さは押すたびに IMotionPreferences を読む。保存の失敗（Sqlite/IO/未初期化/新しいスキーマ）は例外にせず HasStorageError を立て、表示中の値は変えず演出もしない。表示文字列は持たない（書式・resx は後続タスク）
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: CalendarViewModel はホームの `RecordsChanged` を購読して読み直し、カレンダーで修正したらホームの `Refresh()` を呼ぶ（同期）。App 側はページ表示・Resume で `Refresh()`、`TimeUntilNextDay` 後（＋少しの余裕）にタイマーで `RefreshIfDateChanged()`、`Celebrated` で演出、`HasStorageError` で保存失敗の表示

## 2026-11-27 2. CalendarViewModel
- やったこと: `src/UnDeta.Core/ViewModels/CalendarViewModel.cs`（Today / Calendar（MonthCalendar）/ Year・Month・MonthKey・Weeks・DoneCount・LittleCount・IsCurrentMonth、`PreviousMonthCommand` / `NextMonthCommand` / `ShowCurrentMonthCommand`、`EditDayCommand`（未来・空きマスは実行不可）、`SetStatus` / `ClearRecord`、`Refresh` / `RefreshIfDateChanged`、`SyncWith(HomeViewModel)`＝双方向の読み直し（IDisposable で解除）、`RecordsChanged`）と `CalendarEditTexts`（ダイアログの文言は App が resx から渡す）、保存失敗の判定を共通化した `StorageFailures`（HomeViewModel も使う）を追加。テスト56件追加（計890件）
- 判断: 修正ダイアログは常に「出た／ちょっと出た／記録を消す」＋キャンセル（「記録を消す」を破壊的に表示、添字で判定）。未来の日は押した時点の `clock.Today` で再判定して触らない（時計を戻して残った未来の記録も消さない）。同じ状態への変更・記録なしの削除は書き込まず通知もしない。表示する月は今月より先にしない（Load で今月に抑える）。日付が変わったとき今月を表示していれば新しい今月へ、過去の月なら維持。ホームからの同期では演出しない（Refresh のみ）。読み込み失敗時は月を移動しない
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: App 側は `calendar.SyncWith(home)` を1回呼んで保持、ページ表示・Resume で `Refresh()`、日付変化のタイマーで `RefreshIfDateChanged()`。マスのタップは `EditDayCommand`（CommandParameter に CalendarDay）。次は HeatmapViewModel（`YearHeatmap`、読み上げ用の集計。ホーム・カレンダーの RecordsChanged で読み直す）

## 2026-11-27 2. HeatmapViewModel
- やったこと: `src/UnDeta.Core/ViewModels/HeatmapViewModel.cs`（Today / Heatmap（YearHeatmap）/ Weeks・MonthLabels・StartDate・EndDate・DoneCount・LittleCount・RecordedCount・AccessibleSummary・HasStorageError、`Refresh` / `RefreshIfDateChanged`、`SyncWith(HomeViewModel)` / `SyncWith(CalendarViewModel)`＝相手の RecordsChanged で読み直す・IDisposable で解除）と `HeatmapTexts`（読み上げ文を「出た」「ちょっと出た」の日数から作る関数、App が resx から渡す）を追加。テスト22件追加（計912件）
- 判断: SPEC どおり見るだけなのでコマンドを持たない（テストで ICommand のプロパティがないことを固定）。読み上げはまとめの件数だけ（個々の日付は読まない）。同期は一方向（ヒートマップは記録を変えないので RecordsChanged を持たない）。コンストラクタでは DB に触れず記録なしの1年を表示、読み込み失敗時は今日も含めて表示中の値を変えない。凡例の文言は resx タスクで
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: App 側は `heatmap.SyncWith(home)` と `heatmap.SyncWith(calendar)` を保持、表示・Resume で `Refresh()`、日付変化のタイマーで `RefreshIfDateChanged()`。グリッド全体に `SemanticProperties.Description = AccessibleSummary` を付け、マスは読み上げ対象外にする。次は BackupViewModel

## 2026-11-27 2. BackupViewModel（分割1: 書き出し・最終バックアップ日時・催促）
- やったこと: 親タスクが大きいので PLAN.md で3分割（書き出し／ZIP の復元／PWA 文字列）し、分割1を実施。`src/UnDeta.Core/ViewModels/BackupViewModel.cs`（LastBackupAt（UTC、不正値は null）/ HasBackedUp / ShouldRemind / IsBusy / HasStorageError、`Refresh()`、`ExportCommand`＝作成 → 共有シート → ZIP を削除、`DismissReminderCommand`、イベント `BackupCompleted`）と `BackupTexts`（required の init プロパティ、App が resx から渡す）を追加。テスト33件追加（計945件）
- 判断: 共有シートが例外で失敗したら（キャンセルの例外も含む）`last_backup_at` を書き出し前の値に戻す（なければ削除）＝ファイルを渡せていないのでバックアップしたことにしない。共有の例外は型がプラットフォームで違うので全部「渡せなかった」として扱う（CA1031 を局所的に抑止）。ZIP は成否にかかわらず共有後に消し、キャッシュのほかのファイルには触れない。処理中は Export / Dismiss とも実行不可。催促は `BackupReminder` を内部で作る（タイムゾーンは引数、省略時は端末）
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: 分割2（ZIP の復元）は同じ BackupViewModel に `RestoreCommand` を足す: `IFilePickerService.PickBackupFileAsync` → `OpenReadAsync` → `BackupReader.Load(stream, workDir)`（`BackupValidationException.Error` で文言）→ 件数・最初と最後の日付を確認 → 上書き／統合を選ぶ → `repo.AnalyzeImport` で衝突があれば確認 → `BackupRestorer.Overwrite/Merge`（`SafetyBackupException` なら「退避に失敗したので復元していない」）→ `RecordsChanged` で他画面へ通知。文言は `BackupTexts` に required を足す（テストの Texts も更新）

## 2026-11-27 2. BackupViewModel（分割2: ZIP からの復元）
- やったこと: `BackupViewModel` に `RestoreCommand`（ファイル選択 → `BackupReader.Load`（Task.Run、作業ディレクトリは cacheDirectory）→ 件数・最初と最後の日付を見出しにした「上書き／統合」の選択（上書きを破壊的表示）→ 統合で衝突があれば「読み込む側／今の記録」を選択 → `BackupRestorer` で退避してから適用 → 読み直し・`RecordsChanged`・完了のお知らせ）を追加。コンストラクタに `BackupRestorer` と `IFilePickerService` を追加、`BackupTexts` に復元の文言（検証エラーは `Func<BackupError,string>`、内容の確認・衝突の見出しは関数）を required で追加。Home／Calendar／Heatmap に `SyncWith(BackupViewModel)`（復元で読み直す）、Subscription を共通の `EventSubscription` に整理。テスト28件追加（計973件）
- 判断: キャンセル（選択・内容の確認・衝突の確認）は黙って終了し何も変えない（退避も作らない）。ファイル選択・オープンの失敗は型を問わず「開けなかった」（CA1031 を局所抑止）、検証失敗は Error ごとの文言、退避失敗（SafetyBackupException）と適用・集計の保存失敗は別の文言。`last_backup_at` は変えないが催促は読み直す。衝突の選択ダイアログは閉じたら中止（確認ダイアログの false だと「今の記録を優先」と区別できないため ChooseAsync を使用）
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: 分割3（PWA 文字列）は同じ流れを再利用する: `PwaBackupString.Decode(text)` → `PwaBackupStringException.Error` で文言（`BackupTexts` に `Func<PwaBackupStringError,string>` などを足す）→ 内容の確認以降は `RestoreAsync` の後半（選択〜ApplyAsync）を共通メソッドに切り出して使う。App 側は `home/calendar/heatmap.SyncWith(backup)` を保持する

## 2026-11-27 2. BackupViewModel（分割3: PWA 文字列の読み込み）
- やったこと: `BackupViewModel` に入力欄 `PwaBackupText`（null は空）と `ImportPwaStringCommand`（`PwaBackupString.Decode` → 読めなければ `BackupTexts.PwaStringInvalid(PwaBackupStringError)` の文言 → 以降は ZIP の復元と同じ流れ）を追加。`RestoreAsync` の後半（内容の確認〜衝突の確認〜退避して適用）を `ConfirmAndApplyAsync` に切り出して共通化（`ApplyAsync` は成否を返す）。`BackupTexts.PwaStringInvalid` を required で追加。テスト32件追加（計1005件、テストベクタ empty / one-done / one-little / mixed-gaps / legacy を使用）。親タスク BackupViewModel も完了
- 判断: 空・空白だけでもコマンドは実行でき、Empty の文言を出す（CanExecute は処理中かどうかだけ）。読めなかったとき・キャンセル・失敗のときは入力を残し（直せるように）、適用できたら入力を空にする。デコードは軽い（5万字上限）ので UI スレッドで行い、キャッシュディレクトリ・ファイル選択は使わない。エラー文言に入力文字列は含めない
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: 画面側は複数行の Editor を `PwaBackupText` に双方向バインドし、「読み込む」ボタンを `ImportPwaStringCommand` に。resx タスクで `PwaBackupStringError` ごとの文言（Empty / TooLong / Malformed / UnknownVersion＝「PWA 版を最新にして」等 / Checksum＝「一部が欠けている」）を用意する。次は表示用の書式（ja / en）

## 2026-11-27 2. 表示用の書式（ja / en）
- やったこと: `src/UnDeta.Core/Formatting/` に `DisplayLanguage`（English 既定 / Japanese）、`PluralCategory`（One / Other）、`DisplayFormat`（`LanguageOf(CultureInfo)`＝ja だけ日本語、`LongDate`「2026年11月27日（金）」/「Friday, November 27, 2026」、`Date`、`MonthDay`（年なし・曜日つき）、`MonthHeading`（年月・月キー）「2026年11月」/「November 2026」、`WeekdayHeaders`（日曜始まり、読み取り専用）、`WeekdayName`（読み上げ用）、`DateTime`（UTC→指定タイムゾーン、ja 24時間 / en 12時間 AM/PM）、`Plural`、`DayCount`「N日」/「1 day」「N days」）を追加。テスト87件追加（計1092件）
- 判断: 月名・曜日名は自前の表、数字は Invariant で書き、端末の ICU や現在のカルチャ（仏暦・ヒジュラ暦・アラビア数字）に左右されないようにした（テストで固定）。文中の文言（「前回の『出た』から」「出た N日（ちょっと M日）」など）は resx 側で組み立て、ここは日付・月・曜日・日数の部品と単数／複数の区分だけ。負の日数・未知の言語値は例外
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: App 側は `DisplayFormat.LanguageOf(CultureInfo.CurrentUICulture)` で言語を決め、ホームの日付・カレンダーの見出しと曜日・ヒートマップの読み上げ（`HeatmapTexts`）・バックアップの内容確認と最終日時（`BackupTexts`）に使う。resx タスクで英語の単数／複数のキー（例: `_One` / `_Other`）を `Plural` で選ぶ。表の月名・曜日名を resx に移すかは resx タスクで判断（現在は C# の表。XAML ではないので verify の直書き検査には当たらない）

## 2026-11-27 3. DI の組み立て・AppShell・DB の初期化・プラットフォームのサービス
- やったこと: Core に `Startup/AppPaths`（`AppDataDirectory/undeta.db3`）・`StartupState`・`AppSession`（コンストラクタは DB に触れず画面どうしの同期6本をつなぐ、`StartAsync`＝バックグラウンドで Initialize → キャッシュの一時ファイル掃除 → UI スレッドで全画面 Refresh、`RefreshAll`＝初期化前は何もしない、Dispose で同期解除）、`Services/ActionSheetChoice`（破壊的な選択肢の分離と、返った文言→添字）、`Services/ReduceMotion`（Android の ANIMATOR_DURATION_SCALE）を追加。App に MAUI 実装（Dialog / FileShare / FilePicker（ZIP のみ）/ Launcher（ExternalLinks で検証してから Email・Browser External）/ AppInfo / MotionPreferences（iOS UIAccessibility・Android Settings.Global））、`MauiProgram` の DI 登録、`App`（OnStart で `StartAsync`）、AppShell（フライアウト・ナビバーなし、MainPage を DI から）、AndroidManifest に `<queries>`（mailto / https、権限ではない）。テスト40件追加（計1132件）
- 判断: 初期化の失敗は例外にせず State（Failed / NewerSchema）に残し、各画面の HasStorageError で表示。壊れた DB は作り直さない。ViewModel に渡す文言は仮の英語（`Texts/AppTexts.cs`）で、resx タスクで置き換える。ViewModel・AppSession はシングルトン
- 画面の確認: iPhone 17 シミュレータ（iOS 27.0）で起動し `docs/screenshots/startup-di-ios.png` を目視（クラッシュなし、ナビバーなし、仮の MainPage 表示）。アプリのコンテナに `Library/undeta.db3` が作られたことを確認
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: 画面は DI で ViewModel を受け取り、表示時・Resume では各 VM の Refresh ではなく `AppSession.RefreshAll()` を呼ぶ（初期化前の誤った保存エラーを防ぐ）。`AppTexts` の文言は resx タスクで AppResources に移す。次は配色とスタイル・アイコン

## 2026-11-27 3. 配色とスタイル・アプリアイコン・スプラッシュ
- やったこと: Core に `Theme/AppPalette`（PWA 版 styles.css の18色をライト／ダークで、`UseDarkSystemBarIcons`）・`ThemeColor`（`XxxLight` / `XxxDark` のキー）・`ColorContrast`（WCAG のコントラスト比）を追加。App の Colors.xaml をこの表に、Styles.xaml を AppThemeBinding で配色だけを使う形（Page / Shell / Label の Headline・SubHeadline・Muted・Caption・ErrorText・WarnText、Button の既定＝強調色・SecondaryButton・DangerButton、Border の Card・WarnNotice、Editor / Entry、押せるもの 48 以上）に置き換え。アイコン（背景＝#9A5B1E の四角、前景＝icon-maskable.svg のキャラクター、ForegroundScale=1）とスプラッシュを PWA 版のキャラクターに、Android の colors.xml を強調色に。Android は MainActivity でライト／ダークに合わせてシステムバーのアイコンの明暗を切り替え。テスト45件追加（計1177件、`tests/.../RepoFiles` でリポジトリのファイルを読んで CSS・XAML・SVG・csproj の一致を確認）
- 判断: 色の正は Core の AppPalette（PWA の CSS 変数と1対1をテストで固定）、XAML はその写し。文字はシステムフォント（OpenSans は日本語の字形がないので FontFamily を指定しない。フォントファイルの登録は残したまま）。テンプレートの Gray / Primary / Magenta などは削除。スプラッシュの背景はライト／ダーク共通で強調色
- 画面の確認: iPhone 17 シミュレータ（iOS 27.0）と Android エミュレータ（API 36）でライト／ダークを撮影し目視（`docs/screenshots/theme-{light,dark}-{ios,android}.png`、背景・文字色が PWA と同じ、崩れなし）。最初は Android のライトでステータスバーのアイコンが白く見えなかったので MainActivity で修正し、実行中の切り替えでも追従することを確認。アイコン（`appicon-ios.png` / `appicon-android.png`）とスプラッシュ（`splash-ios.png`）も確認。ランチャーのドックでアイコンの周りに出る薄い輪は Pixel ランチャーの「おすすめアプリ」の表示でアプリ側ではない
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: 画面では色を直書きせず `{AppThemeBinding Light={StaticResource XxxLight}, Dark={StaticResource XxxDark}}` か上のスタイルを使う（`AppResourcesTests` が未定義キー・テンプレート色を検出する）。カレンダーの「出た」は Accent、「ちょっと出た」は LittleBg＋Accent の枠、ヒートマップは Accent / CellLittle / CellNone。次はホーム画面

## 2026-11-27 3. ホーム画面
- やったこと: Core に `Characters/SvgPath`（M/L/Q/Z と相対形だけの d 属性パーサ）・`CharacterShapes`（角丸四角・円・パス、ViewBox の `Fit`＝xMidYMid meet）・`PooCharacter`（Large＝出た / Mini＝ちょっと出た、PWA 版 index.html の SVG と1対1をテストで固定）、`ViewModels/HomeTexts`（required、null 拒否）・`HomeLabels`（HomeViewModel から今日の日付・状態・前回からの日数の文字を作り、変わったときだけ通知、Dispose で解除）を追加。App に `Controls/PooView`（GraphicsView で描画、幅から縦横比で高さを決める、影 6、押している間は下端基準で scale(1.06,0.88)/(1.08,0.86)）、MainPage（見出し・日付・端末内だけの表示・状態・保存エラー・2つのキャラクターボタン（透明な OverlayButton を重ねて Command と読み上げを持たせ、Pressed/Released で縮める、記録済みは枠）・N日・取り消し（LinkButton））、`AppTexts.Home()`（仮の英語）、DI に HomeLabels。テスト42件追加（計1219件）
- 判断: 文言は HomeViewModel のコンストラクタを変えず、別クラス HomeLabels にまとめた（既存テスト・DI を崩さない）。描画は SVG 文字列を MAUI に渡さず Core のモデルを自前で座標変換して描く（線の太さもスケールを掛けて指定し、プラットフォーム差をなくす）。Android の CharacterSpacing は em 換算で広がるので「出た」ラベルは 2 にした。演出（すっきり！）・モーション軽減は次のタスク
- 画面の確認: iPhone 17 シミュレータ（iOS 27.0）で未記録（`home-light-ios.png`）・今日「出た」（`home-done-ios.png`）・ダークで3日前に記録（`home-since-dark-ios.png`）を撮影し目視（崩れ・切れ・重なりなし、枠・取り消し・N日の表示切り替えを確認）。iOS はシミュレータ操作の許可が得られずタップできなかったので、DB に sqlite3 で記録を入れて表示を確認（確認後に消去）。Android エミュレータ（API 36）では adb のタップで出た→ちょっと出た→取り消しが動き、長押し中に縮むことを確認（`home-{light,done,pressed}-android.png`）
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: 演出は `HomeViewModel.Celebrated`（Kind / Style）を MainPage で購読し、ステータスの上あたりに重ねて出す。`PooView.SetPressed` は今は即時。モーション軽減時の扱いは次のタスクで決める。Android の `monkey` 起動が -5 で失敗することがあるので `adb shell am start -n com.kenmro.undeta/crc6432a411b9dea1f787.MainActivity` を使うとよい

## 2026-11-28 3. 押下時の演出とモーション軽減
- やったこと: Core に `Effects/CelebrationEffect`（文字・粒・各時点の見た目。PWA 版 styles.css の celebration-pop 1.4s／sparkle-burst 0.9s のキーフレームと CSS の ease-out を経過時間から計算、粒6つの位置・色は CSS と1対1をテストで固定、「ちょっと出た」は粒3つ、モーション軽減は粒なし・動きなしで文字だけを同じ時間）と `CelebrationFrames`（Frame / SparkleFrame / SparkleColor）を追加。`HomeTexts` に `CelebrationDone` / `CelebrationLittle`（required）、`HomeLabels` に `CelebrationShown`（HomeViewModel.Celebrated から文言つきの演出を作る、Dispose で解除）。MainPage は記録の欄を Grid にして演出のレイヤー（Surface の丸い吹き出し＋影、粒は BoxView をコードで追加）を重ね、Animation で毎フレーム当てる。テスト21件追加（計1240件）
- 判断: 軽減時は Animation を使わずタイマーで消す（Android の「アニメーションを削除」では MAUI の Animation が即座に終わるため）。続けて押したら前の演出を止めて出し直す。演出は読み上げの対象外（状態の文字が読み上げを担う）。押している間に縮む動きは PWA 版と同じく軽減時も残す。英語の文言は仮（"Nice!" / "Nice, a little!"）で resx タスクで決める
- 画面の確認: Android エミュレータ（API 36）で「出た」（`docs/screenshots/celebration-done-android.png`、粒6つが外へ飛ぶ・文字が弾む）、「ちょっと出た」（`celebration-little-android.png`、粒3つ）、animator_duration_scale=0 にして軽減時（`celebration-reduced-android.png`、粒なし・文字だけ、1.4s 後に消えることも確認。設定は元に戻した）を撮影し目視。崩れ・切れ（粒が欄の外へ出ても切れない）なし。iOS はシミュレータのタップができないため演出の目視はしていない（ビルドは通過）
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: 演出の文字は吹き出しがキャラクターの上端に少し重なる（PWA 版の top: 2.5rem と同じ）。resx タスクで `CelebrationDone`=「すっきり！」/ `CelebrationLittle`=「ちょっとすっきり」を AppResources に移す。次はカレンダー表示

## 2026-11-28 3. 月のカレンダー表示と修正ダイアログ
- やったこと: Core に `ViewModels/CalendarTexts`（required、曜日の見出しはちょうど7つ・写して読み取り専用）・`CalendarCell`（行・列・日の数字・読み上げ・IsToday・IsEnabled）・`CalendarLabels`（CalendarViewModel から月の見出し・その月のまとめ・マス・行数を作り、Calendar が変わったときだけ作り直して通知、Dispose で解除）と `Theme/CalendarCellAppearance`（PWA 版 .cal-day と同じ: 出た＝Accent の塗り・太字、ちょっと出た＝LittleBg＋Accent の 2px 枠、未記録＝Secondary、未来＝塗りなし・TextMuted・0.6、今日＝Text の 2px 外枠、最小の高さ 48、すき間 4）を追加。App に `Controls/CalendarView`（Card の中に見出し・前後の月（CalendarNavButton、押せないときは 0.35）・見出しとまとめ・保存エラー・曜日・マスの Button を7等分の Grid にコードで並べ、EditDayCommand に CalendarDay を渡す）、Styles に `CalendarNavButton` / `CalendarDayButton`（VSM を持たない明示スタイル、最小幅 0）、AppTexts.CalendarView（仮の英語）、DI に CalendarLabels、MainPage の下にカレンダー。テスト28件追加（計1268件）
- 判断: マスの見た目の判断は Core（CalendarCellAppearance）に置き、App は色キーを当てるだけ。未来の日に記録があっても押せない見た目を優先（PWA の :disabled と同じ）。曜日の見出しはマスの読み上げに日付・曜日が入るので読み上げ対象外。マスの読み上げは「日付, 状態[, 今日]」
- 画面の確認: Android エミュレータ（API 36）で `docs/screenshots/calendar-light-android.png`（今月、今日の外枠、次の月は薄く押せない）、`calendar-dialog-android.png`（タップで修正ダイアログ）、`calendar-edited-android.png`（出た＝塗り、ちょっと出た＝薄い塗り＋枠、まとめ・ホームの N日が同期、未来の 29 日のタップで何も出ない）、`calendar-prev-android.png`（10月、木曜始まり・次の月が押せる）、`calendar-dark-android.png` を目視。崩れ・切れ・重なりなし。iOS（iPhone 17 / iOS 27.0）は `calendar-ios.png` で見出し・移動ボタン・曜日まで目視（シミュレータの操作の許可が得られずスクロールできないのでマスの部分は未確認）。確認後に記録は消した
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: 次はヒートマップ表示。CalendarView と同じく `HeatmapViewModel` の上に表示用のクラスを Core に置き、MainPage の CalendarView の下に足す。resx タスクで `CalendarTexts`（見出し・まとめ・前後の月・曜日・マスの読み上げ・保存エラー）を AppResources に移す

## 2026-11-28 3. ヒートマップ表示と凡例
- やったこと: Core に `Theme/HeatmapCellAppearance`（PWA 版 .heatmap-* と同じ: マス 14・すき間 3・角丸 3、出た＝Accent／ちょっと出た＝CellLittle／未記録＝CellNone、今日は Text の 2px 外枠を 1px 離す。左に曜日の列 28・上に月の行 16、`CellOrigin` / `RowCenterY` / `Width` / `Height` / `ScrollOffsetToEnd`）、`ViewModels/HeatmapSectionTexts`（required、曜日はちょうど7つ・空文字は出さない行）・`HeatmapCell` / `HeatmapMonthHeader` / `HeatmapLegendItem`・`HeatmapLabels`（HeatmapViewModel から 365 マス・月の見出し・凡例・まとめの読み上げを作り、Heatmap が変わったら作り直して通知、Dispose で解除）を追加。App に `Controls/HeatmapView`（Card に見出し・説明・保存エラー・横スクロールの GraphicsView（入力を受けない）・凡例（BoxView＋文字））、`AppTexts.HeatmapSection()`（仮の英語）、DI に HeatmapLabels、MainPage のカレンダーの下に配置。テスト34件追加（計1302件、CSS の値とテストで一致を固定）
- 判断: 曜日の見出しは GitHub 風に月・水・金だけ（PWA 版の描画コードは reference にないため）。表示時と列数が変わったときだけ右端（最新の週）へスクロールし、ユーザーのスクロールは保つ。読み上げはスクロール領域に AccessibleSummary を付けて1要素にし、マス・見出しは対象外。凡例のまとめに説明を付けると Android で中の文字が読まれなくなるので付けない（そのため凡例の見出し文言は持たない）。ライト／ダークの切り替えは RequestedThemeChanged で描き直す
- 画面の確認: Android エミュレータ（API 36）で sqlite3 で1年分の記録を入れて `docs/screenshots/heatmap-light-android.png`（右端に今日の外枠）、`heatmap-start-android.png`（左へスクロールして最初の列・月・曜日の見出し）、`heatmap-synced-android.png`（カレンダーで今日を「ちょっと出た」にすると即反映、ヒートマップのタップでは何も起きない）、`heatmap-dark-android.png` を目視。崩れ・切れ・重なりなし。uiautomator でまとめの読み上げ文が付くことを確認。iOS（iPhone 17 / iOS 27.0）はビルド・起動まで（シミュレータ操作の許可がなくスクロールできないのでヒートマップは画面外で未確認）。確認後に記録は消した
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: resx タスクで `HeatmapSectionTexts`（見出し「これまでの記録」・説明・月「12月」/「Dec」・曜日・凡例・保存エラー）と `HeatmapTexts` を AppResources に移す。見出しの文字は GraphicsView で描くので OS の文字サイズに追従しない（アクセシビリティのタスクで検討）。次はバックアップ画面

## 2026-11-28 3. バックアップ画面
- やったこと: Core に `ViewModels/BackupSectionTexts`（required、機種変更の手順は1つ以上・空不可・写して読み取り専用）・`BackupLabels`（BackupViewModel の最後のバックアップ日時から「最後のバックアップ: …」/未実施の文字を作り変わったときだけ通知、番号つきの機種変更の手順 `BackupStep`（NumberLabel / AccessibleText）、Dispose で解除）を追加。App に `BackupPage`（戻るボタン＋見出し・説明・保存エラー・処理中のくるくる・作成（共有シート）と最後のバックアップ日時・復元・PWA 文字列の貼り付けと読み込み・機種変更の手順。操作は BackupViewModel のコマンド）、AppShell に `backup` ルート（ページは DI から）、MainPage の見出しの下に催促（強調色の枠、「バックアップする」で画面へ・「あとで」）といちばん下に導線、`AppTexts.BackupSection()`（仮の英語）、DI に BackupLabels / BackupPage。テスト14件追加（計1316件）
- 判断: バックアップは別画面（SPEC の「バックアップへの導線」、Expanded の2列にも入れやすい）。Shell のナビゲーションバーを出すと Android でステータスバーが強調色になり見出しも二重になるので、ナビゲーションバーは使わず自前の戻るボタン（カレンダーの移動ボタンと同じ見た目、読み上げ「Back」）にした。Android の戻る操作でも戻れる。手順は折りたたまず常に表示
- 画面の確認: Android エミュレータ（API 36）で `docs/screenshots/backup-reminder-android.png`（催促）→「Back up」で `backup-light-android.png` / `backup-steps-android.png`（手順）、作成で `backup-share-android.png`（共有シート・ファイル名・最後のバックアップ日時が更新）、空の読み込みで `backup-pwa-empty-android.png`、テストベクタ mixed-gaps の文字列で `backup-pwa-confirm-android.png`（4件・期間）→統合で `backup-pwa-restored-android.png`（入力が空になり 6 件に）、`backup-picker-android.png`（ファイル選択）→ before-restore.zip を Download に置いて選び `backup-restore-confirm-android.png`（2件）→上書きで 2 件、ホームへ戻ってカレンダー・ヒートマップに反映と導線 `backup-link-android.png`、ダーク `backup-dark-android.png` / `backup-back-dark-android.png`（戻るボタン）を目視。崩れ・切れ・重なりなし。iOS（iPhone 17 / iOS 27.0）は `backup-reminder-ios.png`（催促）まで（タップできないためバックアップ画面は未確認、HUMAN_TODO に記載）。確認後に記録・Download のファイルは消した
- verify.sh: ユニットテスト・ビルド各セクションは NG なし（残りは後続タスクのファイル・PLAN 残タスクのみ）
- 申し送り: resx タスクで `BackupSectionTexts` と `BackupTexts` を AppResources に移す（日本語の手順は SPEC「機種変更の説明」の文言に合わせる）。「このアプリについて」も同じく AppShell にルートを足し、BackupPage と同じ戻るボタンの形にするとよい。Android の Editor に下線が出るのは既定の見た目（気になればアクセシビリティ／仕上げで調整）

## 2026-11-28 3. 「このアプリについて」と規約・ポリシーのアプリ内表示
- やったこと: Core に `Legal/LegalDocuments`（同梱 HTML のパス `legal/{terms|privacy}.{ja|en}.html`・遷移の値）・`LegalLinkPolicy`（WebView の遷移の判定: 表示前は about: とホストなし file: だけ許す、表示後はページ内リンクだけ許し、https は OS のブラウザ、mailto は宛先だけ取り出してメールアプリ、それ以外は全部止める）、`ViewModels/AboutTexts`（required）・`AboutViewModel`（バージョン・問い合わせ（メールアプリがなければアドレスを知らせる）・規約／ポリシーを開く要求のイベント）・`LegalPageViewModel`（言語に合わせて同梱 HTML を 512KB まで読む、読めなければエラー、遷移を止めて外部アプリを開く、開いている途中の連打は1回）を追加。App に `AboutPage` / `LegalPage`（WebView に HtmlWebViewSource の文字列だけを渡す、Navigating で判定、Navigated で表示済み）、AppShell の `about` / `legal` ルート、ホームのいちばん下に導線、`AppTexts.About()`（仮の英語）、Android の WebView はスクリプト・ネットワーク読み込み・ファイル／コンテンツアクセスを無効化。規約・ポリシーの HTML 4つを仮の下書きで作成（CSP `default-src 'none'`、インラインスタイル、アプリと同じ配色のライト／ダーク）。テスト79件追加（計1395件）
- 判断: 規約の本文は PLAN「6. 規約・ポリシー」のタスクで書く（今は「準備中」と問い合わせ先・配信元のリンクだけ。verify.sh の規約の必須項目 NG はそのタスクで解消）。HTML 側にも CSP を入れ、iOS でもスクリプト・外部読み込みを止める（WKWebView の設定変更は MAUI からは難しいため）。メールの件名は HTML の mailto の値を使わず、決まった件名にする
- 画面の確認: Android エミュレータ（API 36）で `docs/screenshots/about-link-android.png`（ホームの導線）、`about-light-android.png` / `about-dark-android.png`、`legal-privacy-android.png` / `legal-privacy-dark-android.png`、`legal-terms-android.png` を目視（崩れ・切れ・重なりなし）。WebView 内の https リンクで Chrome が開き WebView は元の文書のまま（`legal-after-link-android.png`）、mailto リンクと「Contact us by email」で Gmail が開くこと、ページ内リンクで何も壊れないことを dumpsys で確認。iOS（iPhone 17 / iOS 27.0）はビルド・起動まで（シミュレータ操作の許可がなく、ホームの下の導線まで進めないため未確認、HUMAN_TODO に記載）
- verify.sh: ユニットテスト・ビルド・外部通信の禁止は NG なし（残りは後続タスクのファイル・規約の必須項目・PLAN 残タスクのみ）
- 申し送り: 規約のタスクでは HTML の CSP メタ・`<script>`/`src=`/`<link>` なし・512KB 以下を保つ（`LegalDocumentsTests` が検出）。resx タスクで `AboutTexts` を AppResources に移す。次は日付が変わったとき・復帰時の表示更新

## 2026-11-28 3. 日付が変わったとき・復帰時の表示更新
- やったこと: Core に `Time/DateChangeSchedule`（次の 0 時の 1 秒後か、最長 1 分ごとに確認する間隔、0 時までの時間）を追加し、`HomeViewModel.TimeUntilNextDay` はこれを使うようにした。`AppSession` に `RefreshIfDateChanged()`（初期化前・同じ日は何もしない。日付が変わればホーム・カレンダー（今月を表示していたら新しい今月へ）・ヒートマップを読み直し、バックアップの催促も読み直す）、`Resume()`（日付が変わっていれば同じ処理、同じ日でも全画面を読み直す）、`NextDateCheckDelay` を追加。App は OnStart の初期化後と OnResume で、繰り返さない DispatcherTimer で確認を回し、OnSleep で止める。テスト23件追加（計1417件）
- 判断: タイムゾーンや時計の変更にも追いつけるよう 0 時のタイマー1本ではなく最長 1 分ごとに確認する（確認は日付の比較だけで DB には触れない）。バックグラウンドではタイマーを止め、復帰時に読み直す。復帰時、今月を表示していたカレンダーは新しい今月に移し、ユーザーが選んだ過去の月はそのままにする
- 画面の確認: Android エミュレータ（API 36、root で時計を変更）で 23:59:35 に起動して「Done」を記録（`docs/screenshots/date-before-midnight-android.png` / `date-recorded-before-midnight-android.png`）→ 開いたまま 0 時を過ぎると 11/29・未記録・「1 day since the last time」に変わった（`date-after-midnight-android.png`）。11/30 に起動→ホームへ→12/2 に変えて復帰すると日付・「4 days」・カレンダーが December 2026 で今日の外枠つきに変わった（`date-resume-android.png`）。崩れなし。確認後にアプリのデータを消して自動時刻に戻した。iOS（iPhone 17 / iOS 27.0）は起動→設定アプリ→復帰で落ちずに表示されること（`date-resume-ios.png`）まで（シミュレータは Mac の時計を使うので日付の変化は未確認）
- verify.sh: ユニットテスト・ビルドは NG なし（残りは後続タスクのファイル・規約の必須項目・PLAN 残タスクのみ）
- 申し送り: 次はアクセシビリティ。Android で時計を動かして確認するときは `adb root` → `adb shell settings put global auto_time 0` → `adb shell date MMDDhhmmYYYY.ss`、終わったら `auto_time 1` と `adb unroot`

## 2026-11-28 3. アクセシビリティ
- やったこと: `tests/.../Accessibility/AccessibilityXamlTests`（XAML・C# をファイルとして読む: すべての Button に SemanticProperties.Description、文字のボタンは説明＝見える文字、コードで作るボタンも SetDescription、画像・描画は説明か読み上げ対象外、Headline=Level1／SubHeadline=Level2 のスタイル、各ページに Level1 がちょうど1つ、ホームの各欄は Level2 で始まる、FontAutoScalingEnabled=False の禁止、文字の部品のスタイルに固定の Height/WidthRequest なし、Label の NoWrap・省略・MaxLines なし、カレンダーのマスの文字 4.5:1・今日の外枠と「ちょっと出た」の枠 3:1・ヒートマップの見出し 4.5:1）を追加。文字のボタン 11 個に説明を付け、CalendarNavButton の固定 48×48 をやめ（最小 48 は維持）、演出の文字を WordWrap に。Core に `Calendar/WeekdayHeaderFit`（曜日の見出しが列に収まらなければ全部を頭の1文字＝書記素1つにそろえる）を追加し、CalendarView が実際の文字幅を測って当てる。テスト35件追加（計1476件）
- 判断: 配色は PWA 版の色のまま（文字の組み合わせは既存テストで AA を満たす。ヒートマップの「ちょっと出た」の色は面に対し 3:1 未満だが、読み上げのまとめとカレンダー（枠でも区別）で情報を補うので変えない）。ヒートマップの月・曜日の見出しは GraphicsView で描く飾り（読み上げ対象外・まとめで伝える）なので文字サイズに追従させない。戻る・前後の月の「‹ ›」は記号で、列 48 の固定は残した（Android 2.0 倍で切れないことを確認）
- 画面の確認: Android エミュレータ（API 36、font_scale 2.0）で `docs/screenshots/a11y-font200-home-android.png` / `a11y-font200-calendar-android.png` / `a11y-font200-calendar-top-android.png`（修正前は「Mo/n」「We/d」と折り返していた → 「S M T W T F S」に）/ `a11y-font200-celebration-android.png` / `a11y-font200-backup-android.png` / `a11y-font200-backup2-android.png` / `a11y-font200-about-android.png`、1.0 に戻して `a11y-font100-calendar-android.png`（「Sun Mon …」に戻る）を目視。崩れ・切れ・重なりなし。uiautomator で各ボタンの content-desc を確認。iOS（iPhone 17 / iOS 27.0）は文字サイズ最大（accessibility-extra-extra-extra-large）で `a11y-font-max-home-ios.png`（見出し・日付・説明・状態が折り返して収まる）まで目視（操作できないため下は未確認）。設定はどちらも元に戻した
- verify.sh: ユニットテスト・ビルドは NG なし（残りは後続タスクのファイル・規約の必須項目・PLAN 残タスクのみ）
- 申し送り: 新しいボタンを XAML に足すときは SemanticProperties.Description を必ず付ける（文字のボタンは Text と同じバインディング。AccessibilityXamlTests が検出）。TalkBack / VoiceOver での実機の通し操作は人間の確認が望ましい（HUMAN_TODO に追記）。次は resx

## 2026-11-28 4. resx と強い型付けクラス
- やったこと: `src/UnDeta.Core/Resources/Strings/AppResources.resx`（英語＝既定）と `AppResources.ja.resx`（日本語）を追加し、AppTexts の仮の英語の文言すべて（共通・ホーム・カレンダー・ヒートマップ・バックアップ・バックアップ画面・このアプリについて、計95キー）と日本語訳（PWA 版 index.html・SPEC の言い回し）を入れた。Core の csproj で `EmbeddedResource Update` に StronglyTyped* メタデータ（`UnDeta.Core.Resources.Strings.AppResources`、public、obj に生成）と `NeutralLanguage=en`。テスト `Resources/AppResourcesTests`（キー一致・30件以上・識別子として使える・空なし・{n} の差し込み位置が英日で同じ・書式として正しい・英語に日本語なし・日本語は訳されている・en/ja/ja-JP/Invariant で引ける・日本語以外は英語・各キーの強い型付けプロパティ・CurrentUICulture で切り替わる・ja 衛星アセンブリが出力にある）を追加（計2059件）
- 判断: キーは「画面_項目」。何度も出る「出た／ちょっと出た／未記録／キャンセル／OK／戻る」は `Common_*` にまとめた。日数・日付は DisplayFormat が作り、resx は `{0}` で差し込む書式だけ持つ（例 `Home_DaysSince`「前回の「出た」から{0}」）。英語の件数は「1 record / N records」を `Common_RecordCountOne/Other` に分け、復元の要約は `Backup_RestoreSummaryRange`（{0}=件数）。月名（ヒートマップの「12月」/「Dec」）・月の見出し・曜日の見出しは DisplayFormat のまま（言語ごとの書式規則のため）。ヒートマップの曜日の行の見出しは `Heatmap_Weekday*` に置いた
- verify.sh: ユニットテスト・ビルド・resx のキー一致／件数は NG なし（残りは iOS/Android の言語設定ファイル・規約の必須項目・README・PLAN 残タスク＝後続タスク）
- 申し送り: 次は AppTexts を AppResources から引くように置き換え、Core の ViewModel や XAML に残る直書き（あれば）を resx に移す。書式は `string.Format(CultureInfo.CurrentCulture, AppResources.X, …)`。文言を足すときは2つの resx に同じキーを足す（AppResourcesTests が検出）

## 2026-11-28 4. 全表示文字列を resx に移す
- やったこと: Core に `Resources/Strings/LocalizedTexts`（Home / CalendarView / Calendar / Heatmap / HeatmapSection / Backup / BackupSection / About の文言を AppResources から作る。カルチャは引数か CurrentUICulture で作成時に固定、キーは `nameof(AppResources.X)`、書式は `string.Format(InvariantCulture, …)` に DisplayFormat の日付・日数を差し込む）と `DisplayFormat.ShortMonth`（ヒートマップの「12月」/「Dec」、自前の表）を追加。App の仮の英語 `Texts/AppTexts.cs` を削除し、DI は LocalizedTexts を使う。テスト `Resources/LocalizedTextsTests`（日英の値・日本語以外は英語・作成後にカルチャが変わっても固定・全文言が空でない・英語に日本語なし・日本語は英語と違う・AppTexts が残っていない・XAML の Text/Title/Placeholder/読み上げ属性はバインディングか記号だけ・C# で表示用プロパティやダイアログに文字列リテラルを入れない）と ShortMonth のテストを追加（計2088件）
- 判断: 言語は起動時（DI で ViewModel を作るとき）の UI 言語で決まる（実行中に端末の言語を変えると Android/iOS ともアプリは作り直されるので十分）。「‹ ›」の記号ボタンは文字ではないので XAML のまま。"AM/PM"・"day/days"・月名などの書式部品は DisplayFormat に残す（前タスクの方針どおり）
- 画面の確認: Android エミュレータ（API 36）でアプリ単位の言語を `adb shell cmd locale set-app-locales com.kenmro.undeta --locales ja-JP` にして `docs/screenshots/l10n-home-ja-android.png` / `l10n-heatmap-ja-android.png` / `l10n-backup-ja-android.png` / `l10n-about-ja-android.png`、戻して `l10n-home-en-android.png` を目視（日本語・英語とも全文言が切り替わり、崩れ・切れ・重なりなし）。iOS（iPhone 17 / iOS 27.0）は `-AppleLanguages (ja)` で起動して `l10n-home-ja-ios.png` を目視
- verify.sh: ユニットテスト・ビルド・resx・XAML の日本語直書き検査は NG なし（残りは iOS/Android の言語設定ファイル・規約の必須項目・README・PLAN 残タスク＝後続タスク）
- 申し送り: 新しい文言は2つの resx に同じキーを足し、LocalizedTexts から引く（App に文字列リテラルを書くと LocalizedTextsTests が検出）。次は iOS の CFBundleLocalizations と InfoPlist.strings

## 2026-11-28 4. iOS の CFBundleLocalizations と InfoPlist.strings
- やったこと: Info.plist に `CFBundleDevelopmentRegion`（en）と `CFBundleLocalizations`（en, ja）を追加し、`Platforms/iOS/Resources/en.lproj` / `ja.lproj` の `InfoPlist.strings`（`CFBundleDisplayName` / `CFBundleName` = 「Un-deta」/「うん、出た。」、BOM なし UTF-8）を作成（MAUI が Platforms/iOS/Resources を自動で同梱）。テスト `Resources/IosLocalizationTests`（plist の値・各言語のアプリ名・キーは2つだけ・書式・リストした言語ごとに lproj がある）9件追加（計2097件）
- 判断: csproj の `ApplicationTitle`（Un-deta）は既定の名前としてそのまま残し、コメントだけ更新。Info.plist の変更は増分ビルドでは .app に反映されないことがあった（`--no-incremental` で反映を確認）
- 画面の確認: iOS（iPhone 17 / iOS 27.0）のホーム画面で、英語では `docs/screenshots/appname-en-ios.png`「Un-deta」、端末の言語を日本語（`defaults write -g AppleLanguages` → SpringBoard 再起動）にして `appname-ja-ios.png`「うん、出た。」を目視（切れなし）。言語設定は元（en-JP, ja-JP）に戻した
- verify.sh: ユニットテスト・ビルド・iOS の CFBundleLocalizations／InfoPlist.strings は NG なし（残りは Android の strings.xml・localeConfig・規約の必須項目・README・PLAN 残タスク＝後続タスク）
- 申し送り: 次は Android の `values` / `values-ja` の strings.xml（アプリ名）と `locales_config.xml`・`android:localeConfig`。MainActivity の Label もリソース参照にする必要がある

## 2026-11-28 4. Android の strings.xml と locales_config.xml
- やったこと: `Platforms/Android/Resources/values/strings.xml`（app_name = Un-deta）・`values-ja/strings.xml`（うん、出た。）・`xml/locales_config.xml`（en, ja）を追加し、AndroidManifest の application に `android:label="@string/app_name"` と `android:localeConfig="@xml/locales_config"` を付けた。テスト `Resources/AndroidLocalizationTests`（各言語のアプリ名・app_name だけ・BOM なし UTF-8 で aapt のエスケープが要る文字なし・locales_config が en/ja・各ロケールに values がある・manifest の localeConfig と label・MainActivity の Label が直書きでない）11件追加（計2108件）
- 判断: MainActivity には Label を付けない（application の label を引き継ぐ。付けるならリソース参照にすることをテストで検査）。csproj の ApplicationTitle は既定の名前として残した（マージ後の manifest の label は @string/app_name のまま上書きされないことを確認）
- 画面の確認: Android エミュレータ（API 36）の設定「アプリの言語」に English / 日本語 が出ること（`docs/screenshots/l10n-app-languages-android.png`）、日本語を選ぶと選択済みになること（`l10n-app-languages-ja-android.png`）、アプリが日本語で表示されること（`l10n-applocale-ja-home-android.png`）を目視。APK の `aapt2 dump badging` で `application-label-ja:'うん、出た。'`（既定は Un-deta）を確認。ランチャーのアプリ名は端末の言語に従うが、adb（root で persist.sys.locale / system_locales）では端末の言語が切り替わらず日本語のアプリ名は画面では未確認。設定は元に戻した
- verify.sh: ユニットテスト・ビルド・Android の localeConfig は NG なし（残りは規約の必須項目・README・PLAN 残タスク＝後続タスク）
- 申し送り: 次は英語・日本語での確認タスク。端末の言語の切り替えは adb の setprop では効かなかったので、設定アプリの UI（システム > 言語）で日本語を追加・先頭にするのがよさそう。終わったら英語に戻す

## 2026-11-28 4. 英語・日本語それぞれでスクリーンショットを撮って確認
- やったこと: `tests/.../Resources/LocalizationScreenshotTests`（`docs/screenshots/l10n-device-{en,ja}-{画面}-{android,ios}.png` がそろい、縦長の PNG として読め、英日で中身が違うこと）を先に書いて Red を確認。Android エミュレータ（API 36）で端末の言語を設定アプリの UI（言語を追加 → 日本語を先頭へドラッグ →「変更」）で切り替え、launcher / home / calendar / heatmap / backup / about / terms を英日で撮影（日本語は修正ダイアログ `l10n-device-ja-calendar-dialog-android.png` も）。iOS（iPhone 17 / iOS 27.0）は `simctl spawn … defaults write -g AppleLanguages`・`AppleLocale` と SpringBoard の再起動で切り替えて home を英日で撮影。テスト15件追加（計2141件）
- 確認結果: 全画面で文言・日付（「Saturday, November 28, 2026」/「2026年11月28日（土）」）・月（「November 2026」/「2026年11月」）・曜日（Sun…/日…）・ヒートマップの月（Aug…/8月…）・件数（6 days / 6日）・規約 HTML（英語版は「Japanese version is the official version」）が端末の言語に追従。崩れ・切れ・重なりなし。ランチャーのアプリ名は英語「Un-deta」、日本語「うん、出た…」（ランチャーの幅で省略。HUMAN_TODO に記録）
- 判断: コードの修正は不要だった。iOS はスワイプ・タップの許可が得られず、ホーム画面のアプリ名は前タスクの `appname-*-ios.png` に任せ、テストの対象を home に限定。日本語の「今日: 出た」などの半角コロンは resx 内で統一されているので変えない
- 後始末: Android は言語を English (United States) のみに戻し（persist.sys.locale / system_locales = en-US を確認）、記録したテストデータは `pm clear` で消去。iOS は AppleLanguages (en-JP, ja-JP)・AppleLocale en_JP に戻した
- 申し送り: verify.sh はユニットテスト・ビルド・多言語の検査に NG なし（残りは README・規約の必須項目・PLAN 残タスク＝後続タスク）。次は 5. AdaptiveLayout の適用。Android で端末の言語を切り替えるときは設定 UI の操作（`am start -a android.settings.LOCALE_SETTINGS` → `input draganddrop` で並べ替え）が確実

## 2026-11-28 5. 画面に AdaptiveLayout を適用
- やったこと: Core に `Layout/HomeLayoutPlan`（AdaptiveLayout から、ホームの3区画＝PrimaryArea〔見出し・催促・今日の状態・記録ボタン・N日・取り消し〕/ SecondaryArea〔カレンダー・ヒートマップ〕/ FooterArea〔導線〕の Grid 上の位置、最大幅〔Medium は 560＋左右の余白 20＝600、他は幅いっぱい〕、列のすき間 24、低い横向きで記録ボタンを横並び・「出た」のキャラクター 200→140、ColumnBounds でウィンドウ中央＝ヒンジがすき間に入ることの確認）を追加。MainPage を Grid（HomeGrid）＋3区画に組み替え、記録ボタンは FlexLayout（RecordButtons）にし、SizeChanged で `HomeLayoutPlan.For(AdaptiveLayout.For(Width, Height))` を当てる（前回と同じなら何もしない）。Backup / About / Legal の最大幅 576 の直書きを `x:Static`（HomeLayoutPlan.PageMaxWidth / AdaptiveLayout.MediumContentMaxWidth）に。テスト `HomeLayoutPlanTests`・`AdaptiveLayoutXamlTests` 35件追加（計2176件）
- 判断: 2列では見出し（今日の日付）も左の列に入れ、導線は2列にまたがる下の行に置いた。Expanded は最大幅を付けない（左右の余白が対称なので、すき間の中央＝ウィンドウの中央になり、開いた折りたたみ端末のヒンジに重ならない）
- 画面の確認（Android API 36、wm size/density と回転で模擬）: 縦 411dp `adaptive-compact-portrait-android.png`（1列）、617dp `adaptive-medium-android.png` と 701dp `adaptive-medium-foldopen-portrait-android.png`（約 560 で中央寄せ）、横 914×411dp `adaptive-short-landscape-android.png` / `-bottom-`（2列＋ボタン横並び、スクロールで導線まで届く）、841×701dp `adaptive-expanded-foldopen-android.png`（同幅2列、すき間がほぼ中央）、1067dp `adaptive-expanded-wide-android.png`。iOS は iPhone 17 縦 `adaptive-compact-portrait-ios.png`、iPad Pro 13 縦 `adaptive-expanded-ipad13-ios.png`（2列）を目視。崩れ・切れ・重なりなし。iPhone 横は回転の許可が得られず未確認。端末設定（wm size/density・回転）は元に戻し、iPad シミュレータは停止
- 申し送り: 回転・幅の変更の後や、iPad の初回表示でヒートマップが最新の週までスクロールされていない（Dec〜May あたりを表示）。次の「実行中のサイズ変化への追従」タスクで、サイズ変化時にヒートマップを最新の週へスクロールし直すこと

## 2026-11-28 5. 実行中のサイズ変化への追従と状態の保持
- やったこと: Core に `Theme/HeatmapScrollAnchor`（ヒートマップの横スクロール位置を「右端＝最新の週からの距離」で覚え、見える幅が変わったら同じ距離になるずらし量を返す。最初・列が増えたとき・Reset 後は最新の週。大きさが変わる途中の古い幅でのスクロール通知は無視、範囲外は丸め、1 未満は最新扱い）を追加し、HeatmapView の「最初の1回だけ」フラグ（`_scrollPending`）を置き換えた（GridScroll の SizeChanged で Arrange、Scrolled で位置を記録）。テスト `HeatmapScrollAnchorTests` 12件と `Layout/SizeChangeStateTests`（HeatmapView の配線、カレンダーの曜日の再判定、画面の状態を持つ ViewModel が Singleton、Android の Activity がサイズ変化で作り直されない ConfigurationChanges）14件を追加（計2202件）
- 判断: 前回の申し送り（サイズ変化後に最新の週へ戻らない）は「常に最新へ戻す」ではなく「ユーザーが選んだ位置（右端からの距離）を保つ」で解決（最新を見ていれば最新のまま）。表示中の月などの状態は Singleton の ViewModel が持ち、Android は ConfigurationChanges で Activity を作り直さないので、コード側の追加は不要だった
- 画面の確認（Android API 36）: カレンダーを October 2026 にしてヒートマップを過去（Jun〜Oct）へスクロール `docs/screenshots/resize-before-portrait-android.png` → 横向き `resize-landscape-android.png` / `resize-landscape-calendar-android.png`（2列、月・位置そのまま）→ 縦に戻す `resize-back-portrait-android.png` / `resize-back-portrait-heatmap-android.png`（位置そのまま）→ 最新へ戻して `resize-at-latest-portrait-android.png` → wm size 2208x1840（開いた折りたたみ相当）`resize-foldopen-android.png`（2列、最新の週が右端、October のまま）→ 元に戻す `resize-foldclose-android.png` / `resize-foldclose-heatmap-android.png`。崩れ・切れ・重なりなし。回転・wm size は元に戻した。iOS は操作できないため実機の確認なし（ビルドは verify.sh で通過）
- verify.sh: ユニットテスト・ビルドは NG なし（残りは README・規約の必須項目・PLAN 残タスク＝後続タスク）
- 申し送り: 次は Android の設定（ConfigurationChanges・ResizeableActivity・向き）と iOS の設定の確認。iPad の初回表示・分割表示でヒートマップが最新の週を見せるかは、スクリーンショットのタスク（iPad 全画面・分割表示）で確認すること

## 2026-11-28 5. Android / iOS のウィンドウ設定の確認
- やったこと: 設定はすでに SPEC どおりだった（MainActivity の ConfigurationChanges 6種、ResizeableActivity・向きの固定なし、Info.plist は UIRequiresFullScreen なし・iPhone 縦横・iPad 4方向・UIDeviceFamily 1/2）。それを守るテスト `Layout/PlatformWindowSettingsTests`（ConfigurationChanges 6種、Android の .cs/.xml に ResizeableActivity=false がない、App 全体に ScreenOrientation・RequestedOrientation・縦横比の固定がない、UIRequiresFullScreen が plist・csproj・iOS コードにない、向き・端末の種類、MauiSplashScreen による起動ストーリーボードを plist で上書きしない、コードで向きを狭めない）14件を追加（計2216件）。Red は一時的に UIRequiresFullScreen・ResizeableActivity=false・ScreenOrientation を入れ、UpsideDown を消して4件失敗を確認し、元に戻した
- 判断: UIApplicationSupportsMultipleScenes は false のまま（Split View / Slide Over / Stage Manager は1シーンでも参加でき、状態は Singleton の ViewModel が1つ持つ設計のため複数ウィンドウは不要）。Android の resizeableActivity は targetSdk 36 の既定（true）に任せ、明示しない
- 確認: マージ後の AndroidManifest（obj）で configChanges=density|orientation|smallestScreenSize|screenLayout|screenSize|uiMode・screenOrientation なし、端末の dumpsys で resizeMode=RESIZE_MODE_RESIZEABLE・SCREEN_ORIENTATION_UNSPECIFIED。Android エミュレータ（API 36）の履歴画面から「Split screen」で設定アプリと上下分割できることを `docs/screenshots/platform-splitscreen-android.png` で目視（崩れなし）、分割は解除して全画面に戻した。iOS はビルド済み .app の Info.plist で UILaunchStoryboardName=MauiSplash・UIRequiresFullScreen なしを確認（シミュレータ操作はなし）
- 申し送り: 次はセーフエリア。iPad の分割表示・iPhone 横の実画面確認はスクリーンショットのタスクで行う

## 2026-11-28 5. セーフエリア（ノッチ・Dynamic Island・システムバー）を守る
- やったこと: Core に `Layout/SafeAreaPolicy`（文字入力のない画面は `Container`＝バー・ノッチ・切り欠きを避ける、文字入力のある画面は `All`＝さらにキーボードも避ける。None にはしない）を追加し、全 ContentPage に `SafeAreaEdges` を明示（Main / About / Legal = Container、貼り付け欄のある Backup = All）。テスト `Layout/SafeAreaTests`（方針の値、ContentPage の一覧、各画面の値が方針どおり、XAML・C# にセーフエリアを無視する設定〔SafeAreaEdges None・IgnoreSafeArea・UseSafeArea=False〕がない、Android でインセット・切り欠きの扱いを上書きしない、iOS でステータスバーを隠さない）13件を追加（計2229件）。Red は方針が "Default" を返す仮実装で8件失敗を確認
- 判断: MAUI 10 の既定値（ドキュメント上は None＝端から端まで）に頼らず明示した。背景色はバーの裏まで塗られたまま、内容だけ内側に入る
- 画面の確認: Android（API 36、上にパンチホール）縦 `docs/screenshots/safearea-portrait-android.png` / `-portrait-bottom-`（ステータスバーの下から、ナビゲーションバーの上まで）、横 `safearea-landscape-android.png` と逆向き `safearea-landscape-reverse-android.png`（切り欠きのある側を 128px 避ける）、バックアップ画面 `safearea-backup-top-android.png` と貼り付け欄にフォーカスした `safearea-backup-keyboard-android.png`（欄がキーボードに隠れない）。iOS（iPhone 17）縦 `safearea-portrait-ios.png`（Dynamic Island の下から、ホームインジケータの上まで。変更前は下端まで流れていた）。崩れ・切れ・重なりなし。iPhone 横は回転の許可が得られず未確認。回転設定は元に戻した
- 申し送り: verify.sh はユニットテスト・ビルドに NG なし（残りは README・規約の必須項目・PLAN 残タスク＝後続タスク）。次はスクリーンショットのタスク（iPhone 横で左右のセーフエリアも確認すること）

## 2026-11-28 5. スクリーンショットで確認（端末・大きさ・文字サイズ）
- やったこと: `tests/.../Layout/DeviceMatrixScreenshotTests`（`docs/screenshots/matrix-*.png` 10枚がそろい、PNG として読め、向き〔縦長／横長〕が場面どおり、文字サイズ最大と通常で中身が違う）を先に書いて Red（11件失敗）を確認してから撮影（計2240件）。Android（API 36）は折りたたみを wm size で模擬: 閉じた＝1080x2400 `matrix-fold-closed-android.png` / `-bottom-`、開いた＝2208x1840 `matrix-fold-open-android.png` / `-bottom-`、文字サイズ最大（font_scale 2.0）で `matrix-fontmax-fold-open-android.png` / `matrix-fontmax-fold-closed-android.png`。iOS は iPhone 17 縦 `matrix-iphone-portrait-ios.png`、iPad Pro 13 縦（全画面）`matrix-ipad-full-ios.png`、文字サイズ最大（`simctl ui content_size accessibility-extra-extra-extra-large`）で `matrix-fontmax-iphone-ios.png` / `matrix-fontmax-ipad-ios.png`
- 確認結果: 閉じた状態は1列、開いた状態は同幅2列（すき間がほぼ中央）で導線まで届く。文字サイズ最大でも切れ・重なりなし（Android 開いた状態で曜日が頭文字 S M T… に切り替わる、iPhone は見出しが折り返して下へ流れる）。iPad の初回表示でヒートマップが最新の週を右端に見せていることも確認（前々タスクの懸念は解消）。気づいた点: iPad の文字サイズ最大でカレンダーの数字がマスいっぱい、‹ › ボタンが縦長の楕円になる（切れはない）
- 未撮影（simctl で操作できないため。HUMAN_TODO に記録）: iPhone 横向き（左右のセーフエリア含む）、iPad 横向き、iPad 分割表示（Split View / Slide Over / Stage Manager）、iPhone Duo の外画面／内画面。Android の実機の折りたたみ AVD（ヒンジの姿勢）も未使用（wm size で模擬）
- 後始末: Android は wm size reset・font_scale 1.0（density 420 のまま）を確認。iPhone 17 と iPad Pro 13 の content_size は large に戻し、iPad は停止（iPad に入れたアプリは削除）
- 申し送り: 次は 6. 規約・ポリシー（terms.ja.html / terms.en.html）。verify.sh の NG は README・規約の必須項目・PLAN 残タスクのみ

## 2026-11-28 6. terms.ja.html / terms.en.html
- やったこと: `tests/.../Legal/TermsContentTests`（ja/en の必須見出し〔サービス内容・医療機器・免責・禁止事項・規約の変更・準拠法／Service・Medical device・Disclaimer・Prohibited・Changes・Governing law〕、本文の必須内容〔医療機器ではない・診断・治療・医療機関・データの消失・故意又は重大な過失・消費者契約法・日本法・合意管轄・端末の中だけ、英語は "not a medical device" 等〕、英語版に日本語版が正本、運営者・mailto・制定日、下書きの印なし、インライン style のみ＋color-scheme＋prefers-color-scheme: dark、lang、効能表現なし、日英の見出し数一致）を先に書いて Red（17件失敗）を確認し、全8条の規約を ja/en で書いた（テスト計2280件）
- 判断: 免責は消費者契約法に配慮し「故意又は重大な過失を除く」＋軽過失は通常生ずべき直接の損害に限る形に。規約の変更は民法の定型約款の変更の規定に従う形、合意管轄は運営者の住所地の地方裁判所（住所を出さないため裁判所名は書かない）。制定日は仮に 2026年11月28日（HUMAN_TODO に追記）
- 画面の確認（Android API 36）: 英語 `docs/screenshots/terms-en-{top,middle,bottom}-android.png`、ダーク `terms-en-dark{,-bottom}-android.png`、日本語（`cmd locale set-app-locales` でアプリの言語だけ ja-JP）`terms-ja-{top,bottom}-android.png`。崩れ・切れ・重なりなし、ダークでも読める。アプリの言語・ダークモードは元に戻した（iOS は未確認）
- 申し送り: verify.sh の規約（terms）の NG は解消。残りは README・privacy の必須項目・PLAN 残タスク。次は privacy.ja.html / privacy.en.html（アプリの言語の切り替えは `adb shell cmd locale set-app-locales com.kenmro.undeta --locales ja-JP`、戻すときは `--locales ""` が手軽）

## 2026-11-28 6. privacy.ja.html / privacy.en.html
- やったこと: `tests/.../Legal/PrivacyContentTests`（ja/en の必須見出し〔収集・保存場所・外部送信・配信元・OS のバックアップ・バックアップファイル・端末の変更・お問い合わせ・改定／collect・Where your records are stored・Analytics・App Store・OS backups・Backup files・Changing devices・Contact・Changes〕、本文の必須内容〔一切収集しません・端末の中だけ・アナリティクス・Cookie・インターネット・iCloud バックアップ・自動バックアップ・保存先・利用者自身・アプリを削除・新しい端末・返信、英語は "does not collect any" 等〕、英語版に日本語版が正本、Apple / Google のプライバシーポリシーへのリンク、リンクはその2つと mailto とページ内だけ、運営者・問い合わせ先・制定日、下書きの印なし、インライン style＋ダーク、lang、効能表現なし、日英の見出し数一致）を先に書いて Red（47件失敗）を確認し、全9節のポリシーを ja/en で書いた。見出し・本文・href の取り出しを `Legal/LegalHtml` にまとめ、TermsContentTests もそれを使うように整理（テスト計2336件）
- 判断: 実装に合わせて書いた（INTERNET 権限なし→インターネットに接続しない、AndroidManifest の allowBackup=true と iOS の既定→OS のバックアップに含まれうる、書き出しは OS の共有画面で保存先を選ぶ、復元前に before-restore.zip を端末内に1つ保存）。お問い合わせメールで受け取るアドレスと内容は「返信のためだけに使う」と明記（アプリを通じた収集はしない、と区別）。制定日は規約と同じ仮の 2026年11月28日（HUMAN_TODO に追記）
- 画面の確認（Android API 36）: 英語 `docs/screenshots/privacy-en-{top,middle,bottom}-android.png`、日本語（アプリの言語だけ ja-JP）`privacy-ja-{top,middle,bottom}-android.png`、日本語ダーク `privacy-ja-dark-{top,bottom}-android.png`。本文の崩れ・切れ・重なりなし、ダークでも読める。気づいた点: 日本語のときネイティブの見出し「プライバシーポリシー」が字間のせいで2行になり「ー」だけが次の行に出る（HTML ではなく LegalPage のヘッダー。後続のタスクで字間・文字サイズの縮小か1行に収める対応を検討）。アプリの言語・ダークモードは元に戻した（iOS は未確認）
- 申し送り: verify.sh の privacy の NG は解消。残りは README・PLAN 残タスク。次は「規約・ポリシーの記述と実装の整合を確認するテスト」（外部送信なし↔INTERNET 権限なし、OS のバックアップの記述↔allowBackup、問い合わせ先↔ExternalLinks.ContactEmail などを結ぶとよい）

## 2026-11-28 6. 規約・ポリシーの記述と実装の整合を確認するテスト
- やったこと: `tests/.../Legal/LegalImplementationConsistencyTests`（36件、計2372件）を追加。「インターネットに接続しない」↔ AndroidManifest に uses-permission が1つもない・App/Core のコードにネットワーク API なし・Directory.Packages.props に解析／クラッシュレポート系のパッケージなし、「OS のバックアップに含まれうる」↔ allowBackup="true"・fullBackupContent／dataExtractionRules／backupAgent なし・iOS でバックアップ除外をしない、保存先は利用者が選ぶ ↔ Share.Default.RequestAsync、復元前の退避は1つだけ ↔ BackupRestorer の固定パス、問い合わせ先（mailto と本文のアドレス）↔ ExternalLinks.ContactEmail、全リンクが LegalLinkPolicy で止められない、ページ内リンク先の id がある、外部資源なし（CSP が `default-src 'none'; style-src 'unsafe-inline'` ちょうど・https:// は href の中だけ・http:// なし・legal フォルダは4ファイルだけ）、題名（title/h1）↔ resx の About_TermsTitle/PrivacyTitle、状態名「出た」「ちょっと出た」/"Done" "A little" ↔ resx、日英で h2 の id が同じ順・制定日が同じ日
- Red: 英語版プライバシーポリシーの復元前の退避が "keeps one copy" で日本語版の「1つだけ」（上書き）と食い違っていたため失敗 → "keeps only one copy ... (replacing any earlier copy)" に直して Green。ほかのテストは一時的に ACCESS_NETWORK_STATE 権限・allowBackup=false・英語の h1 と制定日の変更を入れて4件失敗することを確認し、元に戻した
- PLAN: 指示により「7. 仕上げ」の先頭に「日本語の LegalPage ヘッダー『プライバシーポリシー』が2行になり『ー』だけ次の行に出る」問題のタスクを追記（今回は直していない）
- verify.sh: ユニットテスト・ビルドは NG なし（残りは README なし・PLAN 残タスク＝後続タスク）。申し送り: 次は `docs/store/` のストア申請用の下書き（データの収集なし・データセーフティの回答案は、このテストで結んだ実装の事実＝権限なし・外部送信なし・OS バックアップは既定のまま、に合わせる）

## 2026-11-28 6. ストア申請用の下書き docs/store/
- やったこと: `tests/.../Store/StoreDraftsTests`（68件、計2440件）を先に書いて Red（ファイルがなく65件失敗）を確認してから、`docs/store/app-store-privacy.md`（Do you … collect data → No＝データの収集なし、トラッキングなし、プライバシーポリシー URL・サポート URL は要設定）、`google-play-data-safety.md`（collect or share → No、広告 No、権限なし・SDK なし・バックアップ ZIP は利用者が選ぶ先へ）、`listing.ja.md` / `listing.en.md`（「## key」ごとにアプリ名・サブタイトル・プロモーション用テキスト・キーワード・簡単な説明・詳しい説明・連絡先）を作成
- テストの中身: 項目がそろう、ストアの文字数の上限（30/30/170/100/80/4000）、キーワードの形、アプリ名が strings.xml・InfoPlist.strings と同じ、連絡先が ExternalLinks.ContactEmail と同じ、説明文に医療機器ではない・端末の中だけ・インターネットに接続しない・状態名など、全ファイルに効能表現なし（便秘・健康・改善／constipation・health・improve 等を広めに禁止）、回答案が PrivacyInfo.xcprivacy（収集データの種類・トラッキングなし）と AndroidManifest（uses-permission なし）に食い違わない
- 判断: 「収集」は Apple / Google の定義（端末の外へ送って保持）に沿って「なし」と回答。年齢区分・輸出コンプライアンス・カテゴリは参考として書き、人間の判断に回した（HUMAN_TODO に追記）
- 申し送り: verify.sh の NG は README なし・PLAN 残タスクのみ。次は「7. 仕上げ」の日本語 LegalPage ヘッダーの折り返しの修正

## 2026-11-28 7. 日本語の LegalPage ヘッダーの折り返しを直す
- やったこと: Core に `Layout/PageHeaderLayout`（余白 20・左右の列 48・すき間 8、題名は 20・字間 0、題名の列の幅と題名の幅の見積もり〔全角 1em・半角 0.62em〕、1行に収まるかの判定）を追加し、LegalPage の題名に `FontSize` / `CharacterSpacing` を x:Static で指定（Headline スタイルの 24・字間 2 を上書き）。テスト `Layout/PageHeaderLayoutTests`（15件、計2455件）: 字間 0・大きさ 18〜22、列の幅の計算と Medium の頭打ち、全角／半角の見積もり、以前の値では 411dp でも収まらないこと、日英の題名（利用規約・プライバシーポリシー／Terms of Use・Privacy Policy）が幅 360dp で1行、XAML の列・余白・題名の指定が Core の値どおりで MaxLines / LineBreakMode なし。Red は仮実装（24・字間 2・見積もり 0）で10件失敗を確認
- 判断: 原因は Headline の CharacterSpacing=2（Android では約 0.125em）で全角10文字が題名の列（411dp 端末で 259dp）を超えていたこと。ホームなどの Headline は変えず、LegalPage の題名だけ小さく・字間なしにした。文字サイズを大きくしたときは省略せず折り返す
- 画面の確認（Android API 36、1080x2400・420dpi）: 日本語 `docs/screenshots/legal-header-privacy-ja-android.png`（「プライバシーポリシー」が1行）・`legal-header-terms-ja-android.png`、英語 `legal-header-privacy-en-android.png`。崩れ・切れ・重なりなし。アプリの言語は `--locales ""` で戻した（iOS は未確認）
- 申し送り: verify.sh の NG は README なし・PLAN 残タスクのみ。次は「セキュリティの見直し」

## 2026-11-28 7. セキュリティの見直し
- やったこと: CLAUDE.md「依存パッケージとセキュリティ」を src/ 全体と照合。テストを先に書いて Red を確認（7件）してから直した（計2476件）。①書き出した ZIP を共有シートが返った直後に消していた → Android では共有シートを出した時点で返るため、保存先を選ぶ前にファイルが消えていた（エミュレータで共有シート表示中に cache に ZIP がないことを確認）。渡せなかったときだけすぐ消し、渡せた ZIP は次の書き出しの前（`DeleteTemporaryFiles`）と次回起動時に消すよう変更（SPEC「共有後（または次回起動時）に消す」の範囲）。②暗号化の印があるエントリを読んでいた → `IsEncrypted` で拒否（NotZip）。③細工された DB が WAL のヘッダーだと、読み取り専用でも -wal / -shm が作業ディレクトリに残った → `ExtractedBackup.Dispose` で横のファイル（-wal / -shm / -journal）も消す
- 追加の検査（通ったものは回帰防止）: 未対応の圧縮方式（LZMA・BZIP2・AES）は NotZip、`Security/SourceSecurityTests`（SQL を補間・連結で組まない／値はパラメータ／BackupDatabaseReader の SQL は定数だけ／ログ API を使わず AddDebug は #if DEBUG の中だけ／例外メッセージを補間で組まず ex.Message を画面に出さない／Process.Start・動的コード実行なし／WebView は LegalPage だけで、遷移は OnNavigating で判定し HtmlWebViewSource に BaseUrl なし／Android の WebView のスクリプト・ネットワーク・ファイルアクセスを切る／テストの一時ファイルは TempDirectory）
- 問題なしと判断: Zip Slip（エントリ名は完全一致で照合し、展開先は GUID の名前）、ZIP 爆弾（読みながら 20MB/64KB/50MB で打ち切り）、ハッシュ・integrity_check・スキーマ・全行の検証と適用前の自動退避、記録データをログ・例外に出さない、外部通信なし。iOS の WKWebView の JavaScript は切っていない（CSP でスクリプト不可・遷移も停止。HUMAN_TODO に記載）
- 画面の確認（Android API 36）: 2回目の書き出しの共有シート `docs/screenshots/security-export-share-android.png`。共有シート表示中も cache に ZIP が残り、2回目の書き出しで前の ZIP が消えて1つだけ、アプリの再起動で消えることを確認。端末の設定は変えていない（書き出しで付いた last_backup_at は削除して元に戻した）。iOS は操作できず未確認
- 申し送り: verify.sh の NG は README なし・PLAN 残タスクのみ。次は README.md（日本語）

## 2026-11-28 7. README.md（日本語）
- やったこと: `tests/.../Docs/ReadmeTests`（83件、計2559件）を先に書いて Red（README なしで83件失敗）を確認してから README.md を作成。SPEC「品質」の必須項目（概要・使い方・プライバシー方針の要約・開発環境・ビルド/実行/テスト・プロジェクト構成・ストア公開前のチェックリスト）を ## 見出しで検査し、書いた事実が実際と一致すること（SDK 版↔global.json、依存5パッケージ↔Directory.Packages.props、アプリ ID・iOS 15/API 24↔csproj、問い合わせ先↔ExternalLinks.ContactEmail、バッククォートのパスが実在）、コマンド例に RuntimeIdentifier・依存追加コマンドがないこと、効能表現がないことも検査
- 判断: 使い方の文言はアプリの resx に合わせた（PWA 版の引っ越しはアプリ内では「Web 版」表記である旨を併記）。チェックリストは HUMAN_TODO.md の「ストア公開前に必須」「実機での確認」を要約し、詳細は HUMAN_TODO.md を正とした。画面のタスクではないためスクリーンショットはなし
- verify.sh: ユニットテスト・ビルドは NG なし。残りは PLAN 残タスク（最終レビュー）のみ。申し送り: 次は「最終レビュー」（SPEC.md の全項目の照合）

## 2026-11-28 7. 最終レビュー（照合）とカレンダーのマスの押せる範囲
- やったこと: SPEC.md の全項目を実装・テスト・verify.sh・スクリーンショットと1つずつ照合し、照合表 `docs/final-review.md`（87行、判定は「満たす」「満たす（実機確認は人間）」「人間の判断」）を作成。`tests/.../Docs/FinalReviewTests`（SPEC の全 ## セクションがある、4列・決めた判定だけ、「未実装」なし、人間の行は HUMAN_TODO と書く、表のパスが実在）を先に書いて Red（14件）を確認してから表を書いた
- 未実装を1つ発見→PLAN に追記して実装: カレンダーのマスの押せる範囲が、マスのすき間 4 と今日の外枠の余白 3 のぶん小さかった（390pt で約 36pt）。Core に `Layout/CalendarTapTarget`（グリッドのすき間 0、見た目は内側に 2 離して描く、押せる高さ 58＝見た目 48＋余白、`GridWidth` / `TapWidth` は HomeLayoutPlan と同じ計算）を追加し、CalendarView はマス全体を透明なボタン、その下に入力を受けない Border で塗り・枠・今日の外枠を描くよう変更（曜日の列もすき間 0 で揃えた）。テスト `Layout/CalendarTapTargetTests`（18件、仮実装で18件失敗を確認）。計2591件
- 画面の確認（Android API 36、411dp）: `docs/screenshots/calendar-tap-target-android.png`。見た目は以前と同じ（マス・すき間・今日の外枠）、uiautomator でボタンが 127×153px＝48.4×58dp、すき間（1日と9日の間）をタップして修正ダイアログが開く、未来の日（29日）は enabled=false で押しても何も出ないことを確認。iOS は未確認
- 判断: 幅は7等分なので 375pt 以下・360dp 以下の端末では 44 / 48 に届かない（物理的に不可）。照合表では「人間の判断」とし HUMAN_TODO に記載。PLAN の「最終レビュー」は、追加したタスクの後にもう一度照合して完了にするため未完了のまま
- 申し送り: 次は「最終レビュー」の再確認（照合表を見直し、verify.sh が PLAN 残タスク以外 NG なしなら完了にする）


## 2026-11-28 7. 最終レビュー（再確認）— 完了
- やったこと: カレンダーのマスの修正の後に、`docs/final-review.md` の照合表を SPEC.md の全セクション（コンセプト〜品質）と改めて突き合わせた。各項目の実装・テスト・スクリーンショットがそろっており、新たな未実装はなかった（INTERNET 権限なし・UIRequiresFullScreen なし・書き込みのトランザクション・Resume での更新・英語規約の必須見出しなどを抜き取りで再確認）。照合表に再確認の一文を追記し、PLAN の「最終レビュー」を完了にした
- verify.sh: 全体で PASS（終了コード 0）。ユニットテスト 2591件すべて成功、Android・iOS のビルド成功、PLAN の残タスクなし
- 申し送り: 残りは人間の対応のみ（HUMAN_TODO.md: アプリ ID・署名・ストア申請、規約の法的確認、iOS／実機での確認、375pt 以下・360dp 以下の端末でのマスの幅の判断など）
- **完了**: PLAN.md の未完了タスクはなく、`bash scripts/verify.sh` はすべて通った

## 2026-11-28 8. Android の「アプリごとの言語」が効かない問題の修正（オーナーの動作確認で発見）
- やったこと: `AppCulture`（Core）を追加し、言語タグ→カルチャ（拡張付きタグは言語だけで作り直す、und・不正は null）、アプリごとの言語を優先して端末の言語にフォールバックする `Resolve`、アプリ全体への `Apply` をテストで固定（+22件）。Android の MainApplication.OnCreate と MainActivity.OnCreate で、画面を作る前に反映する
- 判断したこと: 原因は2つ。.NET の CurrentUICulture がアプリごとの言語を反映しないことと、`Resources.Configuration` の言語が AppCompat により端末の言語（en-US）で上書きされること（ログで確認）。そのため Android 13 以降は `LocaleManager.ApplicationLocales` を先に読む
- 確認: エミュレータで `cmd locale set-app-locales ... ja-JP` の後に起動すると日本語（「2026年11月28日（土）」）になる（docs/screenshots/android-per-app-language-ja.png）。verify.sh は PLAN の残タスク以外 NG なし
- 申し送り: アプリを開いたまま言語を切り替えたときは、次にアプリを起動し直すまで前の言語のまま（各画面の文字列を起動時に DI のシングルトンへ渡しているため）。即時反映するには文字列の作り方の見直しかアプリの再起動が必要で、HUMAN_TODO.md に記録した

## 2026-11-28 9. 日付を指定した記録を当日と同じ操作感にする（SPEC 4 の改訂）
- やったこと: 修正ダイアログ（OS のアクションシート）をやめ、下から出る記録シートにした。Core に `DayRecordSheetViewModel`（見出し＝日付、記録済みの強調、記録を消すは記録があるときだけ、キャラクターを選ぶとすぐ `Result` が決まりホームと同じ `CelebrationEffect` を出す、動きを減らす設定では控えめ、`CloseDelay`＝演出の長さ、2回目の選択は無視）と `IDaySheetService` を追加。`CalendarViewModel` は選んだらすぐ保存（演出中に後ろのカレンダーが変わる）、シートが閉じてから `DayBumped` を出す（出た／ちょっと出たで保存できたときだけ）。文言は既存キーを再利用し、読み上げ用に `CalendarEdit_Recorded`（「出た（記録済み）」）を追加。テストを先に書いて Red（コンパイルエラー→App 側の検査12件）を確認、計2668件
- App: `DayRecordSheetPage`（透明なモーダル、ページの背景を暗くして角丸カードを下から出す。外側のタップ・下へのスワイプ・戻るボタンでキャンセル、選んだら演出の後に閉じる。iOS は OverFullScreen）、`MauiDaySheetService`、演出は `Controls/CelebrationView` に切り出してホームと共用、`CalendarView` は `DayBumped` でマスを 1→1.15→1（300ms）弾ませる（動きを減らす設定では弾ませない）
- 画面の確認（Android API 36、アプリの言語は未設定＝端末の英語で表示）: `docs/screenshots/day-sheet-recorded-android.png`（記録済みの「出た」が枠で強調、Clear record と Cancel）。ダークモード、録画（過去の日→Done→演出→閉じる→マスが弾む、A little、記録済みの日で Clear record、外側のタップでキャンセル）、戻るボタンでのキャンセルも確認。最初はカードが画面いっぱいに広がったため、ScrollView の高さを中身に合わせるよう直した。確認で付けた記録は消して元に戻した
- 申し送り: iOS はシミュレータの操作の許可がなく画面は未確認（ビルドのみ。HUMAN_TODO に記載）

## 2026-11-28 8. 記録シートの演出の位置の修正（オーナー向けの動作確認で発見）
- やったこと: 記録シートで「すっきり！」の吹き出しが見出しの日付に重なっていたので、演出をキャラクター（「出た」）の頭の上に出すよう移した（docs/screenshots/day-sheet-celebration-ja-android.png、日本語・Android で確認）
- 気づいたこと: シートの下のナビゲーションバーの部分は暗い背景のまま（カードの色にならない）。ページはセーフエリアの内側に置く決まり（SafeAreaPolicy とテスト）のためで、今回は変えていない
- verify.sh: 全体で PASS

## 2026-11-28 8. カレンダーの記録がある日にキャラクターを小さく出す（SPEC 追記、オーナー承認済み）
- やったこと: Core に `Theme/CalendarCellIcon`（「出た」は PooCharacter.Large・高さ 20、「ちょっと出た」は Mini・高さ 13、未記録・未来は出さない、幅は縦横比から、「出た」の濃い塗りの上では体と顔の色を反転、数字の下にとっておく高さ `ReservedHeight`）とテスト `Theme/CalendarCellIconTests`（16件、先にコンパイルエラーの Red を確認）。CalendarView はボタン（押せる高さ 58 は同じ）の下側の Padding でキャラクターのぶんをとり、数字の下に入力を受けない・読み上げ対象外の PooView を置く。計2687件
- 判断: 記録の有無で数字の高さが揃うよう、すべてのマスで同じ高さをとっておく（数字はマスの上寄り）。PooView に Margin を付けると下の余白のぶん縦につぶれて描かれた（MeasureOverride が余白を含めないため）ので、ContentView の Padding で包んだ
- 画面の確認（Android API 36、日本語）: `docs/screenshots/calendar-icons-ja-android.png`（数字とキャラクターが重ならない、塗り分け・今日の外枠はそのまま）、`calendar-icons-font-large-ja-android.png`（文字サイズ 2 倍で行が伸び、数字・キャラクターとも切れない）。ダークモードも目視（反転色で見える）。iOS は未確認（HUMAN_TODO）
- 申し送り: 次は「まとめて記録」モード

## 2026-11-28 8. カレンダーの「まとめて記録」（SPEC 追記、オーナー承認済み）
- やったこと: CalendarViewModel に `IsBulkMode`・`BulkStatus`、Start/Finish/ChooseBulkDone/ChooseBulkLittle のコマンド、`TapInBulk`、なぞりの `BeginBulkStroke`/`ContinueBulkStroke`/`EndBulkStroke`（最初に触れた過去の日で記録か解除かを決め、同じなぞりで同じマスは2度変えない、未来は対象外、変わったマスごとに `DayBumped`）。モード中は EditDayCommand（読み上げのダブルタップも）がシートを出さずに直接記録・解除。CalendarLabels に指の位置からマスを引く `CellAt`、モード中のマスの読み上げのヒント、種類のボタンの「選択中」ヒント。文言は resx（ja/en、英語の完了は記録の「Done」と区別して「Finish」）。テスト（CalendarBulkModeTests・CalendarBulkLabelsTests・CalendarBulkXamlTests・文言、+92件）を先に書いて Red（コンパイルエラー→App 側 13件）を確認、計2779件
- App: 見出しの下に「まとめて記録」ボタン、モード中は使い方・種類（選んでいる方を強調色の塗り＋太枠）・完了。マスの上に `CalendarPaintSurface`（Android はタッチで親に RequestDisallowInterceptTouchEvent、iOS は触れた時点で Began になる UIGestureRecognizer）を重ね、位置を Core に渡すだけ。CalendarView は同じ月ならマスを作り直さずに更新する（なぞる間・弾む間に作り直さない）。モードに入ると使い方を、モード中にマスが変わると新しい状態を読み上げる
- 画面の確認（Android API 36、日本語）: `docs/screenshots/calendar-bulk-ja-android.png`、録画（タップ→横になぞって記録→ちょっと出たでなぞる→記録済みからなぞって解除→縦になぞる→タップで解除。リポジトリには入れない）。縦になぞってもマスの位置が変わらない（ページがスクロールしない）、完了後は同じ縦の操作でページがスクロールする、ホームの「前回」とヒートマップのまとめ（6日／4日）が更新されることを確認。確認で付けた記録はエミュレータに残っている
- 申し送り: iOS と TalkBack / VoiceOver での操作は未確認。ホームの「前回の…」の行が出入りしてなぞる途中でマスが1行ずれる件と合わせて HUMAN_TODO に記載

## 2026-11-29 まとめて記録: なぞる途中でカレンダーが1行ずれる問題
- やったこと: `CalendarViewModel` で、なぞっている間（IsBulkStrokeActive）は記録が変わっても `RecordsChanged` を出さずに持っておき、`EndBulkStroke`（指を離す・取り消し・「完了」）で1回だけ出すようにした。カレンダー自身のマスはなぞっている間も変わる。テスト4件追加・1件の期待値を「なぞり1回で知らせ1回」に変更（計2783件）。Red は2件失敗を確認
- 判断: ホームの行の高さを常にとっておく案は、記録がない日にも空白ができて見た目が変わるため採らなかった。ずれ自体は指を離した後に起きるので害はない
- 画面の確認（Android API 36、日本語、記録なしから）: 2行目の上端近くを横になぞって 8〜14日だけが記録され、指を離した後に「前回の『出た』から15日」が出てカレンダーが下へずれることを確認（`docs/screenshots/calendar-bulk-no-row-shift-ja-android.png`）。iOS は未確認

## 2026-11-29 9. ホームの「データはこの端末の中だけに保存されます…」を消す（SPEC 改訂）
- やったこと: ホームの見出しの下の文言を削除し、使わなくなった `HomeTexts.LocalOnly` と resx の `Home_LocalOnly`（ja/en）も消した。「このアプリについて」の `About_LocalOnly` はそのまま。テスト `Layout/HomeNoticeTests`（5件）を先に書き、4件が期待どおり失敗するのを確認してから実装。HomeLabelsTests のテスト用文言から LocalOnly を外した（旧仕様の項目）。計2782件
- final-review.md の行を「このアプリについてに明記（ホームには出さない）」に改めた
- 画面の確認（Android API 36、日本語）: `docs/screenshots/home-no-notice-ja-android.png`（アプリ名・日付の下にすぐ今日の状態が来る。崩れなし）

## 2026-11-29 9. 説明文を「ⓘ」の吹き出しにする（SPEC 4・5 の改訂）
- やったこと: Core に `InfoBubbleViewModel`（IsOpen・ToggleCommand・Open/Close、閉→開のときだけ `Opened` で読み上げる文を渡す、`IsAvailable` が false なら開かず閉じる）、`InfoBubbleGroup`（開くのは1つだけ・`CloseAll`＝外側のタップ）、`InfoBubblePlacement`（ⓘ の真下に矢印、吹き出しは最大幅 320 で欄からはみ出さない）。`CalendarLabels.BulkInfo`（まとめて記録の間だけ ⓘ、抜けたら閉じる）・`HeatmapLabels.Info`、ⓘ の読み上げ `Common_InfoButton`（「説明」/「About this」）。テスト `InfoBubbleTests`・`InfoBubbleXamlTests` を先に書き Red（コンパイルエラー→App 側9件）を確認。CalendarBulkXamlTests の「Texts.BulkInstruction が XAML にある」は新仕様の「BulkInfo がある」に改めた。計2829件
- App: `InfoButton`（48×48、丸と「i」は図形で描く）、`InfoBubble`（文字色を背景にした反転色、タップで閉じる、開いたら SemanticScreenReader で読む）、`OverlayLayout`（最初の子の大きさだけで決まり、吹き出しは重ねるだけ＝下がずれない）。MainPage の HomeGrid のタップで全部閉じる
- 判断: カレンダーの ⓘ は「まとめて記録」の間だけ出す（使い方の文がモード中の操作の説明で、通常時にはタップで記録シートが出るため誤解を招く）。入ったときの使い方の読み上げは従来どおり
- 画面の確認（Android API 36、日本語）: `info-bubble-calendar-ja-android.png`、`info-bubble-heatmap-ja-android.png`、`info-bubble-calendar-dark-ja-android.png`（ダーク）、`info-bubble-calendar-font-large-ja-android.png`（文字サイズ 2 倍、欄の右端に寄せて切れない）。外側・吹き出し・ⓘ の再タップ・「完了」で閉じることを uiautomator で確認。iOS と読み上げは未確認（HUMAN_TODO）

## 2026-11-29 9. 幅 600 以上を2列にする（SPEC「折りたたみ端末・大画面・回転」の改訂）
- やったこと: `AdaptiveLayout` で Medium も2列に。`HomeLayoutPlan` は2列で Primary(0,0)・Footer(1,0)・Secondary(0,1, RowSpan 2)、`RowCount`・`LastRowFills`（最後の行を Star にして導線をホームのすぐ下に詰める）・`ShowTabs` を追加。Core に `HomeTabsViewModel`（シングルトン、選択・表示・読み上げのヒント「タブ」「タブ、選択中」、`SelectionChanged`）と `HomeTabsTexts`、resx `Home_TabHint`・`Home_TabSelectedHint`（タブ名は各欄の見出しのキーを再利用）。ヒートマップの説明から「上の」「above」を外した（2列では隣のタブのため）。テストを先に書き Red（コンパイルエラー→App 側4件）を確認。計2855件
- 旧仕様のテストを新仕様に改めた: AdaptiveLayoutTests の Medium＝1列・最大幅 560 → 2列、HomeLayoutPlanTests の Medium 1列／Expanded の導線が2列にまたがる → 2列は左に導線、839 と 840 で組み方が変わる → 同じ、CalendarTapTargetTests の 600・839 で 48dp 以上 → 2列の 600〜840 は下回ってよい（高さは保つ）
- App: MainPage の右の区画にタブ（Border＋2つの Button、選択中は強調色の塗り＋太字）。カレンダー・ヒートマップは作り直さず ContentView の IsVisible で切り替え（表示中の月・まとめて記録・ヒートマップの位置を保つ）。タブを切り替えたら吹き出しを閉じる。iOS で CornerRadius 999 だと選択中のタブの塗りが消えたので 22 にした
- 画面の確認: Android（API 36、日本語）`fold-two-column-calendar-ja-android.png`（≈700dp）、`fold-two-column-heatmap-ja-android.png`、`fold-two-column-bulk-ja-android.png`（2列でなぞって 2〜6日を記録、吹き出し）、`fold-landscape-expanded-heatmap-ja-android.png`（横向き ≈840dp でタブが保たれる）、`phone-compact-ja-android.png`（スマホ幅は縦並び・タブなし）。iPhone Duo シミュレータの内画面 `iphone-duo-inner-two-column-ios.png`。wm size / density は元に戻し、確認で付けた記録は消した

## 2026-11-29 5. ヒートマップを1年（1月〜12月）ごとにして ‹ › で年を切り替える（SPEC 5 の改訂）
- やったこと: `YearHeatmap.Build(records, year, today)`（1月1日〜12月31日、`HeatmapDay.IsFuture`、集計は今日まで）、`RecordRepository.GetOldestDate`（`SELECT min(date)`、入力なし）、`HeatmapViewModel` に Year/MinYear/CanGoPrevious/CanGoNext と Previous/NextYearCommand（読み直しても選んだ年を保ち、戻れる範囲＝いちばん古い記録の年〜今年に詰める。年が明けたら今年表示のときだけ新しい年へ）、`HeatmapLabels` に YearTitle/YearSummary/FocusColumn、`HeatmapCell.Opacity`（未来 0.4）、resx（`Heatmap_Summary` を「{0}に「出た」日…」/「Days with Done in {0}…」、YearSummary・前の年/次の年）。App はカレンダーと同じ ‹ ›（CalendarNavButton）と年の見出し・まとめ、未来を薄く描く。テストを先に書き Red（コンパイルエラー）を確認、計2920件
- 旧仕様のテストを新仕様に改めた: YearHeatmapTests（直近365日→年ごと）、HeatmapViewModelTests（直近1年・コマンドなし→年の切り替えコマンドだけ）、HeatmapLabelsTests、HeatmapScrollAnchorTests（右端からの距離→最初の位置からの距離）、LocalizedTextsTests の読み上げ文。HeatmapTexts は (年, 出た, ちょっと) の3引数にした
- 判断: 横スクロールの最初の位置は、今年は今日の列が右端に見える位置（右の月見出しの余白ぶん未来も少し見える）、過去の年は1月。サイズが変わっても最初の位置からの距離を保ち、年を切り替えたら最初の位置へ戻す
- 画面の確認（Android API 36、日本語、2023〜2026 年にまとめて記録で記録）: `heatmap-year-current-ja-android.png`（2026年、› 無効、今日の外枠と未来が薄い）、`heatmap-year-past-ja-android.png`（2025年、1月から、‹ › とも有効）、2023年で ‹ が無効になること、`heatmap-year-two-column-ja-android.png`（wm size 1840x2208 で2列、2025年のまま。タブを往復しても2025年）。wm は元に戻し、記録は pm clear で消した。iOS は未確認（HUMAN_TODO）

## 2026-11-29 2列でカードの見出しがタブと重複する件
- やったこと: `HomeLayoutPlan.ShowSectionHeadings`（2列では false）を追加し、CalendarView / HeatmapView に `ShowHeading`（見出しの文字を隠し、見出しの行＝ⓘ を右に寄せる）を足して MainPage から当てる。テスト: HomeLayoutPlanTests に2件の確認、InfoBubbleXamlTests に3件（計2923件）。Red はコンパイルエラーで確認
- 画面の確認（Android API 36、1840x2208・420dpi で Fold 相当、日本語）: 2列のカレンダー（まとめて記録中）とこれまでの記録で見出しが消え、ⓘ が右上に出ること（`docs/screenshots/fold-two-column-no-heading-{calendar,heatmap}-ja-android.png`）、スマホ幅では見出しが出ることを確認。wm size / density は戻した
- 気づいた点: 2列（約 700dp）のまとめて記録で「ちょっと出た」ボタンの文字が2行に折り返す（切れはない。次の項で修正）。iOS は未確認

## 2026-11-29 まとめて記録のボタンの折り返し
- やったこと: Core に `Layout/BulkControlsFit.FinishOnSecondRow`（種類のボタンが文字の幅に届かないなら「完了」を2行目に回す。幅不明なら1行）とテスト5件、CalendarView はボタンの文字の幅を測って並べ替える（XAML テスト1件、計2930件）。Red はコンパイルエラーで確認
- 画面の確認（Android API 36、日本語）: Fold 相当（1840x2208・420dpi）で「出た｜ちょっと出た」が1行ずつ、「完了」が2行目の全幅（`docs/screenshots/fold-two-column-bulk-buttons-ja-android.png`）。スマホ幅に戻すと3つが1行に戻ることを確認。wm size / density は戻した。iOS は未確認

## 2026-11-29 iOS での動作確認（iPhone Duo シミュレータ）
- やったこと: `dotnet build -f net10.0-ios` → simctl で iPhone Duo に入れて起動し、内画面（951×669pt、2列）・外画面（466×678pt、1列）・半開き（110°）で操作した。コードの変更なし
- 確認できたこと（iOS）: 2列でタブ「カレンダー｜これまでの記録」の切り替え、カードの見出しなしで ⓘ が右上、まとめて記録で「出た」を横になぞって 8〜14日だけ記録（1行ずれなし）、「ちょっと出た」に切り替えてタップで記録、同じ種類の記録済みの日をタップで解除、ⓘ の吹き出しの開閉、ヒートマップの年（2026年、記録が今年だけなので ‹ を押しても変わらない）、マスのキャラクター表示。内画面の幅では3つのボタンが1行に収まり（Fold 相当の Android より広いため）、外画面でも1行。外画面は1列で見出し＋ⓘ。外⇔内・半開きでタブが保たれる
- スクリーンショット: `iphone-duo-inner-bulk-drag-ios.png`、`iphone-duo-inner-info-bubble-ios.png`、`iphone-duo-inner-heatmap-tab-ios.png`、`iphone-duo-outer-bulk-buttons-ios.png`、`iphone-duo-half-open-after-unfold-ios.png`
- 気づいた点: 外画面で下までスクロールしてから開くと、ページのスクロール位置がそのまま残り、タブが画面の上に隠れた状態から始まる（上にスクロールすれば出る。崩れではない）。シミュレータに確認用の記録が残っている。未確認: VoiceOver、iOS で「完了」が2行目に回る幅（内画面は広く、該当しない）

## 2026-11-29 開閉で1列↔2列が切り替わったらスクロールを先頭に戻す（オーナー判断「先頭に戻す」）
- やったこと: `HomeLayoutPlan.ShouldScrollToTop(previous, next)`（列の数が変わったときだけ true、最初の組み立てと同じ列数の回転・大きさの変化では false）を追加。MainPage の ScrollView に `HomeScroll` と名前を付け、ApplyLayout で組み直したあと `ScrollToAsync(0, 0, false)` で戻す。テスト 2939 件。
- 確認: iPhone Duo シミュレータで外画面を下までスクロール→開く と、先頭（タブが見える位置）から表示された（docs/screenshots/iphone-duo-unfold-scroll-top-ios.png）。内画面をスクロール→閉じる でも先頭に戻った。
- 判断: スマホの横向き（幅600以上）も2列なので、縦↔横の回転でも先頭に戻る（列の数が変わるため）。追加したテストのデータ（844×390 を「1列のまま回転」としていた）は誤りだったので1列のままの例に直した。
- 申し送り: Android（Fold の開閉）では未確認。
- 追記（Android で確認）: エミュレータ（wm size で Fold 相当に切り替え）で、1列を下までスクロール→開いた縦（1840×2208）・開いた横（2208×1840、ページが画面より長い）のどちらも先頭（タブが見える位置）から表示。2列をスクロール→閉じる（1080×2400）でも先頭に戻った。修正は不要（docs/screenshots/fold-unfold-landscape-scroll-top-android.png、fold-close-scroll-top-android.png）。エミュレータの大きさは元に戻した。

## 2026-11-29 ストア公開の準備（オーナー依頼「プレイストアと App Store で公開したい」）
- やったこと: 公開手順書 `docs/store/publishing-guide.md`（アカウント・公開ページ・アプリ ID・Android の鍵と AAB・iOS の証明書と IPA・各 Console での入力・審査前の確認・用意済みのもの）を作成。ストア用スクリーンショット（iPhone 17 Pro Max 1320×2868 ×3、iPad Pro 13 2064×2752 ×1、Android 1080×2160 ×3、日本語）と Google Play のアイコン 512・フィーチャーグラフィック 1024×500（ja/en）を作成。StoreAssetsTests（画像の大きさ・手順書の見出し・署名のパスワードを env: で渡すこと）を追加。テスト 2954 件。
- 判断: スクリーンショットはサンプルの記録（PWA のバックアップ文字列を生成して読み込み、Android はデバッグビルドの run-as で同じ DB を入れた）で撮影。Google Play の縦横比 2:1 の上限に合わせ、Android は 1080×2400 を 1080×2160 に縮めて左右を背景色で埋めた。ステータスバーは 9:41 に固定。
- できなかったこと: リリースビルド（`dotnet publish -c Release`）の確認は権限で止められたため未実施（手順書にコマンドを記載）。署名・アカウント・アップロード・審査は人間の作業（CLAUDE.md・SPEC のとおり）。
- 申し送り: emulator-5554 は別プロジェクト（FlagsRally の AVD）が使っていたので触らず、MAUI_Emulator_API_36 を 5556 で起動して撮影し、終了した。英語表示のスクリーンショットは未作成。

## 2026-11-29 英語表示のストア用スクリーンショット
- やったこと: 日本語と同じ構成・同じサンプルの記録で、英語表示のスクリーンショットを追加（`docs/store/screenshots/ios-6.9-en` ×3、`ipad-13-en` ×1、`android-phone-en` ×3〔1080×2160 に縮めて左右を背景色で埋めた〕）。StoreAssetsTests に英語のフォルダを加え、手順書・HUMAN_TODO を更新。テスト 2957 件。
- 確認: iOS は `-AppleLanguages (en)`、Android は `cmd locale set-app-locales ... en-US` で切り替え、全画像を目視（文字の切れ・重なりなし）。
- 申し送り: Android は MAUI_Emulator_API_36 を 5556 番で起動して撮影し、終了した（5554 の別プロジェクトの AVD には触れていない）。シミュレータも終了済み。

## 2026-11-29 iPad のストア用スクリーンショットを追加（オーナーが iPad シミュレータの操作を許可）
- やったこと: iPad Pro 13（2064×2752）で「これまでの記録」タブと「バックアップ」画面を日本語・英語で撮影し、`ipad-13-ja` / `ipad-13-en` を各3枚にした。StoreAssetsTests の iPad の最低枚数を3に、手順書の枚数を更新。目視で切れ・重なりなし。シミュレータは終了。

## ストア用の公開ページ（GitHub Pages）
- やったこと: `site/`（index・privacy・terms・support、日本語と英語）を追加。プライバシーポリシーと利用規約はアプリ内 HTML の本文をそのまま載せ、`PublicSiteTests` で一致・外部資源なしを確認。手順書と回答案に URL（https://ken-mro.github.io/un-deta-native/privacy.html ほか）を記入
- 判断: PWA 版のサイトとは別に、このリポジトリの gh-pages ブランチ（`git subtree split --prefix site`）で公開する。docs/ ごと公開しないため
- 申し送り: アプリ内の規約を直したら `site/` も同じ本文に直し、gh-pages を作り直して push する。Play Console はアプリ作成・掲載情報（日英）・申告の一部まで入力済み（詳細は HUMAN_TODO.md）
- 追記（同日）: Play Console にプライバシーポリシー URL を入れてデータセーフティを確定。App Store Connect で Bundle ID 登録・アプリ作成・日英の文とスクリーンショット・App 情報・年齢区分（9+）・価格（無料）を入力。App Store Connect の必須の iPhone 枠が 6.1/6.3 インチ（1206×2622）だったため `ios-6.3-ja/en` を追加（StoreAssetsTests）。残りは HUMAN_TODO.md「Console で残っている作業」

## 2026-12-06 iPhone Duo のスクリーンショットと App Store のヘッダー・検索結果の画像
- やったこと: シミュレータ（iPhone Duo）で外側の画面（1398×2034・3枚）と内側の画面（2853×2007・2枚）を日英で撮影し `docs/store/screenshots/iphone-duo-{outer,inner}-{ja,en}` に置いた。ヘッダー（3840×1646）と検索結果（3840×2560）の画像を、キャラクターの形（PooCharacter）とヒートマップ風の四角で作り `docs/store/graphics/` に置いた（文字なし・透過なし・主な絵は安全領域内）。StoreAssetsTests と手順書を更新。
- 判断: サンプルの記録はシミュレータの日付（12/6）に合わせて7日ずらし、これまでのスクリーンショットと同じ「前回から1日」の見た目にした。外側の画面の右の黒い帯は端末のステータスバー領域なのでそのまま。
- 申し送り: App Store Connect のアセットライブラリに12件を上げ、下書きの審査提出に入れ、オーナーの確認を得て審査へ提出した。審査通過後にバージョンのプロダクトページで選ぶ（HUMAN_TODO.md）。
- 追記（同日）: 12件とも承認された。オーナーの了承を得て、バージョン 1.0 のヘッダーと検索結果を公開した（英語は日本語の画像を自動で使う）。iPhone Duo の枠は配信中のバージョンには追加できないため、次のバージョンの提出時に選ぶ（HUMAN_TODO.md）。

## 2026-12-06 iPhone Duo で全幅にする（1.0.1）
- やったこと: iPhone Duo（シミュレータ）で、アプリの窓が右のステータスバーの帯を除いた枠に縮められていた（起動画面から）。設定アプリや FlagsRally（27.1 の SDK でビルド）は全幅。原因は iOS 27.0 の SDK でビルドしていたこと。`UnDeta.App.csproj` で iOS だけ `ValidateXcodeVersion=false` にし（PlatformWindowSettingsTests）、`DEVELOPER_DIR=/Applications/Xcode.app/Contents/Developer`（Xcode 27.2）でビルドすると、内側・外側の画面とも全幅になった（ステータスバーはアプリの背景の上に重なり、中身は安全領域の内側）。バージョンを 1.0.1（ビルド 2）に上げ、手順書に Xcode 27.1 以降でビルドすることを書いた。
- 判断: .NET for iOS 27.0.10722 は Xcode 27.0 向けで、27.2 に対応した版は入っていない。ワークロードは更新せず、KakeiboApp・FlagsRally と同じく版の検査を外す方法にした（オーナーの了承済み）。
- 申し送り: `xcode-select` は Xcode 27.0 のまま。iOS のビルドとシミュレータでの確認・IPA の作成は `DEVELOPER_DIR` で 27.1 以降の Xcode を選ぶ（verify.sh は既定の Xcode でビルドする）。
- 追記（同日）: プルリク ken-mro/un-deta-native#1 をマージし、main から Xcode 27.2 で 1.0.1（ビルド 2）の IPA を作って Transporter でアップロード。App Store Connect のバージョン 1.0.1 に iPhone Duo のスクリーンショット（日英）と新機能の文を入れ、ビルドを選んで審査へ提出した（Waiting for Review）。
