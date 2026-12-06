using Application.Abstractions.Cms;
using Application.KnowledgeArticles;

namespace Application.UnitTests.KnowledgeArticles.Get;

public class GetKnowledgeArticlesQueryHandlerTests
{
    private readonly IContentProvider _contentProvider = Substitute.For<IContentProvider>();
    private readonly GetKnowledgeArticlesQueryHandler _handler;

    public GetKnowledgeArticlesQueryHandlerTests()
    {
        _handler = new GetKnowledgeArticlesQueryHandler(_contentProvider);
    }

    [Fact]
    public async Task Handle_Should_ReturnSummaries_WhenArticlesMatch()
    {
        // Arrange
        IReadOnlyList<KnowledgeArticleContent> articles =
        [
            new("a", "A", "Summary A", "Body A", null, "billing", "Billing", DateTimeOffset.UtcNow)
        ];
        _contentProvider.SearchKnowledgeArticlesAsync("refund", "billing", 10, Arg.Any<CancellationToken>())
            .Returns(articles);

        // Act
        var result = await _handler.Handle(
            new GetKnowledgeArticlesQuery { Search = "refund", Category = "billing", Take = 10 },
            CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Articles.Count.ShouldBe(1);
        result.Value.Articles[0].Summary.ShouldBe("Summary A");
    }

    [Fact]
    public async Task Handle_Should_ReturnEmptyWithoutError_WhenNothingIsPublished()
    {
        // Arrange
        _contentProvider.SearchKnowledgeArticlesAsync(null, null, 20, Arg.Any<CancellationToken>())
            .Returns([]);

        // Act
        var result = await _handler.Handle(new GetKnowledgeArticlesQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Articles.ShouldBeEmpty();
    }
}
