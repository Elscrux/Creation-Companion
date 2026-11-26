using CreationEditor.Services.Environment;
using CreationEditor.Services.Mutagen.Record;
using CreationEditor.Services.Mutagen.References.Cache;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Noggog;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using Serilog;
namespace CreationEditor.Services.Mutagen.References;

public sealed class ModReferenceUpdateTrigger<TCache, TLink, TSubscriber>(
    ILogger logger,
    IRecordController recordController,
    IEditorEnvironment editorEnvironment)
    : IDisposable, IReferenceUpdateTrigger<IModGetter, RecordModPair, TCache, TLink, IFormLinkIdentifier, TSubscriber>
    where TCache : IReferenceCache<TCache, TLink, IFormLinkIdentifier>
    where TLink : notnull
    where TSubscriber : IReferenced {
    private CancellationTokenSource _tokenSource = new();
    private readonly MultipleDisposable _loadOrderChangedDisposables = new();
    public IFormLinkIdentifier ToReference(RecordModPair element) => element.Record;
    public IModGetter GetSourceFor(RecordModPair element) => element.Mod;
    public void SetupSubscriptions(
        ReferenceController<IModGetter, RecordModPair, TCache, TLink, IFormLinkIdentifier, TSubscriber> referenceController,
        MultipleDisposable disposables) {
        editorEnvironment.LoadOrderChanged
            .ObserveOnTaskpool()
            .SubscribePrimitives(_ => {
                _tokenSource.Cancel();

                _loadOrderChangedDisposables.Clear();

                _tokenSource = new CancellationTokenSource();
                var token = _tokenSource.Token;

                Task.Run(async () => {
                            await referenceController.UpdateSources(editorEnvironment.LinkCache.ListedOrder, token);
                            logger.Here().Information("Loaded all {Name} References for {Count} Mods",
                                referenceController.Name,
                                editorEnvironment.LinkCache.ListedOrder.Count);
                        },
                        token)
                    .FireAndForget(e => {
                        logger.Here().Error(e,
                            "Failed to load {Name} References for {Count} Mods {Exception}",
                            referenceController.Name,
                            editorEnvironment.LinkCache.ListedOrder.Count,
                            e);
                    });

                recordController.RecordChangedDiff
                    .Subscribe(referenceController.RegisterUpdate)
                    .DisposeWith(_loadOrderChangedDisposables);

                recordController.RecordDeleted
                    .SubscribePrimitives(referenceController.RegisterDeletion)
                    .DisposeWith(_loadOrderChangedDisposables);
            })
            .DisposeWith(disposables);
    }

    public void Dispose() => _tokenSource.Dispose();
}
