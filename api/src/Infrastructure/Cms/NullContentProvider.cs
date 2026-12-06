using Application.Abstractions.Cms;

namespace Infrastructure.Cms;

/// <summary>Local fallback when no CMS is configured: there is no customer-facing content.</summary>
internal sealed class NullContentProvider : IContentProvider
{
    public Task<IReadOnlyList<KnowledgeArticleContent>> SearchKnowledgeArticlesAsync(
        string? search,
        string? categorySlug,
        int take,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<KnowledgeArticleContent>>([]);

    public Task<KnowledgeArticleContent?> GetKnowledgeArticleBySlugAsync(
        string slug,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<KnowledgeArticleContent?>(null);
}
