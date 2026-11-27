namespace UnDeta.Core.Backup;

/// <summary>バックアップ ZIP の検証で見つかった問題の種類（画面のエラーメッセージの出し分けに使う）。</summary>
public enum BackupError
{
    /// <summary>ファイルが 20MB を超える。</summary>
    FileTooLarge,

    /// <summary>ZIP として読めない（壊れている・途中で切れている・ファイルを開けない）。</summary>
    NotZip,

    /// <summary>エントリが manifest.json と undeta.db3 のちょうど2つではない（想定外の名前・重複・ディレクトリを含む）。</summary>
    UnexpectedEntries,

    /// <summary>展開後のサイズが上限（manifest.json 64KB、undeta.db3 50MB）を超える。</summary>
    EntryTooLarge,

    /// <summary>manifest.json の形が正しくない。</summary>
    InvalidManifest,

    /// <summary>このアプリのバックアップではない（<c>format</c> が違う）。</summary>
    UnknownFormat,

    /// <summary>新しいアプリで作られたバックアップ（<c>formatVersion</c> が新しい）。アプリの更新を促す。</summary>
    NewerFormatVersion,

    /// <summary>undeta.db3 の SHA-256 またはサイズが manifest と一致しない。</summary>
    ChecksumMismatch,

    /// <summary>undeta.db3 が SQLite として読めない、または <c>PRAGMA integrity_check</c> が ok にならない。</summary>
    CorruptDatabase,

    /// <summary>新しいアプリで作られた DB（<c>user_version</c> がこのアプリより新しい）。アプリの更新を促す。</summary>
    NewerSchemaVersion,

    /// <summary>DB の形が想定と違う（<c>user_version</c> が対応範囲外、<c>records</c> テーブルがない・列が違う）。</summary>
    InvalidSchema,

    /// <summary>manifest の <c>schemaVersion</c> / <c>recordCount</c> が DB の中身と一致しない。</summary>
    ManifestMismatch,

    /// <summary>記録に不正な日付・状態の行がある（旧値 2 は不正ではなく、未記録として捨てる）。</summary>
    InvalidRecords,
}
