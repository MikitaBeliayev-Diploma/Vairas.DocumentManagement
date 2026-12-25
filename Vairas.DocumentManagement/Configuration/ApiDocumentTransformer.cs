namespace Vairas.DocumentManagement.Configuration;

public sealed class ApiDocumentTransformer : IOpenApiDocumentTransformer
{
    private const string UserSecurityScheme = "bearerAuth";
    private const string SchoolIdParameter = "schoolId";

    /// <summary>
    /// The order of the tags and of their paths in the document: the order in which a school works with its
    /// documents. A tag that is not listed here comes after them.
    /// </summary>
    private static readonly string[] TagOrder =
    [
        "DocumentTemplates",
        "DocumentFiles",
        "DocumentGeneration",
        "TrainingContracts",
        "TrainingDocuments",
        "DocumentDownloads",
    ];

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

        OrderByTag(document);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Without this the tags and the paths follow the order in which the controllers were found, which says
    /// nothing to a reader. Paths of one tag keep the order of the actions in their controller.
    /// </summary>
    private static void OrderByTag(OpenApiDocument document)
    {
        if (document.Tags is not null)
        {
            document.Tags = new SortedSet<OpenApiTag>(
                document.Tags,
                Comparer<OpenApiTag>.Create(
                    (left, right) => (Position(left.Name), left.Name).CompareTo((Position(right.Name), right.Name))
                )
            );
        }

        var paths = document.Paths.OrderBy(path => Position(FirstTag(path.Value))).ToList();
        document.Paths.Clear();
        foreach (var (route, item) in paths)
        {
            document.Paths.Add(route, item);
        }
    }

    private static string? FirstTag(IOpenApiPathItem path)
    {
        return path
            .Operations?.Values.SelectMany(operation => operation.Tags ?? Enumerable.Empty<OpenApiTagReference>())
            .FirstOrDefault()
            ?.Name;
    }

    private static int Position(string? tag)
    {
        var index = Array.IndexOf(TagOrder, tag);
        return index < 0 ? TagOrder.Length : index;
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
