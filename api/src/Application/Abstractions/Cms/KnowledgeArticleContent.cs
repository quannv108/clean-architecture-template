namespace Application.Abstractions.Cms;

/// <summary>A published knowledge article as the CMS returns it. <see cref="Body"/> is Markdown.</summary>
public sealed record KnowledgeArticleContent(
    string Slug,
    string Title,
    string Summary,
    string Body,
    string? Keywords,
    string? CategorySlug,
    string? CategoryName,
    DateTimeOffset? UpdatedAt);
