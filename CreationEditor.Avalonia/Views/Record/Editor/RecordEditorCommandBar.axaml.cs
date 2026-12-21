using System.Collections.Specialized;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using FluentAvalonia.UI.Controls;
namespace CreationEditor.Avalonia.Views.Record.Editor;

/// <summary>
/// Command bar shared by all record editors. Provides Save, Undo and Redo bound to the editor session and an
/// analyzer status indicator whose flyout stays open until its button is clicked again.
/// Additional editor specific commands can be added through <see cref="AdditionalCommands"/>.
/// </summary>
public partial class RecordEditorCommandBar : UserControl {
    private readonly List<IFACommandBarElement> _mirroredCommands = [];

    /// <summary>
    /// Additional commands shown before the analyzer status indicator. Any <see cref="IFACommandBarElement"/> can be added,
    /// for example an <see cref="FACommandBarButton"/> or <see cref="FACommandBarSeparator"/>.
    /// </summary>
    public AvaloniaList<IFACommandBarElement> AdditionalCommands { get; } = [];

    public RecordEditorCommandBar() {
        InitializeComponent();

        AdditionalCommands.CollectionChanged += OnAdditionalCommandsChanged;
        ConfigureAnalyzerFlyout();
        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
    }

    private void ConfigureAnalyzerFlyout() {
        if (AnalyzerButton.Flyout is not Flyout flyout) return;

        flyout.Popup.IsLightDismissEnabled = false;
        flyout.Popup.AddHandler(KeyDownEvent, OnFlyoutKeyDown);
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e) {
        if (e.Key == Key.Escape && AnalyzerButton.Flyout is { IsOpen: true }) {
            e.Handled = true;
        }
    }

    private void OnFlyoutKeyDown(object? sender, KeyEventArgs e) {
        if (e.Key == Key.Escape) {
            e.Handled = true;
        }
    }

    private void OnAdditionalCommandsChanged(object? sender, NotifyCollectionChangedEventArgs e) => SyncAdditionalCommands();

    private void SyncAdditionalCommands() {
        foreach (var command in _mirroredCommands) {
            CommandBar.PrimaryCommands.Remove(command);
        }

        _mirroredCommands.Clear();

        var analyzerIndex = CommandBar.PrimaryCommands.IndexOf(AnalyzerButton);
        foreach (var command in AdditionalCommands) {
            if (analyzerIndex < 0) {
                CommandBar.PrimaryCommands.Add(command);
            } else {
                CommandBar.PrimaryCommands.Insert(analyzerIndex++, command);
            }

            _mirroredCommands.Add(command);
        }
    }
}
