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
            Is.EqualTo("IDEMPOTENCY_KEY_REQUIRED")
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
