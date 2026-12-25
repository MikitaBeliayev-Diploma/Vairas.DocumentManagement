namespace Vairas.DocumentManagement.Tests.Api;

/// <summary>What the service answers outside its business routes: health, the API description, tokens and errors.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class ServiceEndpointTests : IntegrationTestBase
{
    [Test]
    public async Task Health_and_openapi_are_served_and_ready_requires_the_restricted_runtime_role()
    {
        await Expect(HttpStatusCode.OK, SendAnonymous(HttpMethod.Get, "/health/live"));
        await Expect(HttpStatusCode.OK, SendAnonymous(HttpMethod.Get, "/health/ready"));

        using var openapi = JsonDocument.Parse(await ReadText(SendAnonymous(HttpMethod.Get, "/openapi/v1.json")));
        var paths = openapi.RootElement.GetProperty("paths");
        Assert.That(paths.TryGetProperty("/api/v1/schools/{schoolId}/document-templates", out _), Is.True);
        Assert.That(paths.EnumerateObject().Count(), Is.GreaterThanOrEqualTo(20));
    }

    [Test]
    public async Task The_api_description_lists_tags_and_paths_in_the_order_a_school_works_with_documents()
    {
        using var openapi = JsonDocument.Parse(await ReadText(SendAnonymous(HttpMethod.Get, "/openapi/v1.json")));

        var tags = openapi
            .RootElement.GetProperty("tags")
            .EnumerateArray()
            .Select(tag => tag.GetProperty("name").GetString());
        var pathTags = openapi
            .RootElement.GetProperty("paths")
            .EnumerateObject()
            .Select(path => path.Value.EnumerateObject().First().Value.GetProperty("tags")[0].GetString())
            .ToList();

        string[] expected =
        [
            "DocumentTemplates",
            "DocumentFiles",
            "DocumentGeneration",
            "TrainingContracts",
            "TrainingDocuments",
            "DocumentDownloads",
        ];
        Assert.That(tags, Is.EqualTo(expected));
        Assert.That(pathTags.Distinct(), Is.EqualTo(expected), "Paths of one tag stand together, in the same order.");
    }

    // Development hosts validate the container when it is built: every registered service must be constructible
    // and no singleton may hold a scoped service. The test host does not do this by default.
    [Test]
    public async Task The_service_container_passes_build_and_scope_validation()
    {
        await using var factory = Env.Factory.WithWebHostBuilder(builder =>
            builder.UseDefaultServiceProvider(options =>
            {
                options.ValidateOnBuild = true;
                options.ValidateScopes = true;
            })
        );
        using var client = factory.CreateClient(new() { BaseAddress = new Uri(TestApiFactory.PublicOrigin) });

        using var response = await client.GetAsync("/health/ready");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    // The service refuses to start without a connection string instead of failing at the first query.
    [TestCase("")]
    [TestCase("   ")]
    public void A_blank_connection_string_stops_the_service_at_startup(string connection)
    {
        using var factory = Env.Factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:" + ConfigurationConstants.ConnectionStringName, connection)
        );

        var error = Assert.Catch(() => factory.CreateClient());

        Assert.That(error!.ToString(), Does.Contain("is not configured"));
    }

    // The workers look for work with a connection of their own, so a service that runs them needs it as well.
    [TestCase("")]
    [TestCase("   ")]
    public void A_blank_delivery_connection_string_stops_a_service_that_runs_the_workers(string connection)
    {
        using var factory = Env.Factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Documents:WorkersEnabled", "true");
            builder.UseSetting("ConnectionStrings:" + ConfigurationConstants.DeliveryConnectionStringName, connection);
        });

        var error = Assert.Catch(() => factory.CreateClient());

        Assert.That(error!.ToString(), Does.Contain("is not configured; the workers need it"));
    }

    [Test]
    public async Task Missing_invalid_expired_foreign_audience_and_foreign_key_tokens_are_denied_with_a_problem()
    {
        using (var anonymous = await SendAnonymous(HttpMethod.Get, Templates))
        {
            Assert.That(anonymous.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            using var problem = JsonDocument.Parse(await anonymous.Content.ReadAsStringAsync());
            Assert.That(problem.RootElement.GetProperty("code").GetString(), Is.EqualTo("AUTHENTICATION_REQUIRED"));
            Assert.That(anonymous.Headers.WwwAuthenticate.Single().Scheme, Is.EqualTo("Bearer"));
        }

        using var foreignKey = RSA.Create(2048);
        foreach (
            var token in new[]
            {
                "not-a-jwt",
                Env.Token(expires: DateTimeOffset.UtcNow.AddMinutes(-10)),
                Env.Token(audience: "another-service"),
                Env.Token(signingKey: foreignKey),
            }
        )
        {
            await Expect(HttpStatusCode.Unauthorized, Send(HttpMethod.Get, Templates, token: token));
        }

        // Document Management exposes no workload-only routes: an internal path is simply unknown, never served
        // to a user token.
        await Expect(HttpStatusCode.NotFound, Send(HttpMethod.Get, "/internal/v1/anything"));
    }

    [Test]
    public async Task Validation_and_routing_failures_are_safe_problem_responses()
    {
        Assert.That(
            await ProblemCode(
                HttpStatusCode.BadRequest,
                Send(HttpMethod.Post, Templates, new { kind = "PracticalJournal", name = "x" })
            ),
            Is.EqualTo("VALIDATION_FAILED")
        );
        await Expect(
            HttpStatusCode.BadRequest,
            Command(
                HttpMethod.Post,
                Templates,
                new
                {
                    kind = "PracticalJournal",
                    name = "x",
                    extra = 1,
                }
            )
        );
        await Expect(HttpStatusCode.BadRequest, CreateTemplate("Passport", "x"));
        await Expect(HttpStatusCode.NotFound, Send(HttpMethod.Get, $"{Templates}/{Guid.NewGuid()}"));

        using (var unknownRoute = await Send(HttpMethod.Get, "/api/v1/nothing"))
        {
            Assert.That(unknownRoute.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            using var problem = JsonDocument.Parse(await unknownRoute.Content.ReadAsStringAsync());
            Assert.That(problem.RootElement.GetProperty("code").GetString(), Is.EqualTo("HTTP_ERROR"));
            Assert.That(unknownRoute.Headers.GetValues("X-Correlation-ID").FirstOrDefault(), Is.Not.Null);
        }

        await Expect(HttpStatusCode.NotFound, Send(HttpMethod.Get, $"/api/v1/documents/not-a-guid/history{Scope}"));
    }
}
