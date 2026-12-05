using Avalonia.Controls;
using Avalonia.Input;
using CreationEditor.Avalonia.Converter;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.Services.Actions;

public sealed class InjectedContextMenuProvider : IContextMenuProvider {
    private readonly Dictionary<ContextActionGroup, List<ContextAction>> _groups;
    private readonly Dictionary<KeyGesture, List<ContextAction>> _hotKeys = [];

    public InjectedContextMenuProvider(IEnumerable<IContextActionsProvider> contextActionProviders) {
        _groups = contextActionProviders
            .Select(p => p.GetActions())
            .SelectMany(x => x)
            .GroupBy(x => x.Group)
            .ToDictionary(x => x.Key, x => x.ToList());

        foreach (var actions in _groups
            .SelectMany(x => x.Value)
            .GroupBy(x => x.HotKeyFactory?.Invoke())) {
            if (actions.Key is null) continue;

            var contextAction = actions
                .OrderByDescending(x => x.Priority)
                .ToList();

            _hotKeys.Add(actions.Key, contextAction);
        }
    }

    public void TryToExecuteHotkey(KeyGesture keyGesture, Func<SelectedListContext> contextFactory) {
        if (!_hotKeys.TryGetValue(keyGesture, out var contextActions)) return;

        var contextAction = contextActions.FirstOrDefault();
        if (contextAction is null) return;

        using var disposable = contextAction.Command?.Execute(contextFactory()).SubscribePrimitives();
    }

    public IEnumerable<Control> GetMenuItems(SelectedListContext context) {
        var groups = _groups.OrderByDescending(x => x.Key.Priority)
            // Get all the menu items for each group
            .Select(p => p.Value
                .Where(x => x.IsVisible(context))
                .OrderByDescending(x => x.Priority)
                .ToList());

        // Flatten the groups into a single list and add separators between groups
        var needSeparator = false;
        foreach (var group in groups) {
            var items = MergeByParent(group, context).ToList();
            if (items.Count == 0) continue;

            if (needSeparator) {
                yield return new Separator();
            }

            foreach (var item in items) {
                yield return item;
            }

            needSeparator = true;
        }
    }

    private static IEnumerable<Control> MergeByParent(IReadOnlyList<ContextAction> actions, SelectedListContext context) {
        // Actions sharing the same parent are merged into a single parent menu item.
        // Parented actions are ordered by their parent's priority, unparented actions by their own priority,
        // so parent menus integrate with the rest of the menu items.
        var parentActions = new Dictionary<ContextActionParent, List<ContextAction>>();
        var entries = new List<(int Priority, ContextActionParent? Parent, List<ContextAction> Actions)>();
        foreach (var action in actions) {
            if (action.Parent is null) {
                entries.Add((action.Priority, null, [action]));
            } else if (!parentActions.TryGetValue(action.Parent, out var grouped)) {
                grouped = [action];
                parentActions.Add(action.Parent, grouped);
                entries.Add((action.Parent.Priority, action.Parent, grouped));
            } else {
                grouped.Add(action);
            }
        }

        foreach (var (_, parent, groupedActions) in entries.OrderByDescending(x => x.Priority)) {
            if (parent is null) {
                foreach (var action in groupedActions) {
                    yield return action.MenuItemFactory(context);
                }
            } else {
                yield return new MenuItem {
                    Header = parent.Header,
                    Icon = IconConverters.ToIcon(parent.Icon),
                    ItemsSource = groupedActions
                        .Select(action => action.MenuItemFactory(context))
                        .ToList(),
                };
            }
        }
    }

    public void ExecutePrimary(SelectedListContext context) {
        var primary = _groups
            .SelectMany(x => x.Value)
            .FirstOrDefault(x => x.IsPrimary && x.IsVisible(context));

        using var disposable = primary?.Command?.Execute(context).SubscribePrimitives();
    }
}
