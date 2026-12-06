using System.Diagnostics;
namespace CreationEditor.Services.Integrations;

public sealed record ProcessRunnerResult(
    int ExitCode,
    string Output,
    string Error);

public static class ProcessRunner {
    public static async Task<ProcessRunnerResult> RunProcessAsync(
        string executablePath,
        string arguments,
        CancellationToken cancellationToken,
        string? workingDirectory = null) {
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo {
            FileName = executablePath,
            Arguments = arguments,
            WorkingDirectory = workingDirectory ?? string.Empty,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        try {
            process.Start();

            var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);

            await process.WaitForExitAsync(cancellationToken);

            var output = await outputTask;
            var error = await errorTask;

            return new ProcessRunnerResult(
                process.ExitCode,
                output,
                error);
        } catch (Exception e) {
            return new ProcessRunnerResult(
                -1,
                string.Empty,
                $"Failed to run process {executablePath} with arguments {arguments}: {e.Message}");
        }
    }
}
