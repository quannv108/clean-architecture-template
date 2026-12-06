using Application.Abstractions.Messaging;
using Application.KnowledgeArticles;
using SharedKernel;
using Web.Api.Extensions;
using Web.Api.Infrastructure;

namespace Web.Api.Endpoints.KnowledgeArticles;

internal sealed class GetKnowledgeArticles : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/knowledge-articles", HandleAsync)
            .WithName(nameof(GetKnowledgeArticles))
            .WithDescription("Search published customer-facing knowledge articles managed in the CMS")
            .Produces<GetKnowledgeArticlesResponse>()
            .ProducesProblem(StatusCodes.Status500InternalServerError)
            .WithTags(Tags.KnowledgeArticles)
            .AddOpenApiOperationTransformer((operation, context, ct) =>
            {
                operation.Summary = "Search knowledge articles";
                operation.Description =
                    "Search published knowledge articles by text (title, summary, keywords, body) and category slug. " +
                    "Returns summaries; fetch one by slug for the Markdown body.";
                return Task.CompletedTask;
            });
    }

    private static async Task<IResult> HandleAsync(
        string? search,
        string? category,
        int? take,
        IQueryHandler<GetKnowledgeArticlesQuery, GetKnowledgeArticlesResponse> queryHandler,
        CancellationToken cancellationToken)
    {
        var query = new GetKnowledgeArticlesQuery
        {
            Search = search,
            Category = category,
            Take = take is null or <= 0 ? 20 : Math.Min(take.Value, 100) // Default 20, max 100
        };

        Result<GetKnowledgeArticlesResponse> result = await queryHandler.Handle(query, cancellationToken);

        return result.Match(Results.Ok, CustomResults.Problem);
    }
}
