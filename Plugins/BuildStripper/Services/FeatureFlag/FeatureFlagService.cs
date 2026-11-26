using CreationEditor.Services.State;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
namespace BuildStripper.Services.FeatureFlag;

public sealed class FeatureFlagService : IFeatureFlagService {
    private readonly Dictionary<Models.FeatureFlag.FeatureFlag, bool> _featureFlags = [];

    public IStateRepository<Models.FeatureFlag.FeatureFlag, Models.FeatureFlag.FeatureFlag, string> StateRepository { get; }


    public IObservable<RxVoid> FeatureFlagsChanged => _featureFlagsChanged;
    private readonly BehaviorSignal<RxVoid> _featureFlagsChanged = new(RxVoid.Default);

    public IReadOnlyDictionary<Models.FeatureFlag.FeatureFlag, bool> FeatureFlags => _featureFlags;

    public IEnumerable<Models.FeatureFlag.FeatureFlag> EnabledFeatureFlags => FeatureFlags.Where(kv => kv.Value).Select(kv => kv.Key);

    public FeatureFlagService(
        IStateRepositoryFactory<Models.FeatureFlag.FeatureFlag, Models.FeatureFlag.FeatureFlag, string> stateRepositoryFactory) {
        StateRepository = stateRepositoryFactory.CreateCached("FeatureFlags");

        foreach (var featureFlag in StateRepository.LoadAll()) {
            // Ensure radius settings are not below their minimum values
            for (var i = 0; i < featureFlag.AllowedRegions.Count; i++) {
                if (featureFlag.AllowedRegions[i].CellViewDistanceRangeToKeepOutsidePlayableArea < 2) {
                    featureFlag.AllowedRegions[i] = featureFlag.AllowedRegions[i] with { CellViewDistanceRangeToKeepOutsidePlayableArea = 2 };
                }
            }

            _featureFlags.Add(featureFlag, true);
        }

        _featureFlagsChanged.OnNext(RxVoid.Default);
    }

    public bool IsFeatureEnabled(Models.FeatureFlag.FeatureFlag featureFlag) => FeatureFlags.GetValueOrDefault(featureFlag, false);

    public void SetFeatureEnabled(Models.FeatureFlag.FeatureFlag featureFlag, bool enabled) {
        var previouslyEnabled = IsFeatureEnabled(featureFlag);
        _featureFlags[featureFlag] = enabled;

        if (previouslyEnabled != enabled) _featureFlagsChanged.OnNext(RxVoid.Default);
    }

    public void AddFeatureFlag(Models.FeatureFlag.FeatureFlag featureFlag, bool enabled = true) {
        _featureFlags[featureFlag] = enabled;
        _featureFlagsChanged.OnNext(RxVoid.Default);
        StateRepository.Update(_ => featureFlag, featureFlag.Name);
    }

    public void RemoveFeatureFlag(Models.FeatureFlag.FeatureFlag featureFlag) {
        if (!_featureFlags.Remove(featureFlag)) return;

        StateRepository.Delete(featureFlag.Name);
        _featureFlagsChanged.OnNext(RxVoid.Default);
    }
}
