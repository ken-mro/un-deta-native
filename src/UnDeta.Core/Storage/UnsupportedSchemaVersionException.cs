namespace UnDeta.Core.Storage;

/// <summary>DB のスキーマバージョンがこのアプリで扱えない（新しいアプリで作られた、または不正な値）。</summary>
public sealed class UnsupportedSchemaVersionException : Exception
{
    public UnsupportedSchemaVersionException(long version, int latestSupported)
        : base("このバージョンのアプリでは扱えないデータです。")
    {
        Version = version;
        LatestSupported = latestSupported;
    }

    /// <summary>DB の <c>user_version</c>。</summary>
    public long Version { get; }

    /// <summary>このアプリが扱える最新のバージョン。</summary>
    public int LatestSupported { get; }
}
