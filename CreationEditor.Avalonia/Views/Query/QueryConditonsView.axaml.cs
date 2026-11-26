using System.Collections;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using CreationEditor.Avalonia.DataTemplates;
using CreationEditor.Services.Query;
using CreationEditor.Services.Query.Select;
using CreationEditor.Services.Query.Where;
using DynamicData.Binding;
using FluentAvalonia.UI.Controls;
using Mutagen.Bethesda.Plugins.Cache;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.Views.Query;

public partial class QueryConditionsView : ActivatableUserControl {


    public static readonly StyledProperty<ILinkCache> LinkCacheProperty
        = AvaloniaProperty.Register<QueryView, ILinkCache>(nameof(LinkCache));

    public ILinkCache LinkCache {
        get => GetValue(LinkCacheProperty);
        set => SetValue(LinkCacheProperty, value);
    }

    [GeneratedStyledProperty] public partial IObservableCollection<IQueryCondition> QueryConditions { get; set; }
    [GeneratedStyledProperty] public partial ITreeDataGridSource<IQueryCondition> ConditionTreeSource { get; set; }
    [GeneratedStyledProperty] public partial IQueryConditionFactory ConditionFactory { get; set; }
    [GeneratedStyledProperty] public partial Type ContextType { get; set; }

    public QueryConditionsView() {
        InitializeComponent();
    }

    [ReactiveCommand]
    public void AddCondition() {
        QueryConditions.Add(ConditionFactory.Create(ContextType));
    }

    [ReactiveCommand]
    public void RemoveCondition(IList conditions) {
        foreach (var condition in conditions.OfType<IQueryCondition>()) {
            QueryConditions.Remove(condition);
        }
    }

    protected override void WhenActivated() {
        this.WhenAnyValue(x => x.QueryConditions)
            .WhereNotNull()
            .SubscribePrimitives(UpdateDataGrid);
    }

    private void UpdateDataGrid(IObservableCollection<IQueryCondition> queryConditions) {
        ConditionTreeSource = new FlatTreeDataGridSource<IQueryCondition>(queryConditions) {
            Columns = {
                new TemplateColumn<IQueryCondition>(
                    "Field",
                    new FuncDataTemplate<IQueryCondition>((condition, _) => {
                        if (condition is null) return null;

                        var queryFieldProvider = new ReflectionIQueryFieldProvider();
                        return new FAComboBox {
                            HorizontalAlignment = HorizontalAlignment.Stretch,
                            DataContext = condition,
                            IsEditable = true,
                            IsTextSearchEnabled = true,
                            DisplayMemberBinding = new Binding(nameof(IQueryField.Name)),
                            ItemsSource = queryFieldProvider.FromType(condition.FieldSelector.RecordType),
                            [!SelectingItemsControl.SelectedItemProperty] =
                                new Binding($"{nameof(IQueryCondition.FieldSelector)}.{nameof(IQueryCondition.FieldSelector.SelectedField)}"),
                        };
                    })),
                new TemplateColumn<IQueryCondition>(
                    "Not",
                    new FuncDataTemplate<IQueryCondition>((condition, _) => {
                        if (condition is null) return null;

                        return new CheckBox {
                            DataContext = condition,
                            Classes = { "CheckmarkOnly" },
                            VerticalAlignment = VerticalAlignment.Top,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            [!ToggleButton.IsCheckedProperty] = new Binding(nameof(IQueryCondition.Negate)),
                        };
                    }),
                    options: new TemplateColumnOptions<IQueryCondition> {
                        CanUserResizeColumn = false,
                        CanUserSortColumn = false,
                    }),
                new TemplateColumn<IQueryCondition>(
                    "Function",
                    new FuncDataTemplate<IQueryCondition>((condition, _) => {
                        if (condition is null) return null;

                        return new ComboBox {
                            HorizontalAlignment = HorizontalAlignment.Stretch,
                            DataContext = condition,
                            ItemTemplate = new FuncDataTemplate<IQueryCompareFunction>((function, _) => {
                                if (function is null) return null;

                                return new TextBlock { Text = function.Operator };
                            }),
                            ItemsSource = condition.CompareFunctions,
                            [!SelectingItemsControl.SelectedItemProperty] = new Binding($"{nameof(condition.SelectedCompareFunction)}"),
                        };
                    })),
                new TemplateColumn<IQueryCondition>(
                    "Value",
                    new FuncDataTemplate<IQueryCondition>((condition, _) => {
                        if (condition is null) return null;

                        var valueEditorTemplate = new QueryConditionFieldEditorTemplate {
                            [!QueryConditionFieldEditorTemplate.LinkCacheProperty] = this.GetObservable(LinkCacheProperty).ToBinding(),
                            [!QueryConditionFieldEditorTemplate.ConditionFactoryProperty] = this.GetObservable(ConditionFactoryProperty).ToBinding(),
                        };

                        var contentControl = new ContentControl {
                            [!ContentProperty] = condition.WhenAnyValue(x => x.ConditionState).ToBinding(),
                            DataTemplates = { valueEditorTemplate },
                        };

                        return contentControl;
                    })),
                new TemplateColumn<IQueryCondition>(
                    string.Empty,
                    new FuncDataTemplate<IQueryCondition>((condition, _) => {
                        if (condition is null) return null;

                        return new ToggleButton {
                            DataContext = condition,
                            VerticalAlignment = VerticalAlignment.Top,
                            HorizontalAlignment = HorizontalAlignment.Stretch,
                            HorizontalContentAlignment = HorizontalAlignment.Center,
                            [!ToggleButton.IsCheckedProperty] = new Binding(nameof(IQueryCondition.IsOr)),
                            [!ContentProperty] = condition.WhenAnyValue(x => x.IsOr).Select(x => x ? "Or" : "And").ToBinding(),
                        };
                    })),
            },
        };
    }
}
