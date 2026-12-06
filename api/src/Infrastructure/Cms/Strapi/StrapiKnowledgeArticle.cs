namespace Infrastructure.Cms.Strapi;

// Mirrors cms/src/api/knowledge-article/content-types/knowledge-article/schema.json.
internal sealed record StrapiKnowledgeArticle(
    string Slug,
    string Title,
    string Summary,
    string Body,
    string? Keywords,
    StrapiKnowledgeCategory? Category,
    DateTimeOffset? UpdatedAt);
