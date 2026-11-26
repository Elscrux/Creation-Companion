using System.Collections.ObjectModel;
using CreationEditor.Avalonia.Models.Mod;
using CreationEditor.Resources.Comparer;
using CreationEditor.Services.Environment;
using DynamicData;
using Mutagen.Bethesda.Plugins;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.ViewModels.Mod;

public sealed partial class SingleModPickerVM : ViewModel, IModPickerVM {
    public ModCreationVM ModCreationVM { get; }

    [Reactive] public partial Func<OrderedModItem, bool>? Filter { get; set; }

    public ReadOnlyObservableCollection<OrderedModItem> Mods { get; }

    [Reactive] public partial OrderedModItem? SelectedMod { get; set; }
    public IObservable<OrderedModItem?> SelectedModChanged { get; }
    [Reactive] public partial string SelectionText { get; set; }

    [Reactive] public partial bool CanCreateNewMod { get; set; }

    public IObservable<bool> HasModSelected { get; }

    public SingleModPickerVM(ILinkCacheProvider linkCacheProvider, ModCreationVM modCreationVM) {
        SelectionText = string.Empty;
        ModCreationVM = modCreationVM;

        Mods = linkCacheProvider.LinkCacheChanged
            .Select(x => x.ListedOrder.AsObservableChangeSet())
            .Switch()
            .Transform((mod, i) => new OrderedModItem(mod.ModKey, (uint) i))
            .Filter(this.WhenAnyValue(x => x.Filter)
                .Select(filter => new Func<OrderedModItem, bool>(mod => filter is null || filter(mod))))
            .Sort(new FuncComparer<OrderedModItem>((x, y) => x.LoadOrderIndex.CompareTo(y.LoadOrderIndex)))
            .ToObservableCollection(Disposables);

        this.WhenAnyValue(x => x.Filter)
            .SubscribePrimitives(UpdateSelectedModFromFilter)
            .DisposeWith(Disposables);

        // When the own mod creator creates a new mod, select it
        ModCreationVM.CreateModCommand
            .SubscribePrimitives(mod => SelectMod(mod.ModKey))
            .DisposeWith(Disposables);

        Mods.WhenCollectionChanges()
            .SubscribePrimitives(RestoreSelectionFromText)
            .DisposeWith(Disposables);

        SelectedModChanged = this.WhenAnyValue(x => x.SelectedMod);

        HasModSelected = SelectedModChanged
            .Select(mod => mod is not null && !mod.ModKey.IsNull)
            .Replay(1)
            .RefCount();
    }

    public bool SelectMod(ModKey modKey) {
        var item = Mods.FirstOrDefault(x => x.ModKey == modKey);
        if (item is null) return false;

        SelectedMod = item;
        return true;
    }

    private void UpdateSelectedModFromFilter(Func<OrderedModItem, bool>? filter) {
        if (filter is null) {
            SelectedMod ??= Mods.FirstOrDefault();
        } else if (SelectedMod is null || !filter(SelectedMod)) {
            SelectedMod = Mods.FirstOrDefault(filter);
        }
    }

    private void RestoreSelectionFromText() {
        if (SelectedMod is null || (Filter is not null && !Filter(SelectedMod))) {
            SelectedMod = Mods.FirstOrDefault(mod => mod.ModKey.FileName.String.Equals(SelectionText, StringComparison.OrdinalIgnoreCase));
        }
    }
}
