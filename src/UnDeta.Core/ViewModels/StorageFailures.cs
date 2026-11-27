using Microsoft.Data.Sqlite;
using UnDeta.Core.Storage;

namespace UnDeta.Core.ViewModels;

/// <summary>
/// ViewModel が「保存・読み込みの失敗」として扱う例外（例外にせず HasStorageError で伝えるもの）。
/// それ以外（引数の誤りなど）はプログラムの誤りとしてそのまま投げる。
/// </summary>
internal static class StorageFailures
{
    public static bool IsStorageFailure(Exception ex) =>
        ex is SqliteException or IOException or UnauthorizedAccessException
            or InvalidOperationException or UnsupportedSchemaVersionException or FormatException;
}
