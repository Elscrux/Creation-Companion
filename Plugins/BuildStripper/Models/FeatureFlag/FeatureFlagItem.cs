using CreationEditor.Avalonia.Models.Selectables;
using ReactiveUI.SourceGenerators;
namespace BuildStripper.Models.FeatureFlag;

[IReactiveObject]
public sealed partial class FeatureFlagItem(FeatureFlag featureFlag, bool isSelected = false) : IReactiveSelectable {
    public FeatureFlagItem() : this(new FeatureFlag("", default!, [], [])) {}
    [Reactive] public partial bool IsSelected { get; set; } = isSelected;
    public FeatureFlag FeatureFlag { get; } = featureFlag;
}
