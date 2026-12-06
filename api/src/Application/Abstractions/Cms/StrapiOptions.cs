namespace Application.Abstractions.Cms;

public sealed class StrapiOptions
{
    // Root URL of the Strapi server, e.g. http://localhost:1337 (the REST API is under /api).
    public Uri? BaseUrl { get; set; }

    // Read-only Strapi API token. Optional when the public role may read published content (local development).
    public string? ApiToken { get; set; }

    // How long published content is cached by the API before Strapi is asked again.
    public int CacheDurationSeconds { get; set; } = 300;
}
