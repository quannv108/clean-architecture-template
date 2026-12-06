using Application.Abstractions.Messaging;
using Application.KnowledgeArticles;
using SharedKernel;
using Web.Api.Extensions;
using Web.Api.Infrastructure;

namespace Web.Api.Endpoints.KnowledgeArticles;

internal sealed class GetKnowledgeArticleBySlug : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/knowledge-articles/{slug}", HandleAsync)
            .WithName(nameof(GetKnowledgeArticleBySlug))
            .WithDescription("Get one published customer-facing knowledge article, with its Markdown body")
            .Produces<KnowledgeArticleResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError)
            .WithTags(Tags.KnowledgeArticles)
            .AddOpenApiOperationTransformer((operation, context, ct) =>
            {
                operation.Summary = "Get knowledge article by slug";
                operation.Description = "Get one published knowledge article, with its Markdown body";
                return Task.CompletedTask;
            });
    }

    private static async Task<IResult> HandleAsync(
        string slug,
        IQueryHandler<GetKnowledgeArticleBySlugQuery, KnowledgeArticleResponse> queryHandler,
        CancellationToken cancellationToken)
    {
        Result<KnowledgeArticleResponse> result =
            await queryHandler.Handle(new GetKnowledgeArticleBySlugQuery(slug), cancellationToken);

        return result.Match(Results.Ok, CustomResults.Problem);
    }
}
