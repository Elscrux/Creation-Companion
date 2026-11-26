using Avalonia.Data;
using CreationEditor.Avalonia.Models.Mod;
using CreationEditor.Avalonia.Models.Selectables;
using CreationEditor.Avalonia.ViewModels.Dialog;
using DynamicData.Binding;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.ViewModels.Mod;

public interface IModSelectionVM : ISaveDialogVM {
    IObservableCollection<LoadOrderModItem> DisplayedMods { get; }
    string ModSearchText { get; set; }
    LoadOrderModItem? SelectedMod { get; set; }
    IModGetterVM SelectedModDetails { get; init; }
    ModCreationVM ModCreationVM { get; }
    IObservable<bool> AnyModsLoaded { get; }
    IObservable<bool> AnyModsActive { get; }
    ReactiveCommand<RxVoid, RxVoid> ToggleActiveCommand { get; }
    BindingBase LoadOrderItemIsEnabled { get; }
    Func<IReactiveSelectable, bool> CanSelect { get; }
}
