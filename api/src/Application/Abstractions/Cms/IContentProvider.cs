namespace Application.Abstractions.Cms;

/// <summary>
/// Read access to customer-facing content managed in the CMS (Strapi). Only published content is returned.
/// Back-office knowledge lives in <c>.okf/</c> and is never served through this interface.
/// </summary>
public interface IContentProvider
{
    Task<IReadOnlyList<KnowledgeArticleContent>> SearchKnowledgeArticlesAsync(
        string? search,
        string? categorySlug,
        int take,
        CancellationToken cancellationToken = default);

    Task<KnowledgeArticleContent?> GetKnowledgeArticleBySlugAsync(
        string slug,
        CancellationToken cancellationToken = default);
}
