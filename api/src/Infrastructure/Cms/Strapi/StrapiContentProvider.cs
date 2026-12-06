using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Application.Abstractions.Cms;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;

namespace Infrastructure.Cms.Strapi;

/// <summary>
/// Reads published content from the Strapi 5 REST API. Strapi returns only published documents to API
/// tokens and the public role, so drafts never reach the API. Responses are cached in HybridCache.
/// </summary>
internal sealed class StrapiContentProvider(
    HttpClient httpClient,
    HybridCache cache,
    IOptions<CmsOptions> options) : IContentProvider
{
    private const string ArticlesPath = "api/knowledge-articles";
    private const string CacheTag = "content";

    // Only the category fields the API maps; keeps the payload small and strictParams-compliant.
    private const string PopulateCategory = "populate[category][fields][0]=slug&populate[category][fields][1]=name";

    private readonly HybridCacheEntryOptions _cacheEntryOptions = new()
    {
        Expiration = TimeSpan.FromSeconds(options.Value.Strapi.CacheDurationSeconds),
        LocalCacheExpiration = TimeSpan.FromSeconds(options.Value.Strapi.CacheDurationSeconds)
    };

    public async Task<IReadOnlyList<KnowledgeArticleContent>> SearchKnowledgeArticlesAsync(
        string? search,
        string? categorySlug,
        int take,
        CancellationToken cancellationToken = default)
    {
        var requestUri = BuildSearchUri(search, categorySlug, take);

        return await cache.GetOrCreateAsync(
            $"content:knowledge-articles:search:{requestUri}",
            async ct => (IReadOnlyList<KnowledgeArticleContent>)(await FetchArticlesAsync(requestUri, ct))
                .Select(Map)
                .ToList(),
            _cacheEntryOptions,
            [CacheTag],
            cancellationToken);
    }

    public async Task<KnowledgeArticleContent?> GetKnowledgeArticleBySlugAsync(
        string slug,
        CancellationToken cancellationToken = default)
    {
        var requestUri =
            $"{ArticlesPath}?filters[slug][$eq]={Uri.EscapeDataString(slug)}&{PopulateCategory}&pagination[pageSize]=1";

        return await cache.GetOrCreateAsync(
            $"content:knowledge-articles:slug:{slug}",
            async ct =>
            {
                var articles = await FetchArticlesAsync(requestUri, ct);
                return articles.Count == 0 ? null : Map(articles[0]);
            },
            _cacheEntryOptions,
            [CacheTag],
            cancellationToken);
    }

    internal static string BuildSearchUri(string? search, string? categorySlug, int take)
    {
        var uri = new StringBuilder(ArticlesPath)
            .Append(CultureInfo.InvariantCulture, $"?{PopulateCategory}")
            .Append(CultureInfo.InvariantCulture, $"&pagination[pageSize]={Math.Clamp(take, 1, 100)}")
            .Append("&sort=updatedAt:desc");

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = Uri.EscapeDataString(search.Trim());
            string[] searchableFields = ["title", "summary", "keywords", "body"];
            for (var i = 0; i < searchableFields.Length; i++)
            {
                uri.Append(CultureInfo.InvariantCulture,
                    $"&filters[$or][{i}][{searchableFields[i]}][$containsi]={term}");
            }
        }

        if (!string.IsNullOrWhiteSpace(categorySlug))
        {
            uri.Append(CultureInfo.InvariantCulture,
                $"&filters[category][slug][$eq]={Uri.EscapeDataString(categorySlug.Trim())}");
        }

        return uri.ToString();
    }

    private async Task<List<StrapiKnowledgeArticle>> FetchArticlesAsync(
        string requestUri,
        CancellationToken cancellationToken)
    {
        var response = await httpClient.GetFromJsonAsync<StrapiCollectionResponse<StrapiKnowledgeArticle>>(
            requestUri,
            JsonSerializerOptions.Web,
            cancellationToken);

        return response?.Data ?? [];
    }

    private static KnowledgeArticleContent Map(StrapiKnowledgeArticle article) => new(
        article.Slug,
        article.Title,
        article.Summary,
        article.Body,
        article.Keywords,
        article.Category?.Slug,
        article.Category?.Name,
        article.UpdatedAt);
}
