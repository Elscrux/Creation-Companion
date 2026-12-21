using Mutagen.Bethesda.Analyzers.Reporting.Handlers;
using Mutagen.Bethesda.Plugins.Records;
namespace CreationEditor.Services.Analyzer;

public interface IRecordAnalyzerRunner {
    /// <summary>
    /// Run all record analyzers that support the given record type on the given record state.
    /// The record does not need to be saved in the mod, it can be a local edited state.
    /// </summary>
    /// <param name="record">Record state to analyze</param>
    /// <param name="cancellationToken">Cancellation of the analysis</param>
    /// <returns>Analyzer results for the record</returns>
    IAsyncEnumerable<AnalyzerResult> AnalyzeRecord(IMajorRecordGetter record, CancellationToken cancellationToken = default);
}
