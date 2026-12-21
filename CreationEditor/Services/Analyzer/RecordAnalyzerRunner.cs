using System.IO.Abstractions;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using CreationEditor.Services.Environment;
using Mutagen.Bethesda.Analyzers.Drivers;
using Mutagen.Bethesda.Analyzers.Reporting.Handlers;
using Mutagen.Bethesda.Analyzers.SDK.Analyzers;
using Mutagen.Bethesda.Analyzers.SDK.Caches;
using Mutagen.Bethesda.Analyzers.SDK.Drops;
using Mutagen.Bethesda.Analyzers.SDK.Topics;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Order;
using Mutagen.Bethesda.Plugins.Records;
using Serilog;
namespace CreationEditor.Services.Analyzer;

/// <summary>
/// Runs isolated and contextual record analyzers on a single record state against the environment link cache.
/// Results are streamed as the analyzers report them.
/// </summary>
public sealed class RecordAnalyzerRunner(
    ILogger logger,
    IFileSystem fileSystem,
    IEditorEnvironment editorEnvironment,
    IEnumerable<IAnalyzer> analyzers) : IRecordAnalyzerRunner {
    private readonly IReadOnlyList<IAnalyzer> _analyzers = analyzers.DistinctBy(x => x.Id).ToList();

    public async IAsyncEnumerable<AnalyzerResult> AnalyzeRecord(IMajorRecordGetter record, [EnumeratorCancellation] CancellationToken cancellationToken = default) {
        if (_analyzers.Count == 0) yield break;

        var channel = Channel.CreateUnbounded<AnalyzerResult>(new UnboundedChannelOptions {
            SingleReader = true,
        });

        var runTask = Task.Run(() => {
                try {
                    RunAnalyzers(record, channel.Writer, cancellationToken);
                    channel.Writer.Complete();
                } catch (Exception ex) {
                    channel.Writer.Complete(ex);
                }
            },
            cancellationToken);

        await foreach (var result in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false)) {
            yield return result;
        }

        await runTask.ConfigureAwait(false);
    }

    private void RunAnalyzers(IMajorRecordGetter record, ChannelWriter<AnalyzerResult> writer, CancellationToken cancellationToken) {
        var recordType = record.GetType();
        var dropbox = new CollectingDropbox(writer);
        var reportParameters = new ReportContextParameters(editorEnvironment.LinkCache);
        var provideCaches = new ProvideCaches(editorEnvironment.LinkCache, []);
        var loadOrder = editorEnvironment.GameEnvironment.LoadOrder;

        foreach (var analyzer in _analyzers) {
            cancellationToken.ThrowIfCancellationRequested();

            try {
                RunIsolatedAnalyzer(analyzer, record, recordType, dropbox, reportParameters);
                RunContextualRecordAnalyzer(analyzer, record, recordType, loadOrder, dropbox, reportParameters, provideCaches);
            } catch (OperationCanceledException) {
                throw;
            } catch (Exception ex) {
                logger.Here().Warning(ex, "Analyzer {Analyzer} failed on record {Record}", analyzer.Id, record.FormKey);
            }
        }
    }

    private static void RunIsolatedAnalyzer(
        IAnalyzer analyzer,
        IMajorRecordGetter record,
        Type recordType,
        CollectingDropbox dropbox,
        ReportContextParameters reportParameters) {
        var analyzerInterface = analyzer.GetType().GetInterfaces()
            .Find(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IIsolatedRecordAnalyzer<>));
        if (analyzerInterface is null) return;

        var targetRecordType = analyzerInterface.GetGenericArguments()[0];
        if (!targetRecordType.IsAssignableFrom(recordType)) return;

        var paramsType = typeof(IsolatedRecordAnalyzerParams<>).MakeGenericType(targetRecordType);
        var paramsInstance = Activator.CreateInstance(paramsType, record.FormKey.ModKey, record, reportParameters, dropbox)!;
        analyzerInterface.GetMethod("AnalyzeRecord")!.Invoke(analyzer, [paramsInstance]);
    }

    private static void RunContextualRecordAnalyzer(
        IAnalyzer analyzer,
        IMajorRecordGetter record,
        Type recordType,
        ILoadOrderGetter loadOrder,
        CollectingDropbox dropbox,
        ReportContextParameters reportParameters,
        IProvideCaches provideCaches) {
        var analyzerInterface = analyzer.GetType().GetInterfaces()
            .Find(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IContextualRecordAnalyzer<>));
        if (analyzerInterface is null) return;

        var targetRecordType = analyzerInterface.GetGenericArguments()[0];
        if (!targetRecordType.IsAssignableFrom(recordType)) return;

        var paramsType = typeof(ContextualRecordAnalyzerParams<>).MakeGenericType(targetRecordType);
        var paramsInstance = Activator.CreateInstance(
            paramsType,
            reportParameters.LinkCache,
            loadOrder,
            record.FormKey.ModKey,
            record,
            dropbox,
            provideCaches)!;
        analyzerInterface.GetMethod("AnalyzeRecord")!.Invoke(analyzer, [paramsInstance]);
    }

    private sealed class CollectingDropbox(ChannelWriter<AnalyzerResult> writer) : IReportDropbox {
        public void Dropoff(ReportContextParameters parameters, ModKey mod, IFormLinkIdentifier record, Topic topic) {
            writer.TryWrite(new AnalyzerResult {
                Topic = topic,
                Record = record,
                ModKey = mod,
            });
        }

        public void Dropoff(ReportContextParameters parameters, Topic topic) {
            writer.TryWrite(new AnalyzerResult {
                Topic = topic,
                Record = null,
                ModKey = null,
            });
        }
    }
}
