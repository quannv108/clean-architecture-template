using Application.Abstractions.Cms;

namespace Application.UnitTests.Cms;

public class CmsOptionsValidatorTests
{
    private readonly CmsOptionsValidator _validator = new();

    [Fact]
    public void Validate_Should_Succeed_WhenProviderIsNotStrapi()
    {
        // Arrange
        var options = new CmsOptions { Provider = "None" };

        // Act
        var result = _validator.Validate(null, options);

        // Assert
        result.Succeeded.ShouldBeTrue();
    }

    [Fact]
    public void Validate_Should_Fail_WhenStrapiHasNoBaseUrl()
    {
        // Arrange
        var options = new CmsOptions { Provider = "Strapi" };

        // Act
        var result = _validator.Validate(null, options);

        // Assert
        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("BaseUrl");
    }

    [Fact]
    public void Validate_Should_Succeed_WhenStrapiHasAbsoluteBaseUrl()
    {
        // Arrange
        var options = new CmsOptions
        {
            Provider = "strapi",
            Strapi = new StrapiOptions { BaseUrl = new Uri("http://localhost:1337") }
        };

        // Act
        var result = _validator.Validate(null, options);

        // Assert
        result.Succeeded.ShouldBeTrue();
    }
}
