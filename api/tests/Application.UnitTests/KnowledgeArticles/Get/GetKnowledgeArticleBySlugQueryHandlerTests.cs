using Application.Abstractions.Cms;
using Application.KnowledgeArticles;
using SharedKernel;

namespace Application.UnitTests.KnowledgeArticles.Get;

public class GetKnowledgeArticleBySlugQueryHandlerTests
{
    private readonly IContentProvider _contentProvider = Substitute.For<IContentProvider>();
    private readonly GetKnowledgeArticleBySlugQueryHandler _handler;

    public GetKnowledgeArticleBySlugQueryHandlerTests()
    {
        _handler = new GetKnowledgeArticleBySlugQueryHandler(_contentProvider);
    }

    [Fact]
    public async Task Handle_Should_ReturnSuccess_WhenArticleIsPublished()
    {
        // Arrange
        var article = new KnowledgeArticleContent(
            "how-do-refunds-work", "How do refunds work?", "Refunds take 5 days.", "# Refunds", "refund",
            "billing", "Billing", DateTimeOffset.UtcNow);
        _contentProvider.GetKnowledgeArticleBySlugAsync("how-do-refunds-work", Arg.Any<CancellationToken>())
            .Returns(article);

        // Act
        var result = await _handler.Handle(new GetKnowledgeArticleBySlugQuery("how-do-refunds-work"),
            CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Body.ShouldBe("# Refunds");
        result.Value.CategorySlug.ShouldBe("billing");
    }

    [Fact]
    public async Task Handle_Should_ReturnNotFound_WhenArticleDoesNotExist()
    {
        // Arrange
        _contentProvider.GetKnowledgeArticleBySlugAsync("missing", Arg.Any<CancellationToken>())
            .Returns((KnowledgeArticleContent?)null);

        // Act
        var result = await _handler.Handle(new GetKnowledgeArticleBySlugQuery("missing"), CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.NotFound);
        result.Error.Code.ShouldBe("KnowledgeArticles.NotFound");
    }
}
