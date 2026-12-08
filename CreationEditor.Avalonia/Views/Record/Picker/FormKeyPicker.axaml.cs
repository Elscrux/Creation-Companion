using Avalonia;
using Avalonia.Controls.Primitives;
using CreationEditor.Avalonia.Attached.DragDrop;
using Mutagen.Bethesda.Plugins;
namespace CreationEditor.Avalonia.Views.Record.Picker;

// Ported from Mutagen.Bethesda.WPF by Noggog
public partial class FormKeyPicker : AFormKeyPicker {
    [GeneratedStyledProperty(DefaultValue = 500d)]
    public partial double MaxSearchBoxHeight { get; set; }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e) {
        base.OnApplyTemplate(e);

        SetValue(DragDropExtended.DragHandlerProperty, new CustomDragDropDataHandler<FormLinkDragDrop, IFormLinkIdentifier>());

        SetValue(FormLinkDragDrop.GetFormLinkProperty,
            _ => {
                if (LinkCache is null
                 || !LinkCache.TryResolve(FormKey, GetEnabledTypes(), out var record)) {
                    return FormLinkInformation.Null;
                }

                return FormLinkInformation.Factory(record);
            });

        SetValue(FormLinkDragDrop.SetFormLinkProperty, formLink => FormKey = formLink.FormKey);

        SetValue(
            FormLinkDragDrop.CanSetFormLinkProperty,
            formLink => {
                // FormKey must be resolvable within the scoped types
                if (LinkCache is null || !LinkCache.TryResolveIdentifier(formLink.FormKey, GetEnabledTypes(), out var editorId)) return false;

                // Record needs to satisfy the filter
                if (Filter is not null && !Filter(formLink.FormKey, editorId)) return false;

                return true;
            });
    }
}
