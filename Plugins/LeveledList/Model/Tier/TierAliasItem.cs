using ReactiveUI.SourceGenerators;
namespace LeveledList.Model.Tier;

[IReactiveObject]
public sealed partial class TierAliasItem {
    [Reactive] public partial TierItem? Alias { get; set; }
    [Reactive] public partial TierItem? Original { get; set; }
}
