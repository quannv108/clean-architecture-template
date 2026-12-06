using Microsoft.Extensions.Options;

namespace Application.Abstractions.Cms;

public sealed class CmsOptionsValidator : IValidateOptions<CmsOptions>
{
    public ValidateOptionsResult Validate(string? name, CmsOptions options)
    {
        if (!string.Equals(options.Provider, "Strapi", StringComparison.OrdinalIgnoreCase))
        {
            return ValidateOptionsResult.Success;
        }

        var errors = new List<string>();

        if (options.Strapi.BaseUrl is null || !options.Strapi.BaseUrl.IsAbsoluteUri)
        {
            errors.Add("Cms:Strapi:BaseUrl must be an absolute URL when Provider is 'Strapi'");
        }

        if (options.Strapi.CacheDurationSeconds < 0)
        {
            errors.Add("Cms:Strapi:CacheDurationSeconds must not be negative");
        }

        return errors.Count > 0 ? ValidateOptionsResult.Fail(errors) : ValidateOptionsResult.Success;
    }
}
