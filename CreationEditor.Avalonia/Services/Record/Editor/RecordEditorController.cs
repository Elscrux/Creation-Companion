using Avalonia.Controls;
using Avalonia.Input;
using CreationEditor.Avalonia.Models.Docking;
using CreationEditor.Avalonia.Services.Docking;
using CreationEditor.Avalonia.ViewModels.Record.Editor;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using Serilog;
namespace CreationEditor.Avalonia.Services.Record.Editor;

using EditorControl = (Control Control, IRecordEditorVM EditorVM);

public sealed class RecordEditorController : IRecordEditorController, IDisposable {
    private readonly MultipleDisposable _disposable = new();
    private readonly ILogger _logger;
    private readonly IDockingManagerService _dockingManagerService;
    private readonly IRecordEditorFactory _recordEditorFactory;
    private readonly IEnumerable<IRecordEditorActionsProvider> _actionsProviders;

    private readonly Dictionary<FormKey, EditorControl> _openRecordEditors = new();

    public RecordEditorController(
        ILogger logger,
        IDockingManagerService dockingManagerService,
        IRecordEditorFactory recordEditorFactory,
        IEnumerable<IRecordEditorActionsProvider> actionsProviders) {
        _logger = logger;
        _dockingManagerService = dockingManagerService;
        _recordEditorFactory = recordEditorFactory;
        _actionsProviders = actionsProviders;

        _dockingManagerService.Closed
            .SubscribePrimitives(OnClosed)
            .DisposeWith(_disposable);
    }

    public bool AnyEditorsOpen() => _openRecordEditors.Count > 0;

    public void OpenEditor(IMajorRecord record) {
        if (_openRecordEditors.TryGetValue(record.FormKey, out var editorControl)) {
            // Select editor as active
            _dockingManagerService.Focus(editorControl.Control);
        } else {
            // Open new editor
            if (_recordEditorFactory.FromType(record, out var control, out var editor)) {
                ApplyActions(control, editor);
                _dockingManagerService.AddControl(
                    control,
                    new DockConfig {
                        DockInfo = new DockInfo {
                            Header = record.EditorID ?? record.FormKey.ToString(),
                        },
                        Dock = Dock.Right,
                        DockMode = DockMode.Document,
                        GridSize = new GridLength(2, GridUnitType.Star),
                    });
                _openRecordEditors.Add(record.FormKey, new EditorControl(control, editor));
            } else {
                _logger.Here().Warning("Cannot open record editor of type {Type} because no such editor is available", record.GetType());
            }
        }
    }

    private void ApplyActions(Control control, IRecordEditorVM editor) {
        var actions = GetActions(editor);

        foreach (var action in actions) {
            if (action.HotKey is null) continue;

            control.KeyBindings.Add(new KeyBinding {
                Gesture = action.HotKey,
                Command = action.Command,
            });
        }
    }

    private IEnumerable<RecordEditorAction> GetActions(IRecordEditorVM editor) {
        foreach (var provider in _actionsProviders) {
            if (!provider.CanProvide(editor)) continue;

            foreach (var action in provider.GetActions(editor)) {
                yield return action;
            }
        }

        foreach (var action in editor.Session.DefaultActions) {
            yield return action;
        }
    }

    public void CloseEditor(IMajorRecord record) {
        if (_openRecordEditors.TryGetValue(record.FormKey, out var editorControl)) {
            _dockingManagerService.RemoveControl(editorControl.Control);

            RemoveFromEditorCache(editorControl.Control);
        }
    }

    public void CloseAllEditors() {
        foreach (var control in _openRecordEditors.Values.Select(x => x.Control)) {
            _dockingManagerService.RemoveControl(control);

            RemoveFromEditorCache(control);
        }

        _openRecordEditors.Clear();
    }

    private void OnClosed(IDockedItem dockedItem) {
        RemoveFromEditorCache(dockedItem.Control);
    }

    private void RemoveFromEditorCache(Control editor) {
        var editorsToRemove = _openRecordEditors
            .Where(x => ReferenceEquals(x.Value.Control, editor))
            .ToList();

        foreach (var (formKey, editorControl) in editorsToRemove) {
            editorControl.EditorVM.Session.SaveCommand.Execute().SubscribePrimitives();

            _openRecordEditors.Remove(formKey);
        }
    }

    public void Dispose() => _disposable.Dispose();
}
