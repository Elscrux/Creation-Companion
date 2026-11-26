using Avalonia;
using CreationEditor.Avalonia.ViewModels.Record.Browser;
using CreationEditor.Services.Filter;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.Views.Record;

public partial class RecordBrowserSettingsView : ActivatableUserControl {
    [GeneratedStyledProperty] public partial RecordBrowserSettings? Settings { get; set; }
    [GeneratedStyledProperty] public partial bool OnlyActive { get; set; }

    public RecordBrowserSettingsView() {
        InitializeComponent();
    }

    protected override void WhenActivated() {
        base.WhenActivated();

        this.WhenAnyValue(x => x.OnlyActive)
            .ObserveOnGui()
            .SubscribePrimitives(_ => {
                if (Settings is null) return;

                Settings.ModScopeProviderVM.Scope = OnlyActive ? BrowserScope.ActiveMod : BrowserScope.Environment;
            })
            .DisposeWith(ActivatedDisposable);
    }
}
