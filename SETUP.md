# セットアップと実行（Ken 用）

PWA 版と同じ Ralph 方式のループです（`loop.sh` は PWA 版と同一）。違いは、アプリが .NET MAUI であることと、
スケルトンと依存パッケージ（許可リスト・ロックファイル）を最初から用意してあることです。

## 1. 必要なもの（キット作成時に確認した版）
- .NET SDK 10.0.401 以上（`~/.dotnet` へのユーザーインストール）と `maui` ワークロード
- Xcode 27.0（iOS シミュレータ）
- JDK 17（Homebrew の `openjdk@17`）と Android SDK（API 36）
- Claude Code

ターミナルで次を設定してからループを回します（`~/.zshrc` に入れておくと楽です）。

```bash
export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$HOME/.dotnet:$HOME/.dotnet/tools:$PATH"
export JAVA_HOME="/opt/homebrew/opt/openjdk@17/libexec/openjdk.jdk/Contents/Home"
export ANDROID_HOME="$HOME/Library/Android/sdk"
export PATH="$ANDROID_HOME/platform-tools:$ANDROID_HOME/emulator:$PATH"
```

## 2. 準備
```bash
unzip un-deta-native-kit.zip && cd un-deta-native
git init && git add -A && git commit -m "chore: ループ開発キット（MAUI）"
chmod +x loop.sh scripts/verify.sh
dotnet restore --locked-mode
```
- 任意: Android の折りたたみエミュレータを作っておくと、エージェントが折りたたみの表示をスクリーンショットで確認できます（`HUMAN_TODO.md` の「開発環境」）
- 任意: iPhone Duo のシミュレータがあれば、起動しておくと確認に使えます

## 3. まず1回だけ対話で試す（おすすめ）
```bash
claude
> PROMPT.md の指示に従って作業してください
```
1タスク分の動きと権限まわり（dotnet・xcrun simctl・adb が許可されているか）を確認してから、ループに移ります。

## 4. ループを回す
```bash
./loop.sh        # 既定で最大40回
./loop.sh 80     # タスクが多いので、回数を増やすのがおすすめ
```
- 終了条件は `scripts/verify.sh` が PASS すること。依存の許可リスト・ロックファイル・脆弱性監査、外部通信の禁止（INTERNET 権限なし等）、折りたたみ・大画面の設定、英日リソースのキー一致、規約の必須項目、ユニットテスト、Android（Debug / Release）と iOS シミュレータのビルド、PLAN.md 完了を機械的に判定します
- 3回連続でコミットが増えなければ自動停止します
- ログは `.loop-logs/`、進捗は `PROGRESS.md` と `git log`、画面は `docs/screenshots/` で確認できます

## 5. 完成後に人間がやること
- `HUMAN_TODO.md` の対応（アプリ ID、署名、規約・ポリシーの確認、ストアの申告）
- 実機（iPhone / 折りたたみ iPhone / iPad / Android の折りたたみ）での確認
- ストアへの提出（エージェントは行いません）
