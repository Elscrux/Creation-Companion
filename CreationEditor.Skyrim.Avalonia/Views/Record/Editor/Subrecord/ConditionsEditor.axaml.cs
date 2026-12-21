using System.Collections;
using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using CreationEditor.Avalonia.Views;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.Subrecord;
using CreationEditor.Skyrim.Avalonia.Resources.Constants;
using CreationEditor.Skyrim.Avalonia.Services.Record.Editor;
using DynamicData.Binding;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Skyrim.Avalonia.Views.Record.Editor.Subrecord;

public partial class ConditionsEditor : ActivatableUserControl {
    /// <summary>
    /// List of conditions which can be modified in the editor.
    /// </summary>
    [GeneratedStyledProperty] public partial IObservableCollection<EditableCondition> Conditions { get; set; }
    /// <summary>
    /// Assigns a context which is used to determine available conditions functions, run on types and more.
    /// </summary>
    [GeneratedStyledProperty] public partial IMajorRecordGetter? Context { get; set; }
    /// <summary>
    /// Quest context, only needed when the main context is not a quest.
    /// For example this is used for packages with an owning quest.
    /// </summary>
    [GeneratedStyledProperty] public partial IQuestGetter? QuestContext { get; set; }
    /// <summary>
    /// Link Cache to access the load order.
    /// </summary>
    [GeneratedStyledProperty] public partial ILinkCache? LinkCache { get; set; }
    /// <summary>
    /// Controller for copy/paste functionality.
    /// </summary>
    [GeneratedStyledProperty] public partial ConditionCopyPasteController? CopyPasteController { get; set; }
    [GeneratedStyledProperty] public partial ReadOnlyObservableCollection<EditableCondition.ExtendedRunOnType> RunOnTypes { get; set; }
    [GeneratedStyledProperty] public partial ReadOnlyObservableCollection<Condition.Function> Functions { get; set; }
    [GeneratedStyledProperty] public partial FuncDataTemplate<EditableCondition> FunctionTemplate { get; set; }

    public static Func<object, bool> CanDrop { get; } = o => o is EditableCondition;

    public IObservable<bool> CanPaste { get; }
    public IObservable<bool> AnyConditions { get; }
    public IObservable<bool> AnySelected { get; }

    public ConditionsEditor() {
        InitializeComponent();

        AnySelected = this.WhenAnyValue(x => x.ConditionsGrid.SelectedItem)
            .Select(_ => ConditionsGrid.SelectedItems.Count > 0);

        AnyConditions = this.WhenAnyValue(x => x.Conditions.Count)
            .Select(count => count > 0);

        CanPaste = this.WhenAnyValue(x => x.CopyPasteController)
            .WhereNotNull()
            .CombineLatest(this.WhenAnyValue(x => x.CopyPasteController!.CanPaste), (_, x) => x);

        FunctionTemplate = new FuncDataTemplate<EditableCondition>((condition, _) => {
            var autoCompleteBox = new AutoCompleteBox {
                [!AutoCompleteBox.ItemsSourceProperty] = this.GetObservable(FunctionsProperty).ToBinding(),
                FilterMode = AutoCompleteFilterMode.ContainsOrdinal,
                IsTextCompletionEnabled = true,
                MaxDropDownHeight = 750,
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                SelectedItem = condition.Function,
            };

            autoCompleteBox.WhenAnyValue(box => box.SelectedItem)
                .WhereNotNull()
                .OfType<Condition.Function>()
                .ObserveOnGui()
                .SubscribePrimitives(function => condition.Function = function)
                .DisposeWith(ActivatedDisposable);

            // Keep the box in sync when the function changes from outside, e.g. by an undo
            condition.WhenAnyValueUnsafe(x => x.Function)
                .ObserveOnGui()
                .SubscribePrimitives(function => {
                    if (!Equals(autoCompleteBox.SelectedItem, function)) {
                        autoCompleteBox.SelectedItem = function;
                    }
                })
                .DisposeWith(ActivatedDisposable);

            return autoCompleteBox;
        });
    }

    [ReactiveCommand(CanExecute = nameof(AnySelected))]
    public void Copy(IList conditions) {
        CopyPasteController?.Copy(conditions.OfType<EditableCondition>().Select(c => c.ToCondition()));
    }

    [ReactiveCommand(CanExecute = nameof(AnyConditions))]
    public void CopyAll(IList conditions) {
        CopyPasteController?.Copy(conditions.OfType<EditableCondition>().Select(c => c.ToCondition()));
    }

    [ReactiveCommand(CanExecute = nameof(CanPaste))]
    public void Paste(int index) {
        CopyPasteController?.Paste((IList<EditableCondition>) ConditionsGrid.ItemsSource, index + 1);
    }

    protected override void WhenActivated() {
        // Update RunOnTypes when the context changes
        RunOnTypes = this.WhenAnyValue(x => x.Context)
            .Select<IMajorRecordGetter?, EditableCondition.ExtendedRunOnType[]>(context => {
                return context switch {
                    IPackageGetter => [
                        EditableCondition.ExtendedRunOnType.Subject,
                        EditableCondition.ExtendedRunOnType.Target,
                        EditableCondition.ExtendedRunOnType.Reference,
                        EditableCondition.ExtendedRunOnType.LinkedReference,
                        EditableCondition.ExtendedRunOnType.PackageData,
                        EditableCondition.ExtendedRunOnType.Player,
                    ],
                    IQuestGetter or IStoryManagerEventNodeGetter or IStoryManagerBranchNodeGetter or IStoryManagerQuestNodeGetter => [
                        EditableCondition.ExtendedRunOnType.Subject,
                        EditableCondition.ExtendedRunOnType.Target,
                        EditableCondition.ExtendedRunOnType.Reference,
                        EditableCondition.ExtendedRunOnType.LinkedReference,
                        EditableCondition.ExtendedRunOnType.QuestAlias,
                        EditableCondition.ExtendedRunOnType.EventData,
                        EditableCondition.ExtendedRunOnType.Player,
                    ],
                    IDialogResponsesGetter or IMagicEffectGetter or IIdleAnimationGetter or IPerkGetter => [
                        EditableCondition.ExtendedRunOnType.Subject,
                        EditableCondition.ExtendedRunOnType.Target,
                        EditableCondition.ExtendedRunOnType.Reference,
                        EditableCondition.ExtendedRunOnType.CombatTarget,
                        EditableCondition.ExtendedRunOnType.LinkedReference,
                        EditableCondition.ExtendedRunOnType.Player,
                    ],
                    _ => [
                        EditableCondition.ExtendedRunOnType.Subject,
                        EditableCondition.ExtendedRunOnType.Target,
                        EditableCondition.ExtendedRunOnType.Reference,
                        EditableCondition.ExtendedRunOnType.LinkedReference,
                        EditableCondition.ExtendedRunOnType.Player,
                    ],
                };
            })
            .ToObservableCollection(ActivatedDisposable);

        // Update Function when the context changes
        Functions = this.WhenAnyValue(x => x.Context)
            .Select(context => {
                return context switch {
                    IQuestGetter => ConditionConstants.QuestAndStoryManagerOnlyFunctions.Concat(ConditionConstants.QuestOnlyFunctions),
                    IStoryManagerEventNodeGetter => ConditionConstants.QuestAndStoryManagerOnlyFunctions,
                    IStoryManagerBranchNodeGetter => ConditionConstants.QuestAndStoryManagerOnlyFunctions,
                    IStoryManagerQuestNodeGetter => ConditionConstants.QuestAndStoryManagerOnlyFunctions,
                    IPerkGetter => ConditionConstants.PerkOnlyFunctions,
                    IPackageGetter { OwnerQuest.IsNull: true } => ConditionConstants.PackageOnlyFunctions,
                    IPackageGetter => ConditionConstants.PackageOnlyFunctions.Concat(ConditionConstants.QuestOnlyFunctions),
                    ICameraPathGetter => ConditionConstants.CameraPathOnlyFunctions,
                    _ => [],
                };
            })
            .Select(additional => ConditionConstants.BaseFunctions.Concat(additional))
            .ToObservableCollection(ActivatedDisposable);
    }
}
