namespace Vairas.DocumentManagement.Rendering;

/// <summary>Converts a DOCX document to PDF by running LibreOffice without a window.</summary>
public sealed class PdfConverter(DocumentOptions options, RendererOptions rendererOptions)
{
    private const string WorkDirectoryPrefix = "vairas-render-";
    private const string InputFileName = "document.docx";
    private const string OutputFileName = "document.pdf";
    private const string ProfileDirectoryName = "profile";

    public async Task<byte[]> ConvertAsync(byte[] docx, CancellationToken ct)
    {
        // Every conversion works in a directory of its own, which is removed afterwards whatever happens.
        var directory = Path.Combine(Path.GetTempPath(), WorkDirectoryPrefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var input = Path.Combine(directory, InputFileName);
            await File.WriteAllBytesAsync(input, docx, ct);
            using var process = Process.Start(CreateStartInfo(directory, input))
                ?? throw new ServiceUnavailableException(ErrorMessages.RendererUnavailable);
            await WaitForExitAsync(process, ct);
            var output = Path.Combine(directory, OutputFileName);
            if (
                process.ExitCode != 0
                || !File.Exists(output)
                || new FileInfo(output).Length > options.MaxExpandedDocxBytes
            )
            {
                throw new ServiceUnavailableException(ErrorMessages.PdfConversionFailed);
            }

            var pdf = await File.ReadAllBytesAsync(output, ct);
            if (!pdf.AsSpan().StartsWith("%PDF-"u8))
            {
                throw new ServiceUnavailableException(ErrorMessages.PdfOutputNotValid);
            }

            return pdf;
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            // The executable is missing or may not be started.
            throw new ServiceUnavailableException(ErrorMessages.RendererUnavailable, e);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    private ProcessStartInfo CreateStartInfo(string directory, string input)
    {
        var start = new ProcessStartInfo(rendererOptions.Executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            WorkingDirectory = directory,
        };
        // LibreOffice gets a profile of its own inside the work directory, so parallel conversions do not share one.
        var profile = new Uri(Path.Combine(directory, ProfileDirectoryName)).AbsoluteUri;
        string[] arguments =
        [
            "-env:UserInstallation=" + profile,
            "--headless",
            "--nologo",
            "--nodefault",
            "--norestore",
            "--convert-to",
            "pdf:writer_pdf_Export",
            "--outdir",
            directory,
            input,
        ];
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        return start;
    }

    /// <summary>Waits until the renderer ends, and stops it when it takes longer than the configured time.</summary>
    private async Task WaitForExitAsync(Process process, CancellationToken ct)
    {
        // Drain output without retaining private filenames or unbounded process output.
        var standardOutput = process.StandardOutput.BaseStream.CopyToAsync(Stream.Null, ct);
        var standardError = process.StandardError.BaseStream.CopyToAsync(Stream.Null, ct);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.RendererTimeoutSeconds));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
            await Task.WhenAll(standardOutput, standardError);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(true);
            }
            catch (InvalidOperationException)
            {
                // The process ended by itself in the meantime.
            }

            if (ct.IsCancellationRequested)
            {
                throw;
            }

            throw new ServiceUnavailableException(ErrorMessages.RendererTimeout);
        }
    }
}
