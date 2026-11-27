namespace UnDeta.Core.Services;

/// <summary>
/// OS の共有シートでファイルを渡す（SPEC「書き出し」: <c>Share.RequestAsync</c> + <c>ShareFileRequest</c>）。
/// </summary>
public interface IFileShareService
{
    /// <summary>
    /// <paramref name="filePath"/> のファイルを共有シートで渡す。共有シートが閉じられたら完了する
    /// （保存されたかどうかは OS から分からない）。失敗したら例外を投げる。
    /// </summary>
    Task ShareFileAsync(string title, string filePath, string contentType);
}
