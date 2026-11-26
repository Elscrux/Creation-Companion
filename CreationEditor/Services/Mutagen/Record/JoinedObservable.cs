using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;
namespace CreationEditor.Services.Mutagen.Record;

/// <summary>
/// An observable that takes a subject with an update action.
/// All subscribing objects will be called before and after the update action is executed whenever the subject emits an update. 
/// </summary>
/// <typeparam name="T">Type of the object that is observed</typeparam>
public sealed class JoinedObservable<T> {
    public Signal<UpdateAction<T>> Signal { get; }

    private readonly Lock _lock = new();
    private readonly List<Func<T, Action<T>>> _actions = [];

    public JoinedObservable(Signal<UpdateAction<T>> signal) {
        Signal = signal;

        Signal.SubscribePrimitives(updateAction => {
            // Run all pre update actions and gather post update actions
            var postUpdateActions = _actions.Select(func => func(updateAction.Item)).ToArray();

            updateAction.UpdateItem();

            // Run all post update actions
            foreach (var postUpdateAction in postUpdateActions) {
                postUpdateAction(updateAction.Item);
            }
        });
    }

    /// <summary>
    /// Register an update function that will be called before and after every update to the underlying Signal.
    /// </summary>
    /// <param name="function">Function that takes the object pre-update
    /// and returns an action that should be called when the update is performed.</param>
    /// <returns>Disposable to unregister the update function</returns>
    public IDisposable Subscribe(Func<T, Action<T>> function) {
        lock (_lock) {
            _actions.Add(function);
        }

        return new ActionDisposable(() => {
            lock (_lock) {
                _actions.Remove(function);
            }
        });
    }
}
