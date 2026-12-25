namespace Vairas.DocumentManagement.Tests.Infrastructure;

/// <summary>
/// Everything an integration test talks to: the database, the neighbour services, the file storage, the malware
/// scanner, the renderer, the clock and the service under test itself.
/// </summary>
public sealed class TestEnvironment : IAsyncDisposable
{
    private readonly Lock clockGate = new();
    private DateTimeOffset now;

    public TestEnvironment()
    {
        Clock.Setup(x => x.GetUtcNow()).Returns(ReadClock);
        Dependencies = new(Clock.Object);
    }

    public TestDatabase Database { get; } = new();

    public DependencyServer Dependencies { get; }

    public ServerLog ServerLog { get; } = new();

    /// <summary>
    /// The clock of the service under test and of the neighbour services. Every test starts a minute before the
    /// real time; a test moves it forward with <see cref="Advance"/>.
    /// </summary>
    public Mock<TimeProvider> Clock { get; } = new() { CallBase = true };

    /// <summary>The private file storage. It is not a neighbour service with an HTTP API, so it is a mock.</summary>
    public Mock<IFileStorage> Files { get; } = new();

    /// <summary>What the file storage holds, by storage key. A test changes the bytes to imitate corruption.</summary>
    public ConcurrentDictionary<string, byte[]> StoredFiles { get; } = new();

    /// <summary>The malware scanner: a socket protocol, not HTTP, so it is a mock.</summary>
    public Mock<IFileScanner> Scanner { get; } = new();

    /// <summary>The verdict of the scanner for every file from now on.</summary>
    public string ScanStatus { get; set; } = "Clean";

    /// <summary>The renderer starts an external program, so it is a mock.</summary>
    public Mock<IDocumentRenderer> Renderer { get; } = new();

    /// <summary>When set, the renderer does not answer in time.</summary>
    public bool RendererFails { get; set; }

    public TestApiFactory Factory { get; private set; } = null!;

    public HttpClient Client { get; private set; } = null!;

    public Guid School { get; private set; }

    public Guid Enrollment { get; private set; }

    /// <summary>The subject of the user token. User Management knows this identity as <see cref="Administrator"/>.</summary>
    public Guid Identity { get; private set; }

    /// <summary>The user profile of the school administrator who sends the requests.</summary>
    public Guid Administrator { get; private set; }

    public DateTimeOffset Now
    {
        get { return now; }
    }

    /// <summary>
    /// How far the clock moves every time somebody reads it. Zero by default: the time stands still during a
    /// request. A test sets it to imitate a request that takes long.
    /// </summary>
    public TimeSpan TimePerClockReading { get; set; }

    public async Task StartAsync()
    {
        await Database.StartAsync();
        await Dependencies.StartAsync();
        Factory = new(Database, Dependencies, ServerLog, Clock.Object, Files.Object, Scanner.Object, Renderer.Object);
        Client = Factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri(TestApiFactory.PublicOrigin),
                AllowAutoRedirect = false,
            }
        );
    }

    /// <summary>
    /// Prepares the next test: empty tables, an empty file storage, a scanner that finds nothing, a working
    /// renderer, neighbours that agree to everything and a new school with a new administrator and enrollment.
    /// </summary>
    public async Task ResetAsync()
    {
        await Database.ClearAsync();
        // Whole seconds, so a time reads the same after a round trip through JSON and the database. A minute
        // back, because the database decides with its own clock which jobs are due, and the clock of a container
        // can be a few seconds behind this machine.
        now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds()).AddMinutes(-1);
        TimePerClockReading = TimeSpan.Zero;
        School = Guid.NewGuid();
        Enrollment = Guid.NewGuid();
        Identity = Guid.NewGuid();
        Administrator = Guid.NewGuid();
        Dependencies.Reset(School, Enrollment);
        Dependencies.Users[Identity] = Administrator;
        StoredFiles.Clear();
        ScanStatus = "Clean";
        RendererFails = false;
        FilesKeepWhatTheyAreGiven();
        ScannerAnswersWithScanStatus();
        RendererProducesFixedOutput();
        ServerLog.TakeAll();
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token());
    }

    public void Advance(TimeSpan time)
    {
        now += time;
    }

    /// <summary>A token of the administrator, or of another user when <paramref name="identity"/> is given.</summary>
    public string Token(
        Guid? identity = null,
        string audience = "vairas-document-management",
        DateTimeOffset? expires = null,
        RSA? signingKey = null
    )
    {
        return Dependencies.Token((identity ?? Identity).ToString("D"), audience, expires, signingKey);
    }

    /// <summary>A token of a second user of the same school, known to User Management.</summary>
    public string TokenOfAnotherUser()
    {
        var identity = Guid.NewGuid();
        Dependencies.Users[identity] = Guid.NewGuid();
        return Token(identity);
    }

    public async ValueTask DisposeAsync()
    {
        Client?.Dispose();
        if (Factory is not null)
        {
            await Factory.DisposeAsync();
        }

        await Dependencies.DisposeAsync();
        await Database.DisposeAsync();
    }

    private DateTimeOffset ReadClock()
    {
        lock (clockGate)
        {
            now += TimePerClockReading;
            return now;
        }
    }

    private void FilesKeepWhatTheyAreGiven()
    {
        Files.Reset();
        Files
            .Setup(x =>
                x.PutAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .Returns<string, byte[], string, CancellationToken>(
                (key, bytes, _, _) =>
                {
                    // Like the real storage, a key is written once and never overwritten.
                    if (!StoredFiles.TryAdd(key, bytes.ToArray()))
                    {
                        throw new InvalidOperationException("The storage key is already in use.");
                    }

                    return Task.CompletedTask;
                }
            );
        Files
            .Setup(x => x.GetAsync(It.IsAny<string>(), It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .Returns<string, long, CancellationToken>((key, _, _) => Task.FromResult(StoredFiles[key].ToArray()));
    }

    private void ScannerAnswersWithScanStatus()
    {
        Scanner.Reset();
        Scanner
            .Setup(x => x.ScanAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .Returns(() => Task.FromResult(Enum.Parse<ScanStatus>(ScanStatus)));
    }

    private void RendererProducesFixedOutput()
    {
        Renderer.Reset();
        Renderer
            .Setup(x => x.ValidateTemplate(It.IsAny<byte[]>(), It.IsAny<DocumentKind?>()))
            .Callback<byte[], DocumentKind?>(
                (docx, _) =>
                {
                    if (docx.Length == 0)
                    {
                        throw new BadRequestException();
                    }
                }
            );
        Renderer
            .Setup(x => x.RenderAsync(It.IsAny<byte[]>(), It.IsAny<RenderBasis>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
                RendererFails
                    ? Task.FromException<RenderOutput>(new ServiceUnavailableException(ErrorMessages.RendererTimeout))
                    : Task.FromResult(
                        new RenderOutput("DOCX fixture"u8.ToArray(), "%PDF-1.7 fixture"u8.ToArray(), "test-renderer")
                    )
            );
    }
}
