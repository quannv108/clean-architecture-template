using Application.Abstractions.Cms;
using Application.Abstractions.Messaging;
using SharedKernel;

namespace Application.KnowledgeArticles;

public sealed record GetKnowledgeArticlesQuery : IQuery<GetKnowledgeArticlesResponse>
{
    public string? Search { get; init; }
    public string? Category { get; init; }
    public int Take { get; init; } = 20;
}

public sealed record GetKnowledgeArticlesResponse(List<KnowledgeArticleSummaryResponse> Articles);

public sealed record KnowledgeArticleSummaryResponse(
    string Slug,
    string Title,
    string Summary,
    string? CategorySlug,
    string? CategoryName,
    DateTimeOffset? UpdatedAt);

internal sealed class GetKnowledgeArticlesQueryHandler(IContentProvider contentProvider)
    : IQueryHandler<GetKnowledgeArticlesQuery, GetKnowledgeArticlesResponse>
{
    public async Task<Result<GetKnowledgeArticlesResponse>> Handle(
        GetKnowledgeArticlesQuery query,
        CancellationToken cancellationToken)
    {
        var articles = await contentProvider.SearchKnowledgeArticlesAsync(
            query.Search,
            query.Category,
            query.Take,
            cancellationToken);

        var response = new GetKnowledgeArticlesResponse(articles
            .Select(a => new KnowledgeArticleSummaryResponse(
                a.Slug, a.Title, a.Summary, a.CategorySlug, a.CategoryName, a.UpdatedAt))
            .ToList());

        return Result.Success(response);
    }
}
