using System.Collections.ObjectModel;
using CreationEditor.Services.DataSource;
using DynamicData;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.ViewModels.DataSource;

public sealed class SingleDataSourcePickerVMOptions {
    public Func<IDataSource, bool>? Filter { get; init; }
    public Func<IDataSource, bool>? DefaultValueFilter { get; init; }
}

public sealed partial class SingleDataSourcePickerVM : ViewModel, IDataSourcePickerVM {
    public IDataSourceService DataSourceService { get; }
    public ReadOnlyObservableCollection<IDataSource> DataSources { get; }

    [Reactive] public partial Func<IDataSource, bool>? Filter { get; set; }
    [Reactive] public partial IDataSource? SelectedDataSource { get; set; }
    [Reactive] public partial string SelectionText { get; set; }

    public IObservable<bool> HasDataSourceSelected { get; }
    public IObservable<IDataSource?> SelectedDataSourceChanged { get; }

    public SingleDataSourcePickerVM(
        IDataSourceService dataSourceService,
        SingleDataSourcePickerVMOptions? options = null) {
        DataSourceService = dataSourceService;
        SelectionText = string.Empty;
        Filter = options?.Filter;

        DataSources = DataSourceService.DataSourcesChanged
            .Select(x => x.AsObservableChangeSet())
            .Switch()
            .Filter(this.WhenAnyValue(x => x.Filter)
                .Select(filter => new Func<IDataSource, bool>(dataSource => filter is null || filter(dataSource))))
            .ToObservableCollection(Disposables);

        this.WhenAnyValue(x => x.Filter)
            .SubscribePrimitives(filter => {
                if (filter is null) {
                    SelectedDataSource ??= DataSources.FirstOrDefault();
                } else if (SelectedDataSource is null || !filter(SelectedDataSource)) {
                    SelectedDataSource = DataSources.FirstOrDefault(filter);
                }
            })
            .DisposeWith(Disposables);

        DataSources.WhenCollectionChanges()
            .SubscribePrimitives(_ => {
                if (SelectedDataSource is null || (Filter is not null && !Filter(SelectedDataSource))) {
                    var selectedDataSource = DataSources.FirstOrDefault(d => d.Name.Equals(SelectionText, StringComparison.OrdinalIgnoreCase));
                    var defaultValueFilter = options?.DefaultValueFilter;
                    SelectedDataSource = selectedDataSource ?? (defaultValueFilter is null
                        ? DataSources.FirstOrDefault()
                        : DataSources.FirstOrDefault(defaultValueFilter) ?? DataSources.FirstOrDefault());
                }
            })
            .DisposeWith(Disposables);

        HasDataSourceSelected = this.WhenAnyValue(x => x.SelectedDataSource)
            .Select(dataSource => dataSource is not null)
            .Replay(1)
            .RefCount();
        SelectedDataSourceChanged = this.WhenAnyValue(x => x.SelectedDataSource)
            .Replay(1)
            .RefCount();
    }

    public void SelectDataSource(IDataSource dataSource) {
        if (DataSources.Contains(dataSource)) {
            SelectedDataSource = dataSource;
        }
    }
}
