using CreationEditor.Services.Lifecycle;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
namespace CreationEditor.Services.Mutagen.Record;

/// <summary>
/// Keeps the <see cref="FormKeyLookupCache"/> in sync with record changes made through the record controller.
/// The cache is invalidated whenever records are created or deleted, or when a record's EditorID changes.
/// Other record changes do not affect identifiers and are ignored to avoid unnecessary rebuilds.
/// Invalidation only drops the cached indexes, they are rebuilt lazily on the next lookup, so bursts of
/// record changes coalesce into at most one rebuild.
/// </summary>
public sealed class FormKeyLookupCacheInvalidator(IRecordController recordController) : ILifecycleTask {
    private readonly MultipleDisposable _disposables = new();

    public void PreStartup() {
        recordController.RecordCreated
            .SubscribePrimitives(Invalidate)
            .DisposeWith(_disposables);

        recordController.RecordDeleted
            .SubscribePrimitives(Invalidate)
            .DisposeWith(_disposables);

        recordController.RecordChangedDiff
            .Subscribe(pair => {
                var oldEditorId = pair.Record.EditorID;
                return _ => {
                    if (!string.Equals(oldEditorId, pair.Record.EditorID, StringComparison.Ordinal)) Invalidate();
                };
            })
            .DisposeWith(_disposables);
    }

    public void PostStartupAsync(CancellationToken token) {}

    public void OnExit() => _disposables.Dispose();

    private void Invalidate() => FormKeyLookupCache.Invalidate(recordController.LinkCacheProvider.LinkCache);
}
