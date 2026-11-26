using System.Collections;
using Avalonia.Controls;
using Avalonia.Data;
using CreationEditor.Avalonia.Models.DataSource;
using CreationEditor.Avalonia.Models.Selectables;
using CreationEditor.Avalonia.ViewModels.Dialog;
using DynamicData.Binding;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.ViewModels.DataSource;

public interface IDataSourceSelectionVM : ISaveDialogVM {
    ObservableCollectionExtended<DataSourceItem> DataSources { get; }
    Func<IReactiveSelectable, bool> CanSelect { get; }
    BindingBase DataSourceIsEnabled { get; }
    string? AddedDataSourcePath { get; set; }
    ReactiveCommand<IList, RxVoid> RemoveDataSourceCommand { get; }
    ReactiveCommand<RxVoid, RxVoid> RefreshDataSourcesCommand { get; }
    ReactiveCommand<RxVoid, RxVoid> ApplyDataSourcesChangesCommand { get; }
    IObservable<bool> AnyLocalChanges { get; }
    ITreeDataGridSource DataSourceTreeSource { get; }
    Func<object, bool> CanRemoveDataSource { get; }
}
