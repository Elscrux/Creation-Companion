using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CreationEditor.Avalonia.Models.Analyzer;
using CreationEditor.Avalonia.Services.Analyzer;
using CreationEditor.Avalonia.Services.Record.Editor;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Avalonia.ViewModels.Analyzer;
using CreationEditor.Avalonia.ViewModels.Record.Editor;
using CreationEditor.Avalonia.Views.Record.Editor;
using CreationEditor.Services.Analyzer;
using CreationEditor.Services.Environment;
using FluentAvalonia.Styling;
using FluentAvalonia.UI.Controls;
using Mutagen.Bethesda.Analyzers.Reporting.Handlers;
using Mutagen.Bethesda.Analyzers.SDK.Topics;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using Xunit;
namespace CreationEditor.Avalonia.Tests.Views.Record.Editor;

public sealed class RecordEditorCommandBarTests {
    private sealed class StubSession : ViewModel, IRecordEditorSession {
        private readonly Signal<IMajorRecordGetter> _localRecordChanged = new();

        public ReactiveCommand<RxVoid, RxVoid> SaveCommand { get; } = ReactiveCommand.Create(() => { });
        public ReactiveCommand<RxVoid, RxVoid> UndoCommand { get; } = ReactiveCommand.Create(() => { });
        public ReactiveCommand<RxVoid, RxVoid> RedoCommand { get; } = ReactiveCommand.Create(() => { });
        public IMajorRecord Record => throw new NotSupportedException();
        public ILinkCacheProvider LinkCacheProvider => throw new NotSupportedException();
        public IEnumerable<RecordEditorAction> DefaultActions => [];
        public IObservable<IMajorRecordGetter> LocalRecordChanged => _localRecordChanged;
        public IMajorRecordGetter GetLocalRecord() => throw new NotSupportedException();
    }

    private sealed class StubLinkCacheProvider : ILinkCacheProvider {
        public ILinkCache LinkCache => null!;
        public IObservable<ILinkCache> LinkCacheChanged => new Signal<ILinkCache>();
    }

    private sealed class StubAnalyzerRunner : IRecordAnalyzerRunner {
        public async IAsyncEnumerable<AnalyzerResult> AnalyzeRecord(
            IMajorRecordGetter record,
            [EnumeratorCancellation] CancellationToken cancellationToken = default) {
            await Task.CompletedTask;
            yield break;
        }
    }

    private sealed class StubEditorVM(IRecordEditorSession session, RecordAnalyzerPanelVM analyzerPanel) : IRecordEditorVM {
        public IRecordEditorSession Session { get; } = session;
        public RecordAnalyzerPanelVM AnalyzerPanel { get; } = analyzerPanel;
    }

    private static AnalyzerResult CreateAnalyzerResult(Severity severity) {
        var topicDefinition = new TopicDefinition(new TopicId("Test", 1), "Test topic", severity);
        return new AnalyzerResult {
            Topic = new Topic {
                FormattedTopic = topicDefinition.Format(),
                Severity = severity,
                AnalyzerType = null,
                MetaData = [],
            },
            Record = null,
            ModKey = null,
        };
    }

    private static AnalyzerResultVM CreateResultVM(Severity severity) {
        var info = new AnalyzerResultInfo {
            Result = CreateAnalyzerResult(severity),
            RecordDisplayName = "Unknown Record",
        };
        return new AnalyzerResultVM(null!, null!, null!, info, new FormattedTopicFormatter()) {
            ShowContext = false,
        };
    }

    private static (Window Window, RecordEditorCommandBar Bar, StubSession Session, RecordAnalyzerPanelVM Panel, FACommandBar CommandBar)
        CreateCommandBar() {
        var session = new StubSession();
        var panel = new RecordAnalyzerPanelVM(
            session,
            new StubAnalyzerRunner(),
            new AnalyzerResultInfoFactory(),
            new StubLinkCacheProvider(),
            new FormattedTopicFormatter(),
            null!,
            null!);
        var vm = new StubEditorVM(session, panel);

        var window = new Window {
            Width = 1000,
            Height = 200,
            Styles = { new FluentAvaloniaTheme() },
        };
        window.Show();

        var bar = new RecordEditorCommandBar {
            DataContext = vm,
        };
        window.Content = bar;

        // The FACommandBar template crashes in headless mode without a full app, it is not relevant here.
        // Attach the view first so its visual tree is rooted, then hide the command bar before the layout pass.
        foreach (var commandBar in bar.GetVisualDescendants().OfType<FACommandBar>().ToList()) {
            commandBar.IsVisible = false;
        }

        Dispatcher.UIThread.RunJobs();

        var inner = bar.GetVisualDescendants().OfType<FACommandBar>().Single();
        return (window, bar, session, panel, inner);
    }

    [AvaloniaFact]
    public void DefaultCommands_AreBoundToSession() {
        var (_, _, session, _, commandBar) = CreateCommandBar();

        var buttons = commandBar.PrimaryCommands.OfType<FACommandBarButton>().ToList();
        Assert.Equal(4, buttons.Count);

        var save = buttons[0];
        var undo = buttons[1];
        var redo = buttons[2];
        var analyzer = buttons[3];

        Assert.Equal("Save", save.Label);
        Assert.Equal("Undo", undo.Label);
        Assert.Equal("Redo", redo.Label);
        Assert.Same(session.SaveCommand, save.Command);
        Assert.Same(session.UndoCommand, undo.Command);
        Assert.Same(session.RedoCommand, redo.Command);

        Assert.IsType<FACommandBarSeparator>(commandBar.PrimaryCommands[3]);
        Assert.Same(analyzer, commandBar.PrimaryCommands[^1]);
    }

    [AvaloniaFact]
    public void AdditionalCommands_AreInsertedBeforeAnalyzerButton() {
        var (_, bar, _, _, commandBar) = CreateCommandBar();

        var analyzer = Assert.IsType<FACommandBarButton>(commandBar.PrimaryCommands[^1]);
        var extraButton = new FACommandBarButton { Label = "Extra" };
        var extraSeparator = new FACommandBarSeparator();

        bar.AdditionalCommands.Add(extraButton);
        bar.AdditionalCommands.Add(extraSeparator);

        Assert.Equal(7, commandBar.PrimaryCommands.Count);
        Assert.Equal(4, commandBar.PrimaryCommands.IndexOf(extraButton));
        Assert.Equal(5, commandBar.PrimaryCommands.IndexOf(extraSeparator));
        Assert.Equal(6, commandBar.PrimaryCommands.IndexOf(analyzer));

        bar.AdditionalCommands.Remove(extraButton);
        Assert.DoesNotContain(extraButton, commandBar.PrimaryCommands);
        Assert.Equal(6, commandBar.PrimaryCommands.Count);
        Assert.Equal(4, commandBar.PrimaryCommands.IndexOf(extraSeparator));
        Assert.Equal(5, commandBar.PrimaryCommands.IndexOf(analyzer));

        bar.AdditionalCommands.Clear();
        Assert.DoesNotContain(extraSeparator, commandBar.PrimaryCommands);
        Assert.Equal(5, commandBar.PrimaryCommands.Count);
        Assert.Equal(4, commandBar.PrimaryCommands.IndexOf(analyzer));
    }

    [AvaloniaFact]
    public void AnalyzerButton_ReflectsHighestSeverity() {
        var (_, _, _, panel, commandBar) = CreateCommandBar();

        var analyzer = Assert.IsType<FACommandBarButton>(commandBar.PrimaryCommands[^1]);

        var noneIcon = Assert.IsType<FASymbolIconSource>(analyzer.IconSource);
        Assert.Equal(FASymbol.Checkmark, noneIcon.Symbol);
        Assert.Equal("Analyzer: No issues found", ToolTip.GetTip(analyzer));

        panel.Results.Add(CreateResultVM(Severity.Warning));
        Dispatcher.UIThread.RunJobs();

        var warningIcon = Assert.IsType<FASymbolIconSource>(analyzer.IconSource);
        Assert.Equal(FASymbol.Important, warningIcon.Symbol);
        Assert.Equal("Analyzer: 1 issue (Warning)", ToolTip.GetTip(analyzer));

        panel.Results.Add(CreateResultVM(Severity.Error));
        panel.Results.Add(CreateResultVM(Severity.CTD));
        Dispatcher.UIThread.RunJobs();

        var ctdIcon = Assert.IsType<FASymbolIconSource>(analyzer.IconSource);
        Assert.Equal(FASymbol.Dismiss, ctdIcon.Symbol);
        Assert.Equal("Analyzer: 3 issues (CTD)", ToolTip.GetTip(analyzer));

        panel.Results.Clear();
        Dispatcher.UIThread.RunJobs();

        var clearedIcon = Assert.IsType<FASymbolIconSource>(analyzer.IconSource);
        Assert.Equal(FASymbol.Checkmark, clearedIcon.Symbol);
        Assert.Equal("Analyzer: No issues found", ToolTip.GetTip(analyzer));
    }

    [AvaloniaFact]
    public void AnalyzerFlyout_IsStickyAndHostsAnalyzerPanel() {
        var (_, bar, _, panel, commandBar) = CreateCommandBar();

        var analyzer = Assert.IsType<FACommandBarButton>(commandBar.PrimaryCommands[^1]);
        var flyout = Assert.IsType<Flyout>(analyzer.Flyout);
        Assert.False(flyout.Popup.IsLightDismissEnabled);

        var border = Assert.IsType<Border>(flyout.Content);
        var panelView = Assert.IsType<RecordAnalyzerPanelView>(border.Child);

        flyout.ShowAt(bar);
        Dispatcher.UIThread.RunJobs();

        Assert.True(flyout.IsOpen);
        Assert.Same(panel, panelView.DataContext);

        flyout.Hide();
        Dispatcher.UIThread.RunJobs();
        Assert.False(flyout.IsOpen);
    }
}
