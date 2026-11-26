using QueryPlugin.ViewModels;
using ReactiveUI.Avalonia;
namespace QueryPlugin.Views;

public partial class QueryPluginView : ReactiveUserControl<QueryPluginVM> {
    public QueryPluginView() {
        InitializeComponent();
    }

    public QueryPluginView(QueryPluginVM queryPluginVM) : this() => ViewModel = queryPluginVM;
}
