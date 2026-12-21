using System.Collections;
using System.Reflection;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using FluentAvalonia.UI.Controls;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
namespace CreationEditor.Avalonia.Attached;

public sealed partial class ListShortcuts : AvaloniaObject {
    private const string RemoveColumnTag = "ListShortcuts_RemoveColumn";

    private static readonly MethodInfo TreeDataGridAddRemoveButtonMethodInfo =
        typeof(ListShortcuts).GetMethod(nameof(TreeDataGrid_AddRemoveButton), BindingFlags.Static | BindingFlags.NonPublic)!;

    [GeneratedAttachedProperty] public static partial ICommand GetAdd(AvaloniaObject element);
    [GeneratedAttachedProperty] public static partial object? GetAddParameter(AvaloniaObject element);
    [GeneratedAttachedProperty] public static partial ICommand GetRemove(AvaloniaObject element);

    public static readonly AttachedProperty<Func<object, bool>> CanRemoveProperty =
        AvaloniaProperty.RegisterAttached<ListShortcuts, Interactive, Func<object, bool>>("CanRemove", _ => true);

    public static Func<object, bool> GetCanRemove(AvaloniaObject element) => element.GetValue(CanRemoveProperty);
    public static void SetCanRemove(AvaloniaObject element, Func<object, bool> canRemove) => element.SetValue(CanRemoveProperty, canRemove);

    private static readonly KeyGesture AddGesture = new(Key.OemPlus);
    private static readonly KeyGesture RemoveGesture = new(Key.OemMinus);

    private const string AddHeader = "Add";
    private const string RemoveHeader = "Remove";

    private const FASymbol AddSymbol = FASymbol.Add;
    private const FASymbol RemoveSymbol = FASymbol.Remove;

    static ListShortcuts() {
        AddProperty.Changed.SubscribePrimitives(args => {
            var parameter = GetAddParameter(args.Sender);
            HandleGesture(args, parameter, AddGesture, AddHeader, AddSymbol);

            switch (args.Sender) {
                case Control c:
                    void AddButton(object? o, EffectiveViewportChangedEventArgs e) => ToggleAddButton(c, args);

                    // Needs different event than Loaded to make sure that we can detect
                    // child buttons in initially disabled controls as they don't render from the start
                    c.EffectiveViewportChanged -= AddButton;
                    c.EffectiveViewportChanged += AddButton;
                    break;
            }
        });

        RemoveProperty.Changed.SubscribePrimitives(args => {
            var selectedItems = args.Sender switch {
                DataGrid dataGrid => dataGrid.SelectedItems,
                ListBox listBox => listBox.SelectedItems,
                _ => null,
            };

            HandleGesture(args, selectedItems, RemoveGesture, RemoveHeader, RemoveSymbol);

            switch (args.Sender) {
                case DataGrid dg:
                    DataGrid_AddRemoveButton(dg, args.NewValue.GetValueOrDefault());
                    break;
                case TreeDataGrid treeDataGrid:
                    IDisposable? disposable = null;

                    treeDataGrid.Unloaded -= OnTreeDataGridUnloaded;
                    treeDataGrid.Unloaded += OnTreeDataGridUnloaded;
                    treeDataGrid.Loaded -= OnTreeDataGridLoaded;
                    treeDataGrid.Loaded += OnTreeDataGridLoaded;
                    break;

                    void OnTreeDataGridLoaded(object? sender, RoutedEventArgs e) {
                        disposable?.Dispose();
                        disposable = treeDataGrid.WhenAnyValue(x => x.Source)
                            .WhereNotNull()
                            .SubscribePrimitives(source => {
                                var t = source.GetType().GetGenericArguments()[0];

                                var genericAddRemoveButtonMethodInfo = TreeDataGridAddRemoveButtonMethodInfo.MakeGenericMethod(t);
                                genericAddRemoveButtonMethodInfo.Invoke(null, [treeDataGrid, source, args.NewValue.GetValueOrDefault()]);
                            });
                    }
                    void OnTreeDataGridUnloaded(object? sender, RoutedEventArgs e) {
                        disposable?.Dispose();
                        treeDataGrid.Unloaded -= OnTreeDataGridUnloaded;
                    }
                case ItemsControl itemsControl:
                    itemsControl.Loaded -= OnLoaded;
                    itemsControl.Loaded += OnLoaded;

                    void OnLoaded(object? sender, RoutedEventArgs e) {
                        if (itemsControl.ItemTemplate is RemoveItemTemplateWrapper) return;

                        var original = itemsControl.ItemTemplate;
                        if (original is null) return;

                        itemsControl.ItemTemplate = new RemoveItemTemplateWrapper(original, itemsControl, args.NewValue.GetValueOrDefault());
                    }
                    break;
            }
        });
    }

    private static void ToggleAddButton(Control c, AvaloniaPropertyChangedEventArgs<ICommand> args) {
        var addButton = c.FindDescendantOfType<Button>();
        if (addButton is null) return;

        addButton.IsVisible = true;
        addButton.Command = args.NewValue.GetValueOrDefault();
        addButton[!Button.CommandParameterProperty] = c.GetObservable(AddParameterProperty)
            .Select(x => x as IObservable<object> ?? Signal.Return(x))
            .SwitchTo()
            .ToBinding();
    }

    private static FuncDataTemplate<object> RemoveButtonTemplate<TRowType>(AvaloniaObject control, ICommand? command) {
        return new FuncDataTemplate<object>((o, _) => GetCanRemove(control) is {} canRemove && canRemove(o)
            ? new Button {
                [!Visual.IsVisibleProperty] = new Binding("IsPointerOver") {
                    RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor) {
                        AncestorType = typeof(TRowType),
                    },
                },
                Content = new FASymbolIcon { Symbol = FASymbol.Delete },
                Foreground = Brushes.Red,
                Padding = new Thickness(0),
                Classes = { "Transparent" },
                Command = command,
                CommandParameter = new ArrayList { o },
                HorizontalAlignment = HorizontalAlignment.Center,
            }
            : null);
    }

    private sealed class RemoveItemTemplateWrapper(IDataTemplate original, AvaloniaObject control, ICommand? command) : IDataTemplate {
        public Control? Build(object? param) {
            var content = original.Build(param);

            if (content is null) return null;
            if (command is null) return content;
            if (GetCanRemove(control) is {} canRemove && !canRemove(param!)) return content;

            var deleteButton = new Button {
                Content = new FASymbolIcon { Symbol = FASymbol.Delete },
                Foreground = Brushes.Red,
                Padding = new Thickness(0),
                Margin = new Thickness(4),
                Classes = { "Transparent" },
                Command = command,
                CommandParameter = new ArrayList { param },
            };

            // The delete column keeps its width while the button is hidden, so rows do not shift on hover
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,28") };
            Grid.SetColumn(content, 0);
            Grid.SetColumn(deleteButton, 1);
            grid.Children.Add(content);
            grid.Children.Add(deleteButton);
            return grid;
        }

        public bool Match(object? data) => original.Match(data);
    }

    private static void DataGrid_AddRemoveButton(DataGrid dg, ICommand? command) {
        var removeColumn = new DataGridTemplateColumn {
            Tag = RemoveColumnTag,
            CellTemplate = RemoveButtonTemplate<DataGridRow>(dg, command),
            CanUserResize = false,
            CanUserSort = false,
            CanUserReorder = false,
            IsReadOnly = true,
        };

        dg.Loaded -= Function;
        dg.Loaded += Function;

        void Function(object? sender, RoutedEventArgs routedEventArgs) {
            if (dg.Columns.Any(c => ReferenceEquals(c.Tag, RemoveColumnTag))) return;

            dg.Columns.Add(removeColumn);
        }
    }

    private static void TreeDataGrid_AddRemoveButton<T>(TreeDataGrid treeDataGrid, ITreeDataGridSource treeDataGridSource, ICommand? command) {
        var templateColumn = new TemplateColumn<T>(
            string.Empty,
            RemoveButtonTemplate<TreeDataGridRow>(treeDataGrid, command),
            options: new TemplateColumnOptions<T> {
                CanUserResizeColumn = false,
                CanUserSortColumn = false,
            }) {
            Tag = RemoveColumnTag,
        };

        if (treeDataGridSource.Columns.Any(c => ReferenceEquals(c.Tag, RemoveColumnTag))) return;

        if (treeDataGridSource.Columns is ColumnList<T> column) {
            column.Add(templateColumn);
        }
    }

    private static void HandleGesture(
        AvaloniaPropertyChangedEventArgs<ICommand> args,
        object? parameter,
        KeyGesture gesture,
        string header,
        FASymbol menuIcon) {
        if (args.Sender is not Control control) return;

        var newCommand = args.NewValue.GetValueOrDefault();

        // Add key bindings
        if (newCommand is not null) {
            var item = new KeyBinding {
                Command = newCommand,
                Gesture = gesture,
            };
            item.Bind(KeyBinding.CommandParameterProperty, parameter);
            control.KeyBindings.Add(item);
        } else {
            control.KeyBindings.RemoveAll(keyBinding => ReferenceEquals(keyBinding.Gesture, gesture));
        }

        // Add context menu
        control.ContextFlyout ??= new MenuFlyout();
        AddCommand();

        control.GetPropertyChangedObservable(Control.ContextFlyoutProperty)
            .SubscribePrimitives(_ => {
                control.ContextFlyout ??= new MenuFlyout();
                AddCommand();
            });

        void AddCommand() {
            if (control.ContextFlyout is not MenuFlyout { Items: {} list }) return;
            if (list.OfType<MenuItem>().Any(x => x.Command == newCommand)) return;

            if (newCommand is not null) {
                var menuItem = new MenuItem {
                    Icon = new FASymbolIcon { Symbol = menuIcon },
                    Header = header,
                    Command = newCommand,
                };
                menuItem.Bind(MenuItem.CommandParameterProperty, parameter);
                list.Add(menuItem);
            } else {
                for (var i = list.Count - 1; i >= 0; i--) {
                    if (list[i] is MenuItem menuItem && ReferenceEquals(menuItem.Header, header)) {
                        list.RemoveAt(i);
                    }
                }
            }
        }
    }
}
