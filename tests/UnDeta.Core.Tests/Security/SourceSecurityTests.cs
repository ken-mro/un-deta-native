using System.Text.RegularExpressions;

namespace UnDeta.Core.Tests.Security;

/// <summary>
/// セキュリティの見直し（CLAUDE.md「依存パッケージとセキュリティ」）をソースの検査で固定する。
/// SQL のパラメータ化、記録データをログ・例外に出さないこと、WebView を同梱 HTML の表示に絞ること、
/// 動的なコード実行をしないこと、テストの一時ファイルの置き場所。
/// ZIP・DB の検証と一時ファイルの後始末そのものは Backup / ViewModels のテストで確かめる。
/// </summary>
public sealed partial class SourceSecurityTests
{
    private const string MauiProgram = "src/UnDeta.App/MauiProgram.cs";
    private const string LegalPageXaml = "src/UnDeta.App/LegalPage.xaml";
    private const string LegalPageCode = "src/UnDeta.App/LegalPage.xaml.cs";

    // ---- SQL ----

    [Fact]
    public void SQLは文字列の補間や連結で組み立てない()
    {
        var checkedAssignments = 0;
        foreach (var (file, code) in Sources("src", "*.cs"))
        {
            foreach (Match m in CommandTextAssignmentRegex().Matches(code))
            {
                checkedAssignments++;
                var rhs = m.Groups["rhs"].Value.Trim();
                var isLiteral = rhs.StartsWith('"') && !rhs.Contains('{', StringComparison.Ordinal) && !rhs.Contains('+', StringComparison.Ordinal);
                var isRawLiteral = rhs.StartsWith("\"\"\"", StringComparison.Ordinal);
                var isMigrationConstant = rhs == "migration.Sql";
                var isLiteralHelper = rhs == "sql" && file == "src/UnDeta.Core/Backup/BackupDatabaseReader.cs";
                Assert.True(isLiteral || isRawLiteral || isMigrationConstant || isLiteralHelper, $"{file}: CommandText = {rhs}");
            }
        }

        Assert.True(checkedAssignments >= 15, "CommandText の代入が見つかりません");
    }

    [Fact]
    public void バックアップのDBの検証で使うSQLは定数だけ()
    {
        // BackupDatabaseReader の Execute / ScalarInt64 は引数の SQL をそのまま実行するので、呼び出しは文字列定数だけ
        var code = RepoFiles.ReadText("src/UnDeta.Core/Backup/BackupDatabaseReader.cs");
        var calls = Regex.Matches(code, @"\b(Execute|ScalarInt64)\(conn,\s*(?<arg>[^)]*)\)");
        Assert.NotEmpty(calls);
        foreach (Match call in calls)
        {
            var arg = call.Groups["arg"].Value.Trim();
            Assert.Matches(new Regex("^\"[^\"{+]*\"$"), arg);
        }
    }

    [Fact]
    public void 移行のSQLは定数だけで作る()
    {
        var code = RepoFiles.ReadText("src/UnDeta.Core/Storage/RecordRepository.cs");
        Assert.DoesNotMatch(new Regex(@"new\s+SchemaMigration\([^;]*\$"""), code);
    }

    [Fact]
    public void SQLの値はパラメータで渡す()
    {
        var code = RepoFiles.ReadText("src/UnDeta.Core/Storage/RecordRepository.cs");
        Assert.Contains("$date", code, StringComparison.Ordinal);
        Assert.Contains("Parameters.AddWithValue", code, StringComparison.Ordinal);
        Assert.DoesNotContain("string.Format", code, StringComparison.Ordinal);
    }

    // ---- ログ・例外 ----

    [Fact]
    public void アプリのコードはログを出さない()
    {
        foreach (var (file, code) in Sources("src", "*.cs"))
        {
            Assert.False(LoggingApiRegex().IsMatch(code), file + ": " + LoggingApiRegex().Match(code).Value);
        }
    }

    [Fact]
    public void デバッグ用のログ出力はDEBUGビルドだけ()
    {
        var code = RepoFiles.ReadText(MauiProgram);
        var add = code.IndexOf("AddDebug()", StringComparison.Ordinal);
        Assert.True(add >= 0);
        var ifDebug = code.LastIndexOf("#if DEBUG", add, StringComparison.Ordinal);
        var endIf = code.IndexOf("#endif", add, StringComparison.Ordinal);
        Assert.True(ifDebug >= 0 && endIf > add, "AddDebug は #if DEBUG の中に置く");
        Assert.DoesNotContain("#endif", code[ifDebug..add], StringComparison.Ordinal);
    }

    [Fact]
    public void 例外のメッセージを値の補間で組み立てない()
    {
        foreach (var (file, code) in Sources("src", "*.cs"))
        {
            Assert.False(InterpolatedExceptionRegex().IsMatch(code), file + ": " + InterpolatedExceptionRegex().Match(code).Value);
        }
    }

    [Fact]
    public void 例外のメッセージを画面に出さない()
    {
        // 失敗はダイアログの決まった文言で伝える（ex.Message には SQLite・OS の詳細が入りうる）
        foreach (var (file, code) in Sources("src", "*.cs"))
        {
            Assert.DoesNotContain("ex.Message", code, StringComparison.Ordinal);
            Assert.DoesNotContain(".StackTrace", code, StringComparison.Ordinal);
        }
    }

    // ---- 動的なコード実行・外部プロセス ----

    [Fact]
    public void 外部プロセスや動的なコード実行を使わない()
    {
        foreach (var (file, code) in Sources("src", "*.cs"))
        {
            Assert.False(DynamicCodeRegex().IsMatch(code), file + ": " + DynamicCodeRegex().Match(code).Value);
        }
    }

    // ---- WebView ----

    [Fact]
    public void WebViewの遷移はすべてLegalPageViewModelが判定する()
    {
        var xaml = RepoFiles.ReadText(LegalPageXaml);
        Assert.Contains("Navigating=\"OnNavigating\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Source=\"http", xaml, StringComparison.Ordinal);

        var code = RepoFiles.ReadText(LegalPageCode);
        Assert.Contains("e.Cancel = _viewModel.OnNavigating(e.Url)", code, StringComparison.Ordinal);
        // URL ではなく同梱 HTML の文字列を渡し、BaseUrl（読み込み元の上書き）は使わない
        Assert.Contains("new HtmlWebViewSource { Html = html }", code, StringComparison.Ordinal);
        Assert.DoesNotMatch(new Regex(@"BaseUrl\s*="), code);
        Assert.DoesNotContain("UrlWebViewSource", code, StringComparison.Ordinal);
    }

    [Fact]
    public void WebViewはアプリの中でLegalPageだけ()
    {
        var pages = Sources("src/UnDeta.App", "*.xaml")
            .Where(s => WebViewTagRegex().IsMatch(s.Code))
            .Select(s => s.File)
            .ToArray();
        Assert.Equal([LegalPageXaml], pages);
    }

    [Fact]
    public void AndroidのWebViewはスクリプトとネットワークとファイルへのアクセスを切る()
    {
        var code = RepoFiles.ReadText(MauiProgram);
        Assert.Contains("RestrictWebView();", code, StringComparison.Ordinal);
        foreach (var setting in new[]
        {
            "settings.JavaScriptEnabled = false;",
            "settings.BlockNetworkLoads = true;",
            "settings.AllowFileAccess = false;",
            "settings.AllowContentAccess = false;",
            "settings.SetGeolocationEnabled(false);",
        })
        {
            Assert.Contains(setting, code, StringComparison.Ordinal);
        }
    }

    // ---- テストの一時ファイル ----

    [Fact]
    public void テストの一時ファイルはテストごとの一時ディレクトリに作る()
    {
        foreach (var (file, code) in Sources("tests/UnDeta.Core.Tests", "*.cs"))
        {
            if (file.EndsWith("/SourceSecurityTests.cs", StringComparison.Ordinal))
            {
                continue;
            }

            Assert.DoesNotContain("GetTempFileName", code, StringComparison.Ordinal);
            if (file.EndsWith("/TempDirectory.cs", StringComparison.Ordinal))
            {
                continue;
            }

            // パスを組み立てるだけ（ファイルを作らない）の箇所以外で GetTempPath を使わない
            foreach (Match m in Regex.Matches(code, @"GetTempPath\(\)[^\n]*"))
            {
                Assert.True(
                    file.EndsWith("/LegalImplementationConsistencyTests.cs", StringComparison.Ordinal),
                    file + ": " + m.Value);
            }
        }
    }

    // ---- 補助 ----

    /// <summary>ディレクトリ以下のソース（bin / obj は除く）。File はリポジトリからの相対パス（/ 区切り）。</summary>
    private static IEnumerable<(string File, string Code)> Sources(string directory, string pattern)
    {
        foreach (var path in Directory.EnumerateFiles(RepoFiles.PathOf(directory), pattern, SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(RepoFiles.Root, path).Replace(Path.DirectorySeparatorChar, '/');
            if (rel.Contains("/bin/", StringComparison.Ordinal) || rel.Contains("/obj/", StringComparison.Ordinal))
            {
                continue;
            }

            yield return (rel, File.ReadAllText(path));
        }
    }

    [GeneratedRegex(@"CommandText\s*=\s*(?<rhs>[^;]+);")]
    private static partial Regex CommandTextAssignmentRegex();

    [GeneratedRegex(@"\b(Console\.(Write|Error|Out)|Debug\.(Write|Print|Fail)|Trace\.(Write|Trace)|Debugger\.Log|ILogger\b|\.Log(Trace|Debug|Information|Warning|Error|Critical)\(|Android\.Util\.Log\b|NSLog\b|EventSource\b)")]
    private static partial Regex LoggingApiRegex();

    [GeneratedRegex(@"new\s+\w*Exception\(\s*(\$""|\$@""|@\$""|string\.Format|string\.Concat)")]
    private static partial Regex InterpolatedExceptionRegex();

    [GeneratedRegex(@"\b(Process\.Start|ProcessStartInfo|Assembly\.Load(From|File)?\(|AppDomain\.CurrentDomain\.Load|Activator\.CreateInstance\(\s*Type\.GetType|CSharpScript|System\.Reflection\.Emit|DynamicMethod|EvaluateJavaScriptAsync|Eval\()")]
    private static partial Regex DynamicCodeRegex();

    [GeneratedRegex(@"<WebView\b")]
    private static partial Regex WebViewTagRegex();
}
