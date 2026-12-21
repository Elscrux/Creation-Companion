using System.Diagnostics;
using System.Runtime.CompilerServices;
using CreationEditor.Avalonia.Services.Analyzer;
using CreationEditor.Avalonia.Services.Record.Editor;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Avalonia.ViewModels.Record.Editor;
using CreationEditor.Services.Analyzer;
using CreationEditor.Services.Environment;
using Mutagen.Bethesda.Analyzers.Reporting.Handlers;
using Mutagen.Bethesda.Analyzers.SDK.Topics;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using Xunit;
namespace CreationEditor.Avalonia.Tests.Record.Editor;

public sealed class RecordAnalyzerPanelVMTests {
    private sealed class StubSession : ViewModel, IRecordEditorSession {
        private readonly Signal<IMajorRecordGetter> _localRecordChanged = new();

        public IMajorRecord Record => throw new NotSupportedException();
        public ReactiveCommand<RxVoid, RxVoid> SaveCommand => throw new NotSupportedException();
        public ReactiveCommand<RxVoid, RxVoid> UndoCommand => throw new NotSupportedException();
        public ReactiveCommand<RxVoid, RxVoid> RedoCommand => throw new NotSupportedException();
        public ILinkCacheProvider LinkCacheProvider => throw new NotSupportedException();
        public IEnumerable<RecordEditorAction> DefaultActions => [];
        public IObservable<IMajorRecordGetter> LocalRecordChanged => _localRecordChanged;
        public IMajorRecordGetter GetLocalRecord() => throw new NotSupportedException();

        public void EmitLocalRecordChanged(IMajorRecordGetter record) => _localRecordChanged.OnNext(record);
    }

    private sealed class StubLinkCacheProvider : ILinkCacheProvider {
        public ILinkCache LinkCache => null!;
        public IObservable<ILinkCache> LinkCacheChanged => new Signal<ILinkCache>();
    }

    private sealed class StubAnalyzerRunner : IRecordAnalyzerRunner {
        public Func<IEnumerable<AnalyzerResult>> Results { get; set; } = () => [];
        public TaskCompletionSource? Gate { get; set; }

        public async IAsyncEnumerable<AnalyzerResult> AnalyzeRecord(
            IMajorRecordGetter record,
            [EnumeratorCancellation] CancellationToken cancellationToken = default) {
            if (Gate is not null) await Gate.Task.WaitAsync(cancellationToken);

            foreach (var result in Results()) {
                cancellationToken.ThrowIfCancellationRequested();
                yield return result;
            }
        }
    }

    private static AnalyzerResult CreateResult(Severity severity) {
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

    private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs = 5000) {
        var stopwatch = Stopwatch.StartNew();
        while (!condition() && stopwatch.ElapsedMilliseconds < timeoutMs) {
            await Task.Delay(10);
        }

        Assert.True(condition(), $"Timed out after {timeoutMs}ms waiting for condition");
    }

    private static RecordAnalyzerPanelVM CreatePanel(StubSession session, StubAnalyzerRunner runner) =>
        new(session, runner, new AnalyzerResultInfoFactory(), new StubLinkCacheProvider(), new FormattedTopicFormatter(), null!, null!);

    [Fact]
    public async Task HighestSeverity_TracksResultSeverities() {
        var session = new StubSession();
        var runner = new StubAnalyzerRunner {
            Results = () => [
                CreateResult(Severity.Suggestion),
                CreateResult(Severity.Warning),
                CreateResult(Severity.Error),
            ],
        };
        using var panel = CreatePanel(session, runner);

        Assert.Equal(Severity.None, panel.HighestSeverity);
        Assert.Equal(0, panel.ResultCount);

        session.EmitLocalRecordChanged(null!);
        await WaitUntilAsync(() => !panel.IsAnalyzing && panel.ResultCount == 3);

        Assert.Equal(Severity.Error, panel.HighestSeverity);
        Assert.Equal(3, panel.ResultCount);
        Assert.Equal("Analyzer: 3 issues (Error)", panel.AnalyzerSummary);

        runner.Results = () => [CreateResult(Severity.CTD)];
        session.EmitLocalRecordChanged(null!);
        await WaitUntilAsync(() => !panel.IsAnalyzing && panel.ResultCount == 1);

        Assert.Equal(Severity.CTD, panel.HighestSeverity);
        Assert.Equal(1, panel.ResultCount);
        Assert.Equal("Analyzer: 1 issue (CTD)", panel.AnalyzerSummary);

        runner.Results = () => [];
        session.EmitLocalRecordChanged(null!);
        await WaitUntilAsync(() => !panel.IsAnalyzing && panel.ResultCount == 0);

        Assert.Equal(Severity.None, panel.HighestSeverity);
        Assert.Equal(0, panel.ResultCount);
        Assert.Equal("Analyzer: No issues found", panel.AnalyzerSummary);
    }

    [Fact]
    public async Task AnalyzerSummary_ShowsAnalyzingWhileRunning() {
        var session = new StubSession();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var runner = new StubAnalyzerRunner {
            Results = () => [CreateResult(Severity.Warning)],
            Gate = gate,
        };
        using var panel = CreatePanel(session, runner);

        session.EmitLocalRecordChanged(null!);
        await WaitUntilAsync(() => panel.IsAnalyzing);

        Assert.Equal("Analyzer: Analyzing...", panel.AnalyzerSummary);

        gate.SetResult();
        await WaitUntilAsync(() => !panel.IsAnalyzing && panel.ResultCount == 1);

        Assert.Equal("Analyzer: 1 issue (Warning)", panel.AnalyzerSummary);
    }
}
