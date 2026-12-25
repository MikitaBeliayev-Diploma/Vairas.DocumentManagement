namespace Vairas.DocumentManagement.Configuration;

public sealed class ApiDocumentTransformer : IOpenApiDocumentTransformer
{
    private const string UserSecurityScheme = "bearerAuth";
    private const string SchoolIdParameter = "schoolId";

    /// <summary>The statuses every operation may answer with a problem response, and what each means.</summary>
    private static readonly IReadOnlyDictionary<string, string> ProblemResponses = new Dictionary<string, string>
    {
        ["400"] = "Invalid input",
        ["401"] = "Authentication required",
        ["403"] = "Access denied",
        ["404"] = "Resource missing or concealed",
        ["409"] = "Revision or idempotency conflict",
        ["422"] = "Business rule rejected",
        ["429"] = "Rate limit exceeded",
        ["503"] = "Dependency unavailable; retry the same operation",
    };

    public Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken ct
    )
    {
        document.Info.Title = "Vairas Document Management";
        document.Info.Version = "1.0.0";
        document.Info.Description =
            "Versioned templates, immutable PDF/DOCX artifacts, human-reviewed publication and authenticated file delivery. Completion reports are internal handoff artifacts.";
        document.Components ??= new();
        document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
        {
            [UserSecurityScheme] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
            },
        };
        foreach (var path in document.Paths.Values)
        {
            foreach (var operation in (path.Operations ?? []).Values)
            {
                operation.Security =
                [
                    new() { [new OpenApiSecuritySchemeReference(UserSecurityScheme, document)] = [] },
                ];
                operation.Responses ??= new();
                foreach (var (status, description) in ProblemResponses)
                {
                    operation.Responses.TryAdd(status, CreateProblemResponse(description));
                }

                foreach (var parameter in operation.Parameters ?? [])
                {
                    if (parameter is not OpenApiParameter p)
                    {
                        continue;
                    }

                    if (p.Name == ApiConstants.IdempotencyKeyHeader)
                    {
                        p.Required = true;
                        p.Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" };
                    }

                    if (p.Name == SchoolIdParameter)
                    {
                        p.Required = true;
                    }
                }
            }
        }

        return Task.CompletedTask;
    }

    private static OpenApiResponse CreateProblemResponse(string description)
    {
        return new OpenApiResponse
        {
            Description = description,
            Content = new Dictionary<string, OpenApiMediaType>
            {
                [ApiConstants.ProblemContentType] = new()
                {
                    Schema = new OpenApiSchema
                    {
                        Type = JsonSchemaType.Object,
                        Required = new HashSet<string>
                        {
                            "title",
                            "status",
                            ApiConstants.ProblemCodeField,
                            ApiConstants.ProblemCorrelationIdField,
                        },
                        Properties = new Dictionary<string, IOpenApiSchema>
                        {
                            ["title"] = new OpenApiSchema { Type = JsonSchemaType.String },
                            ["status"] = new OpenApiSchema { Type = JsonSchemaType.Integer },
                            [ApiConstants.ProblemCodeField] = new OpenApiSchema { Type = JsonSchemaType.String },
                            [ApiConstants.ProblemCorrelationIdField] = new OpenApiSchema
                            {
                                Type = JsonSchemaType.String,
                            },
                        },
                    },
                },
            },
        };
    }
}
