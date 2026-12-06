namespace Infrastructure.Cms.Strapi;

// Mirrors cms/src/api/knowledge-category/content-types/knowledge-category/schema.json (fields the API reads).
internal sealed record StrapiKnowledgeCategory(string Slug, string Name);
