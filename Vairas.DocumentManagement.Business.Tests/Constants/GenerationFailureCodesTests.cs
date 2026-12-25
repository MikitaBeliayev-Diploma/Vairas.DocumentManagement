namespace Vairas.DocumentManagement.Business.Tests.Constants;

/// <summary>The reason a job failed is chosen by the type of the exception, and only some failures may pass.</summary>
[TestFixture, Category("Unit")]
public sealed class GenerationFailureCodesTests
{
    private static readonly object[] Cases =
    [
        new object[] { new BadRequestException(), "VALIDATION_FAILED", false },
        new object[] { new UnauthorizedException(), "AUTHENTICATION_REQUIRED", false },
        new object[] { new ForbiddenException(), "ACCESS_DENIED", false },
        new object[] { new NotFoundException(), "NOT_FOUND", false },
        new object[] { new ConflictException(), "RESOURCE_CONFLICT", false },
        new object[] { new UnprocessableEntityException(), "BUSINESS_RULE_REJECTED", false },
        new object[] { new ServiceUnavailableException(), "DEPENDENCY_UNAVAILABLE", true },
        new object[] { new InvalidOperationException("unexpected"), "GENERATION_UNAVAILABLE", true },
        new object[] { new TimeoutException(), "GENERATION_UNAVAILABLE", true },
    ];

    [TestCaseSource(nameof(Cases))]
    public void A_failure_is_named_by_its_kind_and_retried_only_when_it_may_pass(
        Exception exception,
        string code,
        bool mayPass
    )
    {
        Assert.That(GenerationFailureCodes.From(exception), Is.EqualTo(code));
        Assert.That(GenerationFailureCodes.MayPass(exception), Is.EqualTo(mayPass));
    }
}
