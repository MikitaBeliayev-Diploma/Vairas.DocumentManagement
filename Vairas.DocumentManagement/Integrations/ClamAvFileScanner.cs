namespace Vairas.DocumentManagement.Integrations;

/// <summary>Sends a file to the ClamAV daemon over its INSTREAM protocol and reads the verdict.</summary>
public sealed class ClamAvFileScanner(ScannerOptions options) : IFileScanner
{
    private const int ChunkBytes = 65536;
    private const int LongestReplyBytes = 4096;
    private const string CleanReply = "stream: OK";
    private const string InfectedReplySuffix = " FOUND";

    /// <summary>
    /// A file is <see cref="ScanStatus.Clean"/> or <see cref="ScanStatus.Rejected"/> only on a clear verdict of the
    /// scanner. Any other reply, a timeout or a lost connection leaves it <see cref="ScanStatus.Pending"/>, and the
    /// scan is tried again later.
    /// </summary>
    public async Task<ScanStatus> ScanAsync(byte[] bytes, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(options.Host, options.Port, timeout.Token);
            await using var stream = client.GetStream();
            await stream.WriteAsync("zINSTREAM\0"u8.ToArray(), timeout.Token);
            // Each chunk is preceded by its length; a zero length ends the file.
            var size = new byte[4];
            for (var offset = 0; offset < bytes.Length; offset += ChunkBytes)
            {
                var count = Math.Min(ChunkBytes, bytes.Length - offset);
                BinaryPrimitives.WriteInt32BigEndian(size, count);
                await stream.WriteAsync(size, timeout.Token);
                await stream.WriteAsync(bytes.AsMemory(offset, count), timeout.Token);
            }

            Array.Clear(size);
            await stream.WriteAsync(size, timeout.Token);
            var reply = await ReadReplyAsync(stream, timeout.Token);
            if (reply == CleanReply)
            {
                return ScanStatus.Clean;
            }

            return reply.EndsWith(InfectedReplySuffix, StringComparison.Ordinal)
                ? ScanStatus.Rejected
                : ScanStatus.Pending;
        }
        catch (Exception e)
            when (e is SocketException or IOException || e is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return ScanStatus.Pending;
        }
    }

    private static async Task<string> ReadReplyAsync(NetworkStream stream, CancellationToken ct)
    {
        using var reply = new MemoryStream();
        var buffer = new byte[1024];
        while (reply.Length < LongestReplyBytes)
        {
            var count = await stream.ReadAsync(buffer, ct);
            if (count == 0)
            {
                break;
            }

            reply.Write(buffer, 0, count);
            // The reply ends with a zero byte.
            if (buffer.AsSpan(0, count).Contains((byte)0))
            {
                break;
            }
        }

        return Encoding.UTF8.GetString(reply.ToArray()).TrimEnd('\0', '\r', '\n');
    }
}
