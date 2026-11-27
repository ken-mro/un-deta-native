namespace UnDeta.Core.Services;

/// <summary>
/// ユーザーがタップしたリンクを OS のメールアプリ／ブラウザで開く（SPEC: 外部通信の唯一の例外）。
/// アプリ自身は通信しない。実装は <see cref="ExternalLinks"/> の判定に通らないものを開かずに false を返す。
/// </summary>
public interface ILauncherService
{
    /// <summary>
    /// メールアプリで新規メールを作る（宛先と件名だけ。本文に記録データを入れない）。
    /// 開けた（またはメールアプリに渡せた）ら true、メールアプリがない・宛先や件名が不正なら false。
    /// </summary>
    Task<bool> ComposeEmailAsync(string to, string subject);

    /// <summary>OS のブラウザで開く。https の URL だけ。開けたら true、開けない・許可しない URL なら false。</summary>
    Task<bool> OpenBrowserAsync(Uri uri);
}
