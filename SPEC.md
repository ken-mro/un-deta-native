# SPEC: うん、出た。ネイティブ版（un-deta native / iOS・Android）

公開中の PWA 版（https://ken-mro.github.io/un-deta/ 、仕様は `reference/pwa/SPEC-pwa.md`）を、.NET MAUI で iOS / Android のネイティブアプリにする。
見た目・言葉づかい・記録のルールは PWA 版にそろえる。PWA 版のロジックとデザインは `reference/pwa/` を参照して移植する（`reference/` はアプリに含めない）。

## コンセプト
- 大人向けの、うんちが出たことを1タップで記録する日記アプリ
- 記録項目は「出た」「ちょっと出た」のみ。出たときに1タップで記録する（形状・量・色などは入れない。「出てない」は記録しない）
- 少し笑えるけど下品すぎない、すっきりしたデザイン。うんちのキャラクターのボタン（PWA 版の SVG）を使う
- 効能はうたわない（「便秘改善」「健康になる」、英語の "improve your health" "relieve constipation" 等は NG）。あくまで「記録」アプリ
- UI は日本語と英語（後述「多言語」）

## 技術方針
- .NET 10（`global.json` で SDK を固定）、.NET MAUI。対象は **iOS 15 以上**と **Android 7.0（API 24）以上**のみ
- 構成（スケルトン作成済み）
  - `src/UnDeta.Core/` … UI に依存しないロジックと ViewModel（`net10.0` のクラスライブラリ。MAUI を参照しない）
  - `src/UnDeta.App/` … MAUI アプリ本体（画面・プラットフォーム固有処理・DI の組み立て）
  - `tests/UnDeta.Core.Tests/` … xUnit v3 のユニットテスト（Microsoft.Testing.Platform で `dotnet test --project tests/UnDeta.Core.Tests`）
- MVVM: CommunityToolkit.Mvvm（`ObservableObject` / `[ObservableProperty]` / `[RelayCommand]`）。ViewModel は Core に置き、OS 機能（時計、ファイル共有、ファイル選択、ダイアログ、設定保存、モーション設定など）はインターフェース経由で注入してテスト可能にする
- XAML はコンパイル済みバインディング（`x:DataType`）を使う。`XC0022/XC0023/XC0025` はエラー扱い（`Directory.Build.props`）
- 依存パッケージは `Directory.Packages.props` にあるものだけ（Microsoft.Maui.Controls、Microsoft.Extensions.Logging.Debug、CommunityToolkit.Mvvm、Microsoft.Data.Sqlite、xunit.v3）。ZIP は標準の `System.IO.Compression`、ハッシュは `System.Security.Cryptography` を使う
- **外部通信は一切しない**: Android に `INTERNET` 権限を付けない。`HttpClient` 等のネットワーク API を使わない。アナリティクス・クラッシュレポート・広告・Web フォント・リモート画像なし
  - 例外は「ユーザーが自分でタップしたリンクを OS のブラウザ／メールアプリで開く」ことだけ（`Launcher` / `Email`）。アプリ内 WebView は同梱 HTML だけを表示し、外部 URL を読み込まない
- データは端末内のみ。「このアプリについて」に「データはこの端末の中だけに保存されます」と明記（ホームには出さない）
- 日付の境界は端末のローカル時刻で判定。アプリを開いたまま日付が変わったとき、復帰時（Resume）にも表示を更新する

## データ
- SQLite（Microsoft.Data.Sqlite）。ファイルは `FileSystem.AppDataDirectory/undeta.db3`
- スキーマ（`PRAGMA user_version` でバージョン管理。現在 1。将来の移行に備えて移行処理の仕組みを作る）
  - `records(date TEXT PRIMARY KEY /* YYYY-MM-DD */, status INTEGER NOT NULL CHECK (status IN (1, 3)), updated_at TEXT NOT NULL /* ISO 8601 UTC */)`
  - `meta(key TEXT PRIMARY KEY, value TEXT NOT NULL)` … `last_backup_at` など
- 状態値: 0=未記録（行を持たない）, 1=出た, 3=ちょっと出た（PWA 版のバックアップ値と同じ番号。2 は旧「出てない」で、読み込み時は未記録として捨てる）
- SQL は必ずパラメータ化する（文字列連結で組み立てない）。書き込みはトランザクションで行う
- 記録データ（日付・状態）をログに出さない

## 機能
1. ホーム: 今日の日付（言語に合わせた表記）、大きな「出た」キャラクターボタンと、小さめの「ちょっと出た」キャラクターボタン（PWA 版の SVG を移植。押すと少し縮む）。押したときに気持ちいい演出（「すっきり！」／「ちょっとすっきり」）。OS の「視差効果を減らす」（iOS）／「アニメーションを削除」（Android）が有効なら演出は控えめにする
2. 今日の記録の状態表示と「今日の記録を取り消す」
3. 「前回の『出た』から N日」を表示（「ちょっと出た」も起点に含める。今日記録していれば表示しない、記録が1件もなければ表示しない。PWA 版 `since.js` と同じ仕様をテストで固定）
4. 月のカレンダー: 見出し「YYYY年M月」/「November 2026」とその月の「出た N日（ちょっと M日）」。前後の月へ移動（今月より先には進めない）。日曜始まり。「出た」は塗り、「ちょっと出た」は薄い塗り＋枠で区別。今日を強調。未来の日は押せない。日付をタップすると、その日の記録シート（下から出る。見出しはその日の日付。ホームと同じ大きな「出た」と小さめの「ちょっと出た」キャラクターボタン、その日の記録済みの状態を強調、「記録を消す」「キャンセル」）。キャラクターを押すとホームと同じ演出（「すっきり！」／「ちょっとすっきり」。OS の動きを減らす設定では控えめ）をしてからシートが閉じ、そのマスが少し弾む。過去の日も当日と同じ楽しさでつけられるようにする。記録がある日は、日付の数字の下にホームと同じキャラクターを小さく出す（「出た」は大きめ、「ちょっと出た」は小さめ。塗り分けも残す。マスの外枠・押せる範囲は変えない）。「まとめて記録」: カレンダーの見出し付近のボタンで入り、「出た」／「ちょっと出た」の選択と「完了」を出す。その間は日付をタップしても記録シートを出さず、選んだ種類で直接記録する（選んだ種類で記録済みの日をタップすると未記録に戻す。別の種類の日は選んだ種類に変える）。指でなぞると、なぞった日をまとめて記録する（なぞり始めのマスで決める: 選んだ種類で記録済みのマスから始めたら、なぞった日をすべて未記録に戻す。それ以外は、なぞった日をすべて選んだ種類で記録する）。未来の日は対象外。なぞっている間は画面をスクロールしない。変わったマスは少し弾む（大きな演出はしない。動きを減らす設定では弾まない）。読み上げでも、モード中はタップで同じように記録・解除できる。モードの説明文は常には出さず、見出しの右の「ⓘ」（情報）アイコンをタップすると吹き出しで出す（もう一度タップするか外側をタップすると閉じる。重ねて表示し、下の内容はずらさない。読み上げでは「説明」ボタンとして読み、開くと説明を読む）。マスは 44pt（iOS）／48dp（Android）以上（1列のとき。2列で幅が 600〜840 のときは下回ってよい。高さは保つ）
5. 1年（1月〜12月）ごとのヒートマップ（GitHub の草のような表示）。最初は今年を表示し、見出しの下の ‹ ›（カレンダーと同じ形）と「YYYY年」/「2026」で年を切り替える。戻れるのはいちばん古い記録がある年まで（記録がなければ今年だけ）、今年より先には進めない。今年の今日より先の日は未来として薄く表示する。**見るだけ**（タップしても反応しない）。表示中の年の「出た N日（ちょっと M日）」を出し、読み上げ用に「YYYY年に『出た』日: N日（ちょっと M日）」をまとめて伝える。凡例は「出た」「ちょっと出た」「未記録」。「見るだけです。修正や取り消しはカレンダーから」などの説明文は常には出さず、カレンダーのまとめて記録と同じ「ⓘ」アイコンの吹き出しで出す
6. ダークモード（OS 設定に追従）。配色は PWA 版 `reference/pwa/styles.css` の色を使う
7. 「このアプリについて」: 利用規約・プライバシーポリシー（アプリ内でオフライン表示）、問い合わせ先（メールアプリを開く）、バージョン、「データはこの端末の中だけに保存されます」

## バックアップ（DB の ZIP）
- **書き出し**: 「バックアップを作成」で ZIP を作り、OS の共有シート（`Share.RequestAsync` + `ShareFileRequest`）で渡す。iOS は「"ファイル"に保存」、Android は Google ドライブ／ファイルなどへ保存できる
  - ファイル名: `undeta-backup-YYYYMMDD-HHmmss.zip`（ローカル時刻）
  - 中身はちょうど2ファイル:
    - `manifest.json` … `{"format":"un-deta-backup","formatVersion":1,"schemaVersion":1,"createdAt":"<ISO 8601 UTC>","appVersion":"<表示バージョン>","recordCount":<件数>,"files":{"undeta.db3":{"sha256":"<16進小文字>","size":<バイト数>}}}`
    - `undeta.db3` … DB のスナップショット（`VACUUM INTO` などで一貫した状態を一時ファイルに作ってから入れる。使用中の DB ファイルを直接 ZIP に入れない）
  - 一時ファイルは `FileSystem.CacheDirectory` に作り、共有後（または次回起動時）に消す
  - 書き出しに成功したら `last_backup_at` を更新する
- **復元**: 「バックアップから復元」で ZIP を選ぶ（`FilePicker`）
  - 検証（どれか1つでも満たさなければ、丁寧なエラーメッセージを出して何も変更しない）
    - ZIP として読める。ファイルサイズは 20MB 以下
    - エントリは `manifest.json` と `undeta.db3` の2つだけ（ほかのエントリ・ディレクトリ・パス区切りや `..` を含む名前は拒否）。**エントリ名をそのまま展開先のパスに使わない**（Zip Slip 対策）
    - 展開後のサイズ上限: `manifest.json` 64KB、`undeta.db3` 50MB。宣言サイズを信用せず、読みながら上限で打ち切る（ZIP 爆弾対策）
    - `format` / `formatVersion` が想定どおり（未知のバージョンは「アプリを最新にしてください」）
    - `undeta.db3` の SHA-256 とサイズが manifest と一致
    - DB を一時ファイルに書き出し、読み取り専用で開いて `PRAGMA integrity_check` が `ok`、`user_version` が対応範囲、`records` テーブルの列が想定どおり
    - 全行の日付が正しい `YYYY-MM-DD`、状態が 1 または 3（2 は未記録として捨てる。それ以外の値があれば拒否）
  - 検証に通ったら、内容（件数・最初と最後の日付）を見せて「上書き」「統合」を選ばせる。統合で同じ日に別の記録（出た／ちょっと出た）がある場合は、読み込む側を優先するか確認する
  - 適用前に、現在の DB を `FileSystem.AppDataDirectory/backups/before-restore.zip`（最新1つだけ保持、書き出しと同じ形式）に自動保存してから、1つのトランザクションで適用する
- **PWA 版からの引っ越し**: PWA 版の「バックアップ」でコピーした文字列を貼り付けて読み込める（形式は `reference/pwa/src/lib/backup-codec.js`。C# に移植し、`reference/pwa/backup-string-vectors.json` のテストベクタで互換性をテストする）。読み込み後の流れ（上書き／統合／衝突の確認）は ZIP の復元と同じ
- **催促**: 最後のバックアップから30日たったら、アプリ内で「バックアップしておく？」と促す（記録が1件以上ある場合のみ。PWA 版 `backup-reminder.js` と同じ判定）
- **機種変更の説明**: アプリ内に「古い端末でバックアップを作成 → ファイルを新しい端末へ（iCloud Drive／Google ドライブ／AirDrop など）→ 新しい端末のアプリで復元」の手順を表示
- OS 自体のバックアップ（iCloud バックアップ／Android の自動バックアップ）は OS の既定のままとし、その扱いをプライバシーポリシーに書く

## 折りたたみ端末・大画面・回転
Android の折りたたみ（Galaxy Z Fold / Flip、Pixel Fold など）、折りたたみ iPhone（iPhone Duo: 小さい外画面と大きい内画面）、iPad の分割表示・Stage Manager、回転で、表示が崩れないこと。
- ウィンドウ幅（dp / pt）で3段階に切り替える。判定は Core の純粋関数（例: `AdaptiveLayout.For(width, height)`）にしてテストする
  - **Compact**（幅 < 600）: 1列。上から 今日・ボタン・N日・カレンダー・ヒートマップ・バックアップへの導線
  - **Medium**（600 ≤ 幅 < 840）と **Expanded**（幅 ≥ 840）: 2列（開いた Galaxy Z Fold・Pixel Fold・iPhone Duo の内画面、iPad など）。左: ホーム（今日・ボタン・N日）・バックアップへの導線・「このアプリについて」への導線。右: カレンダーと「これまでの記録」（ヒートマップ）を縦に並べず、上のタブ「カレンダー｜これまでの記録」でウィジェットのように切り替える（選んでいるタブを強調、読み上げではタブとして選択中を伝える、サイズが変わっても選んだタブを保つ）。1列（Compact）では今までどおり縦に並べる。2列は**同じ幅**で、間に 24 以上のすき間をとる（本のように開いた折りたたみ端末で、ヒンジがすき間に来るようにする）
  - 高さが低い横向き（高さ < 480）では、ボタンを横に並べるなどして、スクロールすれば全部の操作に届くこと
- 実行中のサイズ変化（開く／閉じる、回転、分割表示）に、アプリを再起動せず状態を保ったまま追従する（`Window.SizeChanged` 等で再判定）
- Android: `MainActivity` の `ConfigurationChanges` に `ScreenSize | SmallestScreenSize | ScreenLayout | Orientation | UiMode | Density` を含める。`ResizeableActivity` を false にしない。画面の向きを固定しない
- iOS: `UIRequiresFullScreen` を使わない（iPad のマルチタスク・iPhone Duo の内外画面で全画面に引き伸ばされた黒帯表示にしない）。iPhone は縦・横、iPad は4方向すべてに対応
- 固定の幅・高さでレイアウトしない（最小サイズの指定は可）。幅 320 から 1400 まで、文字サイズ 200% でも文字が切れたり重なったりしない（スクロールで全部見られる）
- ノッチ・Dynamic Island・ステータスバー・ナビゲーションバー・ヒンジ付近の切り欠きに操作要素が重ならない（セーフエリアを守る）

## 多言語（日本語・英語）
- 表示文字列はすべて `src/UnDeta.Core/Resources/Strings/AppResources.resx`（英語、既定）と `AppResources.ja.resx`（日本語）に置く（ViewModel と画面の両方から使えるよう Core に置く）。XAML・C# に表示文字列を直書きしない（XAML に日本語を書かない。verify.sh で検査）
  - 強い型付けのクラスは、パッケージを足さずに MSBuild の `EmbeddedResource` メタデータ（`StronglyTypedLanguage="CSharp"`、`StronglyTypedClassName`、`StronglyTypedNamespace`、`StronglyTypedFileName="$(IntermediateOutputPath)AppResources.Designer.cs"`、`PublicClass="true"`）で生成する（キット作成時に動作確認済み）。XAML からは `x:Static` で参照する
- 端末の言語が日本語なら日本語、それ以外は英語。iOS は `Info.plist` の `CFBundleLocalizations` に `en` と `ja` を入れる。Android 13 以降の「アプリごとの言語」に対応する（`locales_config.xml` と `android:localeConfig`）
- アプリ名: 日本語「うん、出た。」、英語「Un-deta」（iOS は `en.lproj` / `ja.lproj` の `InfoPlist.strings`、Android は `values` / `values-ja` の `strings.xml`）
- 日付・月の表記、曜日の見出しは言語に合わせる（日曜始まりは共通）。英語は単数・複数を正しく（1 day / 2 days）
- 2つの resx のキーが一致すること、日本語・英語それぞれで文言が引けることをユニットテストで保証する
- 英語の言い回しも「記録」アプリであることを守る（効能をうたわない）

## 利用規約・プライバシーポリシー
- 日本語と英語の HTML を同梱し、アプリ内でオフライン表示する（言語に合わせて切り替え）
  - `src/UnDeta.App/Resources/Raw/legal/terms.ja.html`、`terms.en.html`、`privacy.ja.html`、`privacy.en.html`
  - 外部の CSS・画像・スクリプトを読み込まない（インラインのスタイルのみ）。ダークモードでも読める
  - 英語版には「日本語版が正本」と書く
- 運営者表記は「ken_mro」。問い合わせ先は bacon.dev.6396@gmail.com
- 制定日を記載
- 利用規約に含める: サービス内容、本アプリは医療機器ではなく診断・治療を目的としないこと、体調に不安がある場合は医療機関へ相談すること、データ消失を含む無保証・免責（消費者契約法に配慮し、故意・重過失を除く）、禁止事項、規約の変更、準拠法（日本法）・合意管轄
  - 英語版の見出しに `Medical device`（本文で "not a medical device"）、`Disclaimer`、`Prohibited`、`Governing law` を含める
- プライバシーポリシーに含める: 運営者は個人情報・記録データを一切収集しないこと、記録は端末内のみに保存されること、アナリティクス・Cookie・外部送信を行わないこと、配信元（App Store / Google Play）が配信に伴う情報を取得する可能性があること（各社のプライバシーポリシーへのリンク）、OS のバックアップ機能による扱い、バックアップ ZIP はユーザー自身が保存先を選ぶこと、端末変更・アプリ削除時のデータの扱い、問い合わせ先、改定
  - 英語版に `collect`、`device`、`App Store`、`Google Play`、`Contact` を含める
- 実装と矛盾する記述をしないこと（例: 外部送信なしと書くなら、INTERNET 権限なし・ネットワーク API 不使用を verify.sh で保証する）

## 品質
- README（日本語）: 概要、使い方、プライバシー方針の要約、開発環境（.NET SDK・ワークロード・Xcode・Android SDK・JDK）、ビルド・実行・テスト方法、プロジェクト構成、ストア公開前のチェックリスト（人間が行うこと）
- アクセシビリティ: すべてのボタンに読み上げ用の説明（`SemanticProperties.Description`）、見出しに `SemanticProperties.HeadingLevel`、十分なコントラスト、文字サイズの拡大に追従、VoiceOver / TalkBack で主要操作ができる
- 起動が速いこと（DB の初期化はバックグラウンドで、起動時に重い処理をしない）
- アプリの署名・ストア申請・公開はエージェントが行わない（人間が行う）
