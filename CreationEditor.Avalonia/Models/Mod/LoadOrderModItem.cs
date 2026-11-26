using CreationEditor.Avalonia.Models.Selectables;
using CreationEditor.Services.Mutagen.Mod;
using Mutagen.Bethesda.Plugins;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.Models.Mod;

public sealed partial class LoadOrderModItem : ReactiveObject, ISelectableModKey, IReactiveSelectable, IDisposable {
    private readonly MultipleDisposable _disposables = new();

    public uint LoadOrderIndex { get; }
    public ModInfo ModInfo { get; }
    public ModKey ModKey => ModInfo.ModKey;

    [Reactive] public partial bool IsSelected { get; set; }
    [Reactive] public partial bool IsActive { get; set; }
    [Reactive] public partial bool MastersValid { get; set; }

    public LoadOrderModItem(ModInfo modInfo, bool mastersValid, uint loadOrderIndex) {
        ModInfo = modInfo;
        MastersValid = mastersValid;
        LoadOrderIndex = loadOrderIndex;

        this.WhenAnyValue(x => x.IsSelected)
            .ObserveOnGui()
            .SubscribePrimitives(isSelected => {
                if (!isSelected) IsActive = false;
            })
            .DisposeWith(_disposables);

        this.WhenAnyValue(x => x.IsActive)
            .ObserveOnGui()
            .SubscribePrimitives(isActive => {
                if (isActive) IsSelected = true;
            })
            .DisposeWith(_disposables);
    }

    public void Dispose() => _disposables.Dispose();
    public void Add(IDisposable disposable) => _disposables.Add(disposable);
}
