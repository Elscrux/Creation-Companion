using CreationEditor.Avalonia.Views;
using PromoteToMaster.ViewModels;
using ReactiveUI.Primitives;
namespace PromoteToMaster.Views;

public partial class PromotionWindow : ActivatableAppWindow {
    public PromotionWindow() {
        InitializeComponent();
    }

    protected override void WhenActivated() {
        base.WhenActivated();

        this.WhenAnyValue(x => x.DataContext)
            .WhereNotNull()
            .OfType<PromoteToMasterVM>()
            .SubscribePrimitives(UpdateTitleFromRecords)
            .DisposeWith(ActivatedDisposable);
    }

    private void UpdateTitleFromRecords(PromoteToMasterVM vm) {
        Title = vm.RecordsToPromote.Count > 1
            ? $"Promote {vm.RecordsToPromote.Count} Records"
            : $"Promote {vm.RecordsToPromote[0].Record.EditorID ?? vm.RecordsToPromote[0].Record.FormKey.ToString()}";

        vm.PromoteCommand
            .SubscribePrimitives(_ => Close())
            .DisposeWith(ActivatedDisposable);
    }
}
