// Default the container runtime to Podman (this team has moved off Docker).
// Honour an explicit override so Docker remains reachable: set
// DOTNET_ASPIRE_CONTAINER_RUNTIME=docker to use Docker instead.
if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DOTNET_ASPIRE_CONTAINER_RUNTIME")))
{
    Environment.SetEnvironmentVariable("DOTNET_ASPIRE_CONTAINER_RUNTIME", "podman");
}

var builder = DistributedApplication.CreateBuilder(args);

var postgresUsername = builder.AddParameter("postgres-username", "postgres");
var postgresPassword = builder.AddParameter("postgres-password", "postgres");

var postgres = builder.AddPostgres("db")
    .WithImage("postgres:18-alpine")
    .WithUserName(postgresUsername)
    .WithPassword(postgresPassword)
    .WithPgWeb()
    .WithLifetime(ContainerLifetime.Persistent);

var db = postgres.AddDatabase("MainReadWrite");

// Strapi gets its own database on the same server: the CMS owns its schema, the API never reads it directly.
var cmsDb = postgres.AddDatabase("cms");

var seq = builder.AddSeq("seq")
    .WithEnvironment("ACCEPT_EULA", "Y")
    .WithEnvironment("HOST_HTTP_PORT", "80")
    .WithEnvironment("HOST_INGESTION_PORT", "5341")
    .ExcludeFromManifest()
    .WithLifetime(ContainerLifetime.Persistent);

// Strapi CMS (../../../cms): customer-facing content and AI-agent knowledge. Needs Node.js on PATH.
// Secrets are generated once and persisted in the AppHost user secrets, so sessions survive restarts.
var cms = builder.AddJavaScriptApp("cms", "../../../cms", "develop")
    .WithNpm(install: true)
    .WithHttpEndpoint(port: 1337, env: "PORT")
    .WithEnvironment("HOST", "0.0.0.0")
    .WithEnvironment("STRAPI_TELEMETRY_DISABLED", "true")
    .WithEnvironment("DATABASE_CLIENT", "postgres")
    .WithEnvironment("DATABASE_URL", cmsDb.Resource.UriExpression)
    .WithEnvironment("APP_KEYS", CmsSecret("app-keys"))
    .WithEnvironment("API_TOKEN_SALT", CmsSecret("api-token-salt"))
    .WithEnvironment("ADMIN_JWT_SECRET", CmsSecret("admin-jwt-secret"))
    .WithEnvironment("TRANSFER_TOKEN_SALT", CmsSecret("transfer-token-salt"))
    .WithEnvironment("JWT_SECRET", CmsSecret("jwt-secret"))
    .WithEnvironment("ENCRYPTION_KEY", CmsSecret("encryption-key"))
    // Published customer-facing content is readable without a token locally; deployed
    // environments give the API a read-only Strapi API token instead (Cms:Strapi:ApiToken).
    .WithEnvironment("CMS_PUBLIC_READ", "true")
    .WithUrlForEndpoint("http", url => url.DisplayText = "Strapi API")
    .WithUrl("/admin", "Strapi admin")
    .WithHttpHealthCheck("/_health", statusCode: 204)
    .WaitFor(cmsDb);

// Path is relative to the AppHost directory (Aspire 17 dropped the generic AddProject<T>).
builder.AddDotnetProject("web-api", "../Web.Api/Web.Api.csproj")
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
    .WithReference(db)
    .WithReference(seq)
    .WithEnvironment("Cms__Provider", "Strapi")
    .WithEnvironment("Cms__Strapi__BaseUrl", cms.GetEndpoint("http"))
    .WaitFor(db)
    .WaitFor(seq)
    .WaitFor(cms);

#pragma warning disable S6966
builder.Build().Run();
#pragma warning restore S6966

IResourceBuilder<ParameterResource> CmsSecret(string name) => builder.AddParameter(
    $"cms-{name}",
    new GenerateParameterDefault { MinLength = 32, Special = false },
    secret: true,
    persist: true);
