namespace UnDeta.Core.Layout;

/// <summary>
/// 画面（ContentPage）の SafeAreaEdges に使う値（SPEC「折りたたみ端末・大画面・回転」: ノッチ・Dynamic Island・
/// ステータスバー・ナビゲーションバー・切り欠きに操作要素を重ねない）。MAUI の既定値には頼らず、各画面の XAML で明示する。
/// 背景色はページ全体（バーの裏まで）に塗られ、内容だけがセーフエリアの内側に置かれる。
/// </summary>
public static class SafeAreaPolicy
{
    /// <summary>バー・ノッチ・切り欠きを避ける（キーボードの下には流れる）。文字入力のない画面。</summary>
    public const string Container = "Container";

    /// <summary>Container に加えてキーボードも避ける。文字入力（貼り付け欄など）のある画面。</summary>
    public const string All = "All";

    /// <summary>画面に文字入力があるかどうかから、ContentPage の SafeAreaEdges の値を返す。端から端まで（None）にはしない。</summary>
    public static string ForPage(bool hasTextInput) => hasTextInput ? All : Container;
}
