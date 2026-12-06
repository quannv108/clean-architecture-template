using SharedKernel;

namespace Domain.KnowledgeArticles;

public static class KnowledgeArticleErrors
{
    public static Error NotFound(string slug) => Error.NotFound(
        "KnowledgeArticles.NotFound",
        $"No published knowledge article has the slug '{slug}'");
}
