namespace Infrastructure.Cms.Strapi;

// Strapi 5 REST collection envelope: { "data": [...], "meta": { ... } }. Attributes are flat on each item.
internal sealed record StrapiCollectionResponse<T>(List<T>? Data);
