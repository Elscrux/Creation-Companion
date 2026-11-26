using System.Collections.ObjectModel;
using Avalonia;
using CreationEditor.Avalonia.Views;
using DynamicData;
using Mutagen.Bethesda.Skyrim;
using ReactiveUI.Primitives;
namespace CreationEditor.Skyrim.Avalonia.Views.Record.Picker;

public partial class QuestAliasPicker : ActivatableUserControl {
    [GeneratedStyledProperty] public partial IQuestGetter? Quest { get; set; }
    [GeneratedStyledProperty] public partial uint AliasIndex { get; set; }
    [GeneratedStyledProperty] public partial ReadOnlyObservableCollection<IQuestAliasGetter>? Aliases { get; set; }
    [GeneratedStyledProperty] public partial IQuestAliasGetter? SelectedAlias { get; set; }
    [GeneratedStyledProperty] public partial IEnumerable<QuestAlias.TypeEnum>? ScopedAliasTypes { get; set; }

    public QuestAliasPicker() {
        InitializeComponent();
    }

    protected override void WhenActivated() {
        // Update the selected alias when index or quest changes
        this.WhenAnyValue(
                x => x.AliasIndex,
                x => x.Quest,
                (index, quest) => (Index: index, Quest: quest))
            .SubscribePrimitives(x => {
                var (index, quest) = x;
                SelectedAlias = quest?.Aliases switch {
                    [] => null,
                    _ => quest?.Aliases.FirstOrDefault(alias => alias.ID == index) ?? quest?.Aliases[0],
                };
            })
            .DisposeWith(ActivatedDisposable);

        // Populate aliases when quest changes
        Aliases = this.WhenAnyValue(
                x => x.Quest,
                x => x.ScopedAliasTypes,
                (quest, scopedAliasTypes) => (Quest: quest, ScopedAliasTypes: scopedAliasTypes))
            .Select(x => {
                if (x.Quest is null) return null;
                if (x.ScopedAliasTypes is null) return x.Quest.Aliases.AsObservableChangeSet();

                return x.Quest.Aliases
                    .Where(alias => x.ScopedAliasTypes.Contains(alias.Type))
                    .AsObservableChangeSet();
            })
            .WhereNotNull()
            .Switch()
            .ToObservableCollection(ActivatedDisposable);

        // Update the index when the selected alias changes
        this.WhenAnyValue(x => x.SelectedAlias)
            .WhereNotNull()
            .SubscribePrimitives(alias => AliasIndex = alias.ID)
            .DisposeWith(ActivatedDisposable);
    }
}
