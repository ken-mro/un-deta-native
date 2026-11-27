namespace UnDeta.Core.Startup;

/// <summary>起動時の DB の初期化の状態。</summary>
public enum StartupState
{
    /// <summary>まだ始めていない。</summary>
    NotStarted,

    /// <summary>初期化中（バックグラウンド）。</summary>
    Starting,

    /// <summary>使える状態になった。</summary>
    Ready,

    /// <summary>開けなかった（壊れた DB・書き込めないなど）。各画面は保存の失敗を表示する。</summary>
    Failed,

    /// <summary>新しいアプリで作られた DB だった（何も変更していない）。アプリの更新が必要。</summary>
    NewerSchema,
}
