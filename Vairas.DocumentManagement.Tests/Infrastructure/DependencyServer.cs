namespace Vairas.DocumentManagement.Tests.Infrastructure;

/// <summary>
/// Stands in for the four neighbour services at the HTTP level: Authentication, User Management, School Management
/// and Learning Tracking. It runs in memory and is the transport of the outgoing HTTP client of the service under
/// test, so the real clients, the workload token provider and the actor factory run in every API test.
/// Each neighbour answers only on its own host name: a client that calls the wrong service gets 404.
/// Tests change the answers only between requests.
/// </summary>
public sealed class DependencyServer(TimeProvider clock) : IAsyncDisposable
{
    public const string AuthenticationUrl = "https://authentication.test";
    public const string UserManagementUrl = "https://user-management.test";
    public const string SchoolManagementUrl = "https://school-management.test";
    public const string LearningTrackingUrl = "https://learning-tracking.test";
    public const string ClientId = "document-management";
    public const string ClientSecret = "synthetic-test-credential";
    private const string WorkloadToken = "synthetic-workload-token";
    private const string SigningKeyId = "document-integration-test";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly RSA rsa = RSA.Create(2048);
    private readonly Lock state = new();
    private WebApplication? app;

    /// <summary>User Management: the identity of a user token and the user profile that belongs to it.</summary>
    public Dictionary<Guid, Guid> Users { get; } = [];

    /// <summary>User Management: when false, every user is deactivated.</summary>
    public bool UsersActive { get; set; } = true;

    /// <summary>When false, every internal route of every neighbour answers 503.</summary>
    public bool Available { get; set; } = true;

    /// <summary>School Management: the student of every enrollment. The student's user has the same identifier.</summary>
    public Guid Student { get; private set; }

    /// <summary>School Management: the caller is an administrator of the school.</summary>
    public bool Administrator { get; set; } = true;

    /// <summary>School Management: the caller is the student of the enrollment.</summary>
    public bool Self { get; set; }

    /// <summary>School Management: the caller is the teacher assigned to the enrollment.</summary>
    public bool AssignedTeacher { get; set; }

    public string EnrollmentStatus { get; set; } = "Active";

    public long SchoolRevision { get; set; } = 1;

    /// <summary>Learning Tracking: the current revision of the training evidence of every enrollment.</summary>
    public long DependencyRevision { get; set; } = 1;

    /// <summary>Learning Tracking: the evidence snapshot returned for every snapshot version.</summary>
    public EvidencePayload Evidence { get; set; } = null!;

    /// <summary>Learning Tracking: when false, a decision about a current revision is "Rejected".</summary>
    public bool EvidenceReady { get; set; } = true;

    /// <summary>
    /// Learning Tracking: the next decision is stored, but the caller gets a gateway timeout instead of the answer.
    /// The flag turns itself off after one request.
    /// </summary>
    public bool LosesNextDecisionAnswer { get; set; }

    /// <summary>Learning Tracking: the stored decision of every operation that asked for one.</summary>
    public Dictionary<Guid, LearningDecision> Decisions { get; } = [];

    public async Task StartAsync()
    {
        // An empty builder reads no configuration files, so the settings of the service under test in the output
        // folder (allowed hosts, for one) do not apply to this server.
        var builder = WebApplication.CreateEmptyBuilder(new());
        builder.WebHost.UseTestServer();
        builder.Services.AddRoutingCore();
        app = builder.Build();
        app.Use(RequireWorkloadTokenAsync);
        app.Use(RefuseWhenUnavailableAsync);
        MapAuthentication(app);
        MapUserManagement(app);
        MapSchoolManagement(app);
        MapLearningTracking(app);
        await app.StartAsync();
    }

    /// <summary>A transport that delivers requests to this server without a network.</summary>
    public HttpMessageHandler CreateHandler()
    {
        return app!.GetTestServer().CreateHandler();
    }

    /// <summary>
    /// Puts every answer back to its default, forgets the stored decisions and prepares a ready journal snapshot of
    /// the given enrollment.
    /// </summary>
    public void Reset(Guid school, Guid enrollment)
    {
        lock (state)
        {
            Users.Clear();
            UsersActive = true;
            Available = true;
            Student = Guid.NewGuid();
            Administrator = true;
            Self = false;
            AssignedTeacher = false;
            EnrollmentStatus = "Active";
            SchoolRevision = 1;
            DependencyRevision = 1;
            EvidenceReady = true;
            LosesNextDecisionAnswer = false;
            Decisions.Clear();
            var snapshot = Guid.NewGuid();
            Evidence = new(
                school,
                enrollment,
                snapshot,
                "PracticalJournal",
                1,
                1,
                "Ready",
                true,
                true,
                DocumentRules.SourceVersion(snapshot, 1),
                "fixture-v1",
                clock.GetUtcNow(),
                [],
                []
            );
        }
    }

    /// <summary>
    /// Signs a token as Authentication would. The service under test reads the public key from this server; a
    /// token signed with <paramref name="signingKey"/> is one of a foreign issuer.
    /// </summary>
    public string Token(string subject, string audience, DateTimeOffset? expires = null, RSA? signingKey = null)
    {
        var claims = new[] { new Claim("sub", subject), new Claim("sid", Guid.NewGuid().ToString("D")) };
        // The token has to be valid for the real clock and for the clock of the test, which may be ahead of it.
        var validTo = expires ?? DateTimeOffset.UtcNow.AddMinutes(30);
        var token = new JwtSecurityToken(
            AuthenticationUrl,
            audience,
            claims,
            validTo.UtcDateTime.AddMinutes(-40),
            validTo.UtcDateTime,
            new SigningCredentials(
                new RsaSecurityKey(signingKey ?? rsa) { KeyId = SigningKeyId },
                SecurityAlgorithms.RsaSha256
            )
        );
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public async ValueTask DisposeAsync()
    {
        if (app is not null)
        {
            await app.DisposeAsync();
        }

        rsa.Dispose();
    }

    private static string Host(string url)
    {
        return new Uri(url).Host;
    }

    /// <summary>Internal routes of every neighbour accept only the workload token this server issued.</summary>
    private static Task RequireWorkloadTokenAsync(HttpContext http, RequestDelegate next)
    {
        if (
            http.Request.Path.StartsWithSegments("/internal")
            && http.Request.Headers.Authorization != "Bearer " + WorkloadToken
        )
        {
            http.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        return next(http);
    }

    private Task RefuseWhenUnavailableAsync(HttpContext http, RequestDelegate next)
    {
        if (!Available && http.Request.Path.StartsWithSegments("/internal"))
        {
            http.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return Task.CompletedTask;
        }

        return next(http);
    }

    private void MapAuthentication(WebApplication app)
    {
        var authentication = app.MapGroup("").RequireHost(Host(AuthenticationUrl));
        authentication.MapGet("/.well-known/openid-configuration", DescribeIssuer);
        authentication.MapGet("/jwks", PublishSigningKey);
        // The cast keeps the answer: without it the method would be taken for a plain request delegate.
        authentication.MapPost("/connect/token", (Delegate)IssueWorkloadTokenAsync);
        authentication.MapPost("/internal/v1/sessions/validate", ValidateSession);
    }

    private void MapUserManagement(WebApplication app)
    {
        var userManagement = app.MapGroup("").RequireHost(Host(UserManagementUrl));
        userManagement.MapGet("/api/v1/users/me", ReadSelfProfile);
        userManagement.MapGet("/internal/v1/users/{userId:guid}/status", ReadUserStatus);
        userManagement.MapGet("/internal/v1/users/{userId:guid}/document-profile", ReadDocumentProfile);
        userManagement.MapGet("/internal/v1/profiles/student/{studentId:guid}", ReadStudentBinding);
    }

    private void MapSchoolManagement(WebApplication app)
    {
        var schoolManagement = app.MapGroup("").RequireHost(Host(SchoolManagementUrl));
        schoolManagement.MapPost("/internal/v1/documents/authority", ReadDocumentAuthority);
    }

    private void MapLearningTracking(WebApplication app)
    {
        var learning = app.MapGroup("/internal/v1/documents").RequireHost(Host(LearningTrackingUrl));
        learning.MapGet("/evidence/{snapshotId:guid}", ReadEvidence);
        learning.MapPost("/decisions/{operationId:guid}", (Delegate)DecideAsync);
        learning.MapGet("/decisions/{operationId:guid}", FindDecision);
        learning.MapGet("/enrollments/{enrollmentId:guid}/revision", ReadDependencyRevision);
    }

    private static IResult DescribeIssuer()
    {
        return Results.Json(
            new
            {
                issuer = AuthenticationUrl,
                jwks_uri = AuthenticationUrl + "/jwks",
                authorization_endpoint = AuthenticationUrl + "/authorize",
                token_endpoint = AuthenticationUrl + "/connect/token",
            }
        );
    }

    private IResult PublishSigningKey()
    {
        var key = JsonWebKeyConverter.ConvertFromRSASecurityKey(
            new RsaSecurityKey(rsa.ExportParameters(false)) { KeyId = SigningKeyId }
        );
        return Results.Json(
            new
            {
                keys = new[]
                {
                    new
                    {
                        kty = key.Kty,
                        kid = key.Kid,
                        n = key.N,
                        e = key.E,
                        alg = "RS256",
                        use = "sig",
                    },
                },
            }
        );
    }

    private static async Task<IResult> IssueWorkloadTokenAsync(HttpContext http)
    {
        var form = await http.Request.ReadFormAsync();
        if (
            form["grant_type"] != "client_credentials"
            || form["client_id"] != ClientId
            || form["client_secret"] != ClientSecret
        )
        {
            return Results.Unauthorized();
        }

        return Results.Json(
            new
            {
                access_token = WorkloadToken,
                token_type = "Bearer",
                expires_in = 3600,
            }
        );
    }

    private IResult ValidateSession(JsonElement request)
    {
        return Results.Json(
            new
            {
                active = true,
                identityId = request.GetProperty("identityId").GetGuid(),
                sessionId = request.GetProperty("sessionId").GetGuid(),
                validUntil = clock.GetUtcNow().AddMinutes(5),
            }
        );
    }

    /// <summary>
    /// The only route that is called with the token of the user. The service under test has already checked its
    /// signature, so this server only reads who the user is.
    /// </summary>
    private IResult ReadSelfProfile(HttpContext http)
    {
        var authorization = http.Request.Headers.Authorization.ToString();
        var tokens = new JwtSecurityTokenHandler();
        if (!authorization.StartsWith("Bearer ", StringComparison.Ordinal) || !tokens.CanReadToken(authorization[7..]))
        {
            return Results.Unauthorized();
        }

        lock (state)
        {
            if (
                !Guid.TryParse(tokens.ReadJwtToken(authorization[7..]).Subject, out var identityId)
                || !Users.TryGetValue(identityId, out var userId)
            )
            {
                return Results.NotFound();
            }

            return Results.Json(
                new
                {
                    userId,
                    status = UsersActive ? "Active" : "Inactive",
                    studentId = (Guid?)null,
                    teacherId = (Guid?)null,
                }
            );
        }
    }

    private IResult ReadUserStatus(Guid userId)
    {
        lock (state)
        {
            return Results.Json(new { userId, active = UsersActive });
        }
    }

    /// <summary>The name of a user: the student of the enrollment is the learner, everybody else an administrator.</summary>
    private IResult ReadDocumentProfile(Guid userId)
    {
        lock (state)
        {
            return Results.Json(
                new
                {
                    userId,
                    firstName = "Synthetic",
                    lastName = userId == Student ? "Learner" : "Administrator",
                    revision = 1,
                }
            );
        }
    }

    private static IResult ReadStudentBinding(Guid studentId)
    {
        return Results.Json(
            new
            {
                profileId = studentId,
                userId = studentId,
                active = true,
            }
        );
    }

    /// <summary>Repeats the question in the answer, as School Management does.</summary>
    private IResult ReadDocumentAuthority(JsonElement request)
    {
        var enrollmentId = OptionalGuid(request, "enrollmentId");
        lock (state)
        {
            return Results.Json(
                new
                {
                    schoolId = request.GetProperty("schoolId").GetGuid(),
                    actorUserId = request.GetProperty("actorUserId").GetGuid(),
                    enrollmentId,
                    studentId = enrollmentId.HasValue ? Student : (Guid?)null,
                    schoolName = "Synthetic School",
                    category = "B",
                    enrollmentStatus = EnrollmentStatus,
                    schoolRevision = SchoolRevision,
                    enrollmentRevision = 1,
                    administrator = Administrator,
                    self = Self,
                    assignedTeacher = AssignedTeacher,
                    validUntil = clock.GetUtcNow().AddSeconds(30),
                }
            );
        }
    }

    private IResult ReadEvidence(Guid snapshotId)
    {
        lock (state)
        {
            return Results.Json(Evidence, Json);
        }
    }

    /// <summary>
    /// Stores one decision for an operation and repeats it for the same request. The evidence is accepted when it is
    /// ready and the caller expects the current revision.
    /// </summary>
    private async Task<IResult> DecideAsync(Guid operationId, HttpContext http)
    {
        using var reader = new StreamReader(http.Request.Body);
        var body = await reader.ReadToEndAsync();
        using var request = JsonDocument.Parse(body);
        lock (state)
        {
            if (!Decisions.TryGetValue(operationId, out var decision))
            {
                var accepted =
                    EvidenceReady
                    && request.RootElement.GetProperty("expectedDependencyRevision").GetInt64() == DependencyRevision;
                decision = new(body, accepted ? "Accepted" : "Rejected", DependencyRevision, clock.GetUtcNow());
                Decisions.Add(operationId, decision);
            }
            else if (decision.Request != body)
            {
                return Results.Conflict();
            }

            if (LosesNextDecisionAnswer)
            {
                LosesNextDecisionAnswer = false;
                return Results.StatusCode(StatusCodes.Status504GatewayTimeout);
            }

            return DecisionAnswer(operationId, decision);
        }
    }

    private IResult FindDecision(Guid operationId)
    {
        lock (state)
        {
            return Decisions.TryGetValue(operationId, out var decision)
                ? DecisionAnswer(operationId, decision)
                : Results.NotFound();
        }
    }

    private IResult ReadDependencyRevision(Guid enrollmentId)
    {
        lock (state)
        {
            return Results.Json(new { dependencyRevision = DependencyRevision });
        }
    }

    private static IResult DecisionAnswer(Guid operationId, LearningDecision decision)
    {
        return Results.Json(
            new
            {
                operationId,
                status = decision.Status,
                evaluatedRevision = decision.EvaluatedRevision,
                decidedAt = decision.DecidedAt,
                reason = "Owner decision fixture.",
            }
        );
    }

    private static Guid? OptionalGuid(JsonElement body, string name)
    {
        return body.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetGuid()
            : null;
    }
}
