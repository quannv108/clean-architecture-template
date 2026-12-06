using System.Net;
using System.Text;
using Application.Abstractions.Cms;
using Infrastructure.Cms.Strapi;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Application.UnitTests.Cms;

public sealed class StrapiContentProviderTests : IDisposable
{
    // Trimmed from a real Strapi 5.65 response to GET /api/knowledge-articles?populate[category]...
    private const string OneArticleJson = """
        {"data":[{"id":2,"documentId":"j3t6","title":"How do refunds work?","slug":"how-do-refunds-work",
        "summary":"Refunds go back to the original payment method.","body":"# Refunds","keywords":"refund",
        "updatedAt":"2026-12-06T01:52:10.324Z","publishedAt":"2026-12-06T01:52:10.332Z",
        "category":{"id":1,"documentId":"l3o1","name":"Billing","slug":"billing"}}],
        "meta":{"pagination":{"page":1,"pageSize":1,"pageCount":1,"total":1}}}
        """;

    private const string EmptyJson = """{"data":[],"meta":{"pagination":{"total":0}}}""";

    private readonly ServiceProvider _services = new ServiceCollection().AddHybridCache().Services.BuildServiceProvider();
    private readonly StubHandler _handler = new();
    private readonly HttpClient _httpClient;
    private readonly StrapiContentProvider _provider;

    public StrapiContentProviderTests()
    {
        _httpClient = new HttpClient(_handler) { BaseAddress = new Uri("http://cms.test/") };
        _provider = new StrapiContentProvider(
            _httpClient,
            _services.GetRequiredService<HybridCache>(),
            Options.Create(new CmsOptions { Provider = "Strapi" }));
    }

    [Fact]
    public async Task GetKnowledgeArticleBySlugAsync_Should_MapFlatStrapi5Payload_WhenArticleExists()
    {
        // Arrange
        _handler.ResponseBody = OneArticleJson;

        // Act
        var article = await _provider.GetKnowledgeArticleBySlugAsync("how-do-refunds-work");

        // Assert
        article.ShouldNotBeNull();
        article.Title.ShouldBe("How do refunds work?");
        article.CategoryName.ShouldBe("Billing");
        article.UpdatedAt.ShouldBe(DateTimeOffset.Parse("2026-12-06T01:52:10.324Z", System.Globalization.CultureInfo.InvariantCulture));
        _handler.LastRequestUri!.PathAndQuery.ShouldStartWith("/api/knowledge-articles?filters[slug][$eq]=how-do-refunds-work");
    }

    [Fact]
    public async Task GetKnowledgeArticleBySlugAsync_Should_ReturnNull_WhenStrapiReturnsNoData()
    {
        // Arrange
        _handler.ResponseBody = EmptyJson;

        // Act
        var article = await _provider.GetKnowledgeArticleBySlugAsync("missing");

        // Assert
        article.ShouldBeNull();
    }

    [Fact]
    public async Task SearchKnowledgeArticlesAsync_Should_ServeFromCache_WhenCalledTwiceWithSameArguments()
    {
        // Arrange
        _handler.ResponseBody = OneArticleJson;

        // Act
        await _provider.SearchKnowledgeArticlesAsync("refund", null, 10);
        var second = await _provider.SearchKnowledgeArticlesAsync("refund", null, 10);

        // Assert
        second.Count.ShouldBe(1);
        _handler.RequestCount.ShouldBe(1);
    }

    [Fact]
    public void BuildSearchUri_Should_EscapeTermAndFilterCategory_WhenBothGiven()
    {
        // Act
        var uri = StrapiContentProvider.BuildSearchUri("money back", "billing", 500);

        // Assert
        uri.ShouldContain("pagination[pageSize]=100");
        uri.ShouldContain("filters[$or][0][title][$containsi]=money%20back");
        uri.ShouldContain("filters[$or][3][body][$containsi]=money%20back");
        uri.ShouldContain("filters[category][slug][$eq]=billing");
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        _handler.Dispose();
        _services.Dispose();
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        public string ResponseBody { get; set; } = EmptyJson;
        public Uri? LastRequestUri { get; private set; }
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastRequestUri = request.RequestUri;
            RequestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(ResponseBody, Encoding.UTF8, "application/json")
            });
        }
    }
}
