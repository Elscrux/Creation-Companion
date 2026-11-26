using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using CreationEditor.Avalonia.Views;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.Subrecord;
using CreationEditor.Skyrim.Avalonia.Resources.DataTemplates;
using Mutagen.Bethesda.Plugins.Cache;
using ReactiveUI.Primitives;
namespace CreationEditor.Skyrim.Avalonia.Views.Record.Editor.Subrecord;

public partial class ConditionValue : ActivatableUserControl {
    private static readonly IList<ICustomConditionValueDataTemplate> ConditionValueTemplates
        = typeof(ICustomConditionValueDataTemplate)
            .GetAllSubClasses<ICustomConditionValueDataTemplate>()
            .ToArray();

    [GeneratedStyledProperty] public partial EditableCondition Condition { get; set; }
    [GeneratedStyledProperty] public partial ILinkCache? LinkCache { get; set; }
    [GeneratedStyledProperty] public partial IObservable<RxVoid>? ConditionDataChanged { get; set; }

    private IDisposable? _valueSubscription;

    public ConditionValue() {
        InitializeComponent();
    }

    protected override void WhenActivated() {
        this.WhenAnyValue(
                x => x.ConditionDataChanged,
                x => x.LinkCache,
                x => x.Condition,
                x => x.Condition.Data,
                (conditionDataChanged, linkCache, condition, data)
                    => (ConditionDataChanged: conditionDataChanged, LinkCache: linkCache, Condition: condition, Data: data))
            .SubscribePrimitives(x => {
                var template = ConditionValueTemplates.FirstOrDefault(c => c.Match(x.Condition.Function));
                if (template is null || x.LinkCache is null) {
                    Content = new NumericUpDown {
                        DataContext = x.Condition,
                        [!NumericUpDown.ValueProperty] = new Binding(nameof(EditableCondition.FloatValue)),
                        VerticalAlignment = VerticalAlignment.Top,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        ShowButtonSpinner = false,
                        FormatString = "N4",
                    };
                } else {
                    _valueSubscription?.Dispose();
                    _valueSubscription = template.Build(x.LinkCache, x.Condition, x.Data, x.ConditionDataChanged)
                        .ObserveOnGui()
                        .BindTo(this, conditionValue => conditionValue.Content)
                        .DisposeWith(ActivatedDisposable);
                }
            })
            .DisposeWith(ActivatedDisposable);
    }
}
