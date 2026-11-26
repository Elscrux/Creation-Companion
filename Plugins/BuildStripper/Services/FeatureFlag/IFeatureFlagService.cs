using ReactiveUI.Primitives;
namespace BuildStripper.Services.FeatureFlag;

public interface IFeatureFlagService {
    IObservable<RxVoid> FeatureFlagsChanged { get; }

    IReadOnlyDictionary<Models.FeatureFlag.FeatureFlag, bool> FeatureFlags { get; }
    IEnumerable<Models.FeatureFlag.FeatureFlag> EnabledFeatureFlags { get; }

    bool IsFeatureEnabled(Models.FeatureFlag.FeatureFlag featureFlag);
    void SetFeatureEnabled(Models.FeatureFlag.FeatureFlag featureFlag, bool enabled);

    void AddFeatureFlag(Models.FeatureFlag.FeatureFlag featureFlag, bool enabled = true);
    void RemoveFeatureFlag(Models.FeatureFlag.FeatureFlag featureFlag);
}
