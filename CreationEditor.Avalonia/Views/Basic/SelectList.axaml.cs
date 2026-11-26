using System.Collections;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Metadata;
using CreationEditor.Avalonia.Command;
namespace CreationEditor.Avalonia.Views.Basic;

[TemplatePart(Name = ItemsControlName, Type = typeof(ItemsControl))]
public partial class SelectList : TemplatedControl {
    private const string ItemsControlName = "PART_ItemsControl";
    [GeneratedStyledProperty] public partial IEnumerable ItemsSource { get; set; }

    [Content]
    [GeneratedStyledProperty] public partial IDataTemplate DataTemplate { get; set; }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e) {
        base.OnApplyTemplate(e);

        var itemsControl = e.NameScope.Find<ItemsControl>(ItemsControlName);
        itemsControl?.ContextFlyout ??= new MenuFlyout {
            ItemsSource = (MenuItem[]) [
                new MenuItem {
                    Command = SelectableCommand.SelectAll,
                    CommandParameter = ItemsSource,
                    Header = "Select All",
                },
                new MenuItem {
                    Command = SelectableCommand.UnselectAll,
                    CommandParameter = ItemsSource,
                    Header = "Unselect All",
                },
                new MenuItem {
                    Command = SelectableCommand.ToggleAll,
                    CommandParameter = ItemsSource,
                    Header = "Toggle All",
                },
            ]
        };
    }
}
