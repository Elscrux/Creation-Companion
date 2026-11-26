using Avalonia;
using CreationEditor.Avalonia.ViewModels.Reference;
using FluentAvalonia.UI.Windowing;
using Mutagen.Bethesda.Plugins.Records;
namespace CreationEditor.Avalonia.Views.Reference;

public partial class ReferenceWindow : FAAppWindow {
    [GeneratedStyledProperty] public partial ReferenceBrowserVM? ReferenceBrowserVM { get; set; }

    public ReferenceWindow() {
        InitializeComponent();
    }

    public ReferenceWindow(
        string name,
        ReferenceBrowserVM? referenceBrowserVM = null) : this() {
        Title = $"References of {name}";

        ReferenceBrowserVM = referenceBrowserVM;
    }

    public ReferenceWindow(
        IMajorRecordIdentifierGetter record,
        ReferenceBrowserVM? referenceBrowserVM = null) : this() {
        Title = $"References of {GetIdentifier(record)}";

        ReferenceBrowserVM = referenceBrowserVM;
    }

    public ReferenceWindow(
        IEnumerable<IMajorRecordIdentifierGetter> records,
        ReferenceBrowserVM? referenceBrowserVM = null) : this() {
        var recordsIdentifiers = string.Join(", ", records.Select(GetIdentifier));

        Title = $"References of {recordsIdentifiers}";

        ReferenceBrowserVM = referenceBrowserVM;
    }

    private static string GetIdentifier(IMajorRecordIdentifierGetter record) {
        var editorId = record.EditorID;
        return editorId is null
            ? record.FormKey.ToString()
            : $"{editorId} ({record.FormKey})";
    }
}
