using CreationEditor.Avalonia.Services.Record.Browser.Filter;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Services.Environment;
using DynamicData;
using DynamicData.Binding;
using Loqui;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
namespace CreationEditor.Avalonia.Models.Record.Browser;

public sealed class RecordTypeListing : ViewModel, IRecordFilterContainer {
    public ILoquiRegistration Registration { get; }

    public string DisplayName { get; }
    public IObservableCollection<RecordFilterListing> RecordFilters { get; }

    private readonly BehaviorSignal<bool> _activated = new(false);

    public RecordTypeListing(
        Func<IRecordFilterBuilder> recordFilterBuilderFactory,
        IEditorEnvironment editorEnvironment,
        ILoquiRegistration registration,
        string? displayName = null) {
        Registration = registration;
        DisplayName = displayName ?? string.Concat(registration.Name.Select((c, i) => i != 0 && char.IsUpper(c) ? " " + c : c.ToString()));

        RecordFilters = editorEnvironment.LoadOrderChanged.CombineLatest(_activated, (_, b) => b)
            .ObserveOnTaskpool()
            .Where(active => active)
            .Select(_ => recordFilterBuilderFactory()
                .AddRecordType(registration.GetterType)
                .Build()
                .Select(x => {
                    x.Parent = this;
                    return x;
                })
                .AsObservableChangeSet())
            .Switch()
            .AddKey(listing => listing.DisplayName)
            .SortBy(x => x)
            .ToObservableCollection(Disposables);
    }

    public void Activate() => _activated.OnNext(true);
}
