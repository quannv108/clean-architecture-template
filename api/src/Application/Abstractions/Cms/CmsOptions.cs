namespace Application.Abstractions.Cms;

public sealed class CmsOptions
{
    // Set Cms:Provider to "Strapi" to read from Strapi; anything else uses the empty local fallback.
    public string? Provider { get; set; }

    public StrapiOptions Strapi { get; set; } = new();
}
