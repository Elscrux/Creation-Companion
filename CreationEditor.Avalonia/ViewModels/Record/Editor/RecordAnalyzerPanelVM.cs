using CreationEditor.Avalonia.Services.Actions;
using CreationEditor.Avalonia.Services.Analyzer;
using CreationEditor.Avalonia.Services.Record.Editor;
using CreationEditor.Avalonia.ViewModels.Analyzer;
using CreationEditor.Services.Analyzer;
using CreationEditor.Services.Environment;
using CreationEditor.Services.Mutagen.References;
using DynamicData.Binding;
using Mutagen.Bethesda.Analyzers.Reporting.Handlers;
using Mutagen.Bethesda.Analyzers.SDK.Topics;
using Mutagen.Bethesda.Plugins.Records;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.ViewModels.Record.Editor;

/// <summary>
/// Live analyzer results for the record currently being edited in a record editor.
/// Results are refreshed with a debounce whenever the local record state changes.
/// </summary>
public sealed partial class RecordAnalyzerPanelVM : ViewModel {
    private readonly IRecordAnalyzerRunner _recordAnalyzerRunner;
    private readonly IAnalyzerResultInfoFactory _analyzerResultInfoFactory;
    private readonly ILinkCacheProvider _linkCacheProvider;
    private readonly IFormattedTopicFormatter _topicFormatter;
    private readonly IReferenceService _referenceService;
    private readonly IContextMenuProvider _contextMenuProvider;
    private readonly Signal<RxVoid> _resultsCleared = new();
    private readonly Signal<AnalyzerResult> _resultReceived = new();
    private CancellationTokenSource? _cancellationTokenSource;

    public ObservableCollectionExtended<AnalyzerResultVM> Results { get; } = [];

    [Reactive] public partial bool IsAnalyzing { get; set; }

    [ObservableAsProperty] public partial Severity HighestSeverity { get; }
    [ObservableAsProperty] public partial int ResultCount { get; }
    [ObservableAsProperty] public partial string AnalyzerSummary { get; }

    public RecordAnalyzerPanelVM(
        IRecordEditorSession session,
        IRecordAnalyzerRunner recordAnalyzerRunner,
        IAnalyzerResultInfoFactory analyzerResultInfoFactory,
        ILinkCacheProvider linkCacheProvider,
        IFormattedTopicFormatter topicFormatter,
        IReferenceService referenceService,
        IContextMenuProvider contextMenuProvider) {
        _recordAnalyzerRunner = recordAnalyzerRunner;
        _analyzerResultInfoFactory = analyzerResultInfoFactory;
        _linkCacheProvider = linkCacheProvider;
        _topicFormatter = topicFormatter;
        _referenceService = referenceService;
        _contextMenuProvider = contextMenuProvider;

        _resultsCleared
            .ObserveOnGui()
            .SubscribePrimitives(_ => Results.Clear())
            .DisposeWith(Disposables);

        _resultReceived
            .ObserveOnGui()
            .SubscribePrimitives(AddResult)
            .DisposeWith(Disposables);

        var resultChanges = Results.ObserveCollectionChanges();
        _highestSeverityHelper = resultChanges
            .Select(_ => Results.Count == 0
                ? Severity.None
                : Results.Max(x => x.Result.Topic.Severity))
            .ToProperty(this, x => x.HighestSeverity)
            .DisposeWith(Disposables);

        _resultCountHelper = resultChanges
            .Select(_ => Results.Count)
            .ToProperty(this, x => x.ResultCount)
            .DisposeWith(Disposables);

        _analyzerSummaryHelper = this.WhenAnyValue(
                x => x.IsAnalyzing,
                x => x.ResultCount,
                x => x.HighestSeverity,
                AnalyzeSummary)
            .ToProperty(this, x => x.AnalyzerSummary)
            .DisposeWith(Disposables);

        session.LocalRecordChanged
            .ObserveOnTaskpool()
            .ThrottleMedium()
            .SubscribePrimitives(record => _ = AnalyzeAndUpdate(record))
            .DisposeWith(Disposables);
    }

    private async Task AnalyzeAndUpdate(IMajorRecordGetter record) {
        _cancellationTokenSource?.Cancel();
        var cancellationTokenSource = _cancellationTokenSource = new CancellationTokenSource();

        IsAnalyzing = true;
        try {
            _resultsCleared.OnNext(RxVoid.Default);

            await foreach (var result in _recordAnalyzerRunner.AnalyzeRecord(record, cancellationTokenSource.Token)) {
                _resultReceived.OnNext(result);
            }
        } catch (OperationCanceledException) {
            // Superseded by a newer edit
        } finally {
            if (_cancellationTokenSource == cancellationTokenSource) {
                IsAnalyzing = false;
            }
        }
    }

    private static string AnalyzeSummary(bool isAnalyzing, int resultCount, Severity highestSeverity) {
        if (isAnalyzing) return "Analyzer: Analyzing...";
        if (resultCount == 0) return "Analyzer: No issues found";

        return $"Analyzer: {resultCount} {(resultCount == 1 ? "issue" : "issues")} ({highestSeverity})";
    }

    private void AddResult(AnalyzerResult result) {
        var info = _analyzerResultInfoFactory.Create(result, _linkCacheProvider.LinkCache);
        Results.Add(new AnalyzerResultVM(_referenceService, _linkCacheProvider, _contextMenuProvider, info, _topicFormatter) {
            ShowContext = false,
        });
    }
}
