using Application.Abstractions.Cms;
using Application.Abstractions.Messaging;
using Domain.KnowledgeArticles;
using SharedKernel;

namespace Application.KnowledgeArticles;

public sealed record GetKnowledgeArticleBySlugQuery(string Slug) : IQuery<KnowledgeArticleResponse>;

public sealed record KnowledgeArticleResponse(
    string Slug,
    string Title,
    string Summary,
    string Body,
    string? Keywords,
    string? CategorySlug,
    string? CategoryName,
    DateTimeOffset? UpdatedAt);

internal sealed class GetKnowledgeArticleBySlugQueryHandler(IContentProvider contentProvider)
    : IQueryHandler<GetKnowledgeArticleBySlugQuery, KnowledgeArticleResponse>
{
    public async Task<Result<KnowledgeArticleResponse>> Handle(
        GetKnowledgeArticleBySlugQuery query,
        CancellationToken cancellationToken)
    {
        var article = await contentProvider.GetKnowledgeArticleBySlugAsync(query.Slug, cancellationToken);
        if (article is null)
        {
            return Result.Failure<KnowledgeArticleResponse>(KnowledgeArticleErrors.NotFound(query.Slug));
        }

        return Result.Success(new KnowledgeArticleResponse(
            article.Slug,
            article.Title,
            article.Summary,
            article.Body,
            article.Keywords,
            article.CategorySlug,
            article.CategoryName,
            article.UpdatedAt));
    }
}
