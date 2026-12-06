using System.Net;
using Api.IntegrationTests.Infrastructure;
using Shouldly;
using Xunit.Abstractions;

namespace Api.IntegrationTests.Endpoints.KnowledgeArticles;

// No CMS is configured in tests, so the API runs on NullContentProvider: the endpoints work and serve no content.
public class KnowledgeArticlesTests : IClassFixture<ApiTestFactory>
{
    private readonly ApiClient _client;

    public KnowledgeArticlesTests(ApiTestFactory factory, ITestOutputHelper output)
    {
        factory.TestOutputHelper = output;
        _client = new ApiClient(factory.CreateClient(), output);
    }

    [Fact]
    public async Task GetKnowledgeArticles_Should_Return200WithNoArticles_WhenNoCmsIsConfigured()
    {
        var response = await _client.GetAsync("knowledge-articles?search=refund");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe("""{"articles":[]}""");
    }

    [Fact]
    public async Task GetKnowledgeArticleBySlug_Should_Return404_WhenArticleIsNotPublished()
    {
        var response = await _client.GetAsync("knowledge-articles/how-do-refunds-work");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
