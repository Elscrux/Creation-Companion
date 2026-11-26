using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using CreationEditor.Avalonia.Attached.DragDrop;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
namespace CreationEditor.Avalonia.Views.Record.Picker;

// Ported from Mutagen.Bethesda.WPF by Noggog
[TemplatePart(Name = PopupName, Type = typeof(Popup))]
public partial class FormKeyPicker : AFormKeyPicker {
    private const string PopupName = "PART_Popup";

    [GeneratedStyledProperty(DefaultValue = 500d)]
    public partial double MaxSearchBoxHeight { get; set; }

    [GeneratedStyledProperty(DefaultValue = 250d)]
    public partial double MinSearchBoxWidth { get; set; }

    [GeneratedStyledProperty(DefaultValue = double.NaN)]
    public partial double SearchBoxHeight { get; set; }

    [GeneratedStyledProperty(DefaultValue = true)]
    public partial bool ShowFormKeyBox { get; set; }

    private Popup? _popup;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e) {
        base.OnApplyTemplate(e);

        _popup = e.NameScope.Find<Popup>(PopupName);

        SetValue(DragDropExtended.DragHandlerProperty, new CustomDragDropDataHandler<FormLinkDragDrop, IFormLinkIdentifier>());

        SetValue(FormLinkDragDrop.GetFormLinkProperty,
            _ => {
                if (LinkCache is null
                 || !LinkCache.TryResolve(FormKey, EnabledTypes(SelectableTypes), out var record)) {
                    return FormLinkInformation.Null;
                }

                return FormLinkInformation.Factory(record);
            });

        SetValue(FormLinkDragDrop.SetFormLinkProperty, formLink => FormKey = formLink.FormKey);

        SetValue(
            FormLinkDragDrop.CanSetFormLinkProperty,
            formLink => {
                // FormLink type needs to be in scoped type
                var selectedTypes = EnabledTypes(SelectableTypes).ToList();
                if (!selectedTypes.AnyInheritsFrom(typeof(IMajorRecordGetter))
                 && !selectedTypes.AnyInheritsFrom(formLink.Type)) {
                    return false;
                }

                // FormKey must be resolved
                if (LinkCache is null || !LinkCache.TryResolveIdentifier(formLink.FormKey, selectedTypes, out var editorId)) return false;

                // Record needs to satisfy the filter
                if (Filter is not null && !Filter(formLink.FormKey, editorId)) return false;

                return true;
            });
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        base.OnPointerReleased(e);

        if (e is not { Handled: false, Source: Visual source }) return;
        if (_popup?.IsInsidePopup(source) is not true) return;

        var border = source.FindAncestorOfType<Border>(true);
        if (border?.DataContext is not RecordNamePair identifierCustomName) return;

        FormKey = identifierCustomName.Record.FormKey;

        InSearchMode = false;
    }
}
