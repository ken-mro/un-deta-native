namespace UnDeta.Core.ViewModels;

/// <summary>画面どうしの同期（SyncWith）の解除。Dispose は何度呼んでも1回だけ解除する。</summary>
internal sealed class EventSubscription(Action unsubscribe) : IDisposable
{
    private Action? _unsubscribe = unsubscribe;

    public void Dispose() => Interlocked.Exchange(ref _unsubscribe, null)?.Invoke();
}
