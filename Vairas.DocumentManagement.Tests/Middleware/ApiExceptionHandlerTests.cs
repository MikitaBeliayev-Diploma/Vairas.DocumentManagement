namespace Vairas.DocumentManagement.Tests.Middleware;

/// <summary>How an exception becomes an HTTP problem response.</summary>
[TestFixture, Category("Unit")]
public sealed class ApiExceptionHandlerTests
{
    private static async Task<(int Status, string Body)> Handle(
        Exception exception,
        CancellationToken aborted = default
    )
    {
        var http = new DefaultHttpContext { RequestAborted = aborted };
        http.Response.Body = new MemoryStream();
        await new ApiExceptionHandler(NullLogger<ApiExceptionHandler>.Instance).TryHandleAsync(
            http,
            exception,
            default
        );
        http.Response.Body.Position = 0;
        return (http.Response.StatusCode, await new StreamReader(http.Response.Body).ReadToEndAsync());
    }

    [Test]
    public async Task Each_application_category_maps_to_its_http_status_with_the_existing_code()
    {
        (BusinessException Exception, int Status)[] items =
        [
            (new BadRequestException("VALIDATION_FAILED"), 400),
            (new UnauthorizedException("SESSION_INVALID"), 401),
            (new ForbiddenException("ACCESS_DENIED"), 403),
            (new NotFoundException("NOT_FOUND"), 404),
            (new ConflictException("REVISION_CONFLICT"), 409),
            (new UnprocessableEntityException("DOCUMENT_RULE"), 422),
            (new ServiceUnavailableException("DEPENDENCY_UNAVAILABLE"), 503),
        ];
        foreach (var item in items)
        {
            var (status, body) = await Handle(item.Exception);
            Assert.That(status, Is.EqualTo(item.Status));
            Assert.That(body, Does.Contain("\"code\":\"" + item.Exception.Code + "\""));
        }
    }

    [Test]
    public async Task Unexpected_failures_are_a_generic_500_without_internal_details()
    {
        var (status, body) = await Handle(
            new PersistenceFailureException(
                "23514",
                "synthetic_check",
                new InvalidOperationException("secret-connection-detail")
            )
        );
        Assert.That(status, Is.EqualTo(500));
        Assert.That(body, Does.Contain("INTERNAL_ERROR"));
        Assert.That(body, Does.Not.Contain("secret-connection-detail"));
        Assert.That(body, Does.Not.Contain("synthetic_check"));
        Assert.That(body, Does.Not.Contain("23514"));
    }

    [Test]
    public async Task A_canceled_request_is_not_reported_as_a_server_error()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var (status, body) = await Handle(new OperationCanceledException(), source.Token);
        Assert.That(body, Is.Empty);
        Assert.That(status, Is.Not.EqualTo(500));
    }
}
