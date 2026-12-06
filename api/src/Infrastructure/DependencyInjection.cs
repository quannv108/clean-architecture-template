using System.Net.Http.Headers;
using Application.Abstractions.Authentication;
using Application.Abstractions.BackgroundJobs;
using Application.Abstractions.Cms;
using Application.Abstractions.Communication.Email;
using Application.Abstractions.Communication.Sms;
using Application.Abstractions.Cryptography;
using Application.Abstractions.Data;
using Application.Abstractions.DomainEvents;
using Application.Abstractions.Locking;
using Application.Abstractions.Storage;
using Application.Outbox;
using Hangfire;
using Hangfire.PostgreSql;
using Infrastructure.Authentication;
using Infrastructure.BackgroundJobs;
using Infrastructure.BackgroundJobs.Hangfire;
using Infrastructure.Cms;
using Infrastructure.Cms.Strapi;
using Infrastructure.Communication.Email;
using Infrastructure.Communication.Sms;
using Infrastructure.Cryptography;
using Infrastructure.Database;
using Infrastructure.Database.Interceptors;
using Infrastructure.Database.Seeding;
using Infrastructure.DomainEvents;
using Infrastructure.Locking;
using Infrastructure.Outbox;
using Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Infrastructure;

public static partial class DependencyInjection
{
    private const string MainDatabaseConnectionKey = "MainReadWrite";
    private const string ReadOnlyDatabaseConnectionKey = "MainReadOnly";
    private const string HangfireDatabaseConnectionKey = "Hangfire";

    private static readonly string[] PostgreSqlHealthCheckTags = ["db", "ready"];
    private static readonly string[] RedisHealthCheckTags = ["cache", "lock", "ready"];

    private static string? GetWriteConnectionString(IConfiguration configuration) =>
        configuration.GetConnectionString(MainDatabaseConnectionKey);

    private static string? GetReadConnectionString(IConfiguration configuration) =>
        configuration.GetConnectionString(ReadOnlyDatabaseConnectionKey);

    public static IServiceCollection AddInfrastructure(this IServiceCollection services,
        IConfiguration configuration, ILogger logger, IHostEnvironment environment)
    {
        return services
                .AddServices()
                .AddDatabase(configuration, logger)
                .AddHealthChecks(configuration, environment, logger)
                .AddCache(configuration, logger)
                .AddDistributedLocking(configuration, logger)
                .AddBackgroundJobs(configuration, environment)
                .AddEmailIntegration(configuration)
                .AddSmsIntegration(configuration, logger)
                .AddAuthenticationInternal()
                .AddStorageIntegration()
                .AddCmsIntegration(configuration, logger)
            ;
    }

    private static IServiceCollection AddCache(
        this IServiceCollection services,
        IConfiguration configuration,
        ILogger logger)
    {
        var redisConnection = configuration["Redis:ConnectionString"];
        var hasRedis = !string.IsNullOrWhiteSpace(redisConnection);

        if (hasRedis)
        {
            LogCacheRedis(logger, redisConnection);

            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisConnection;
                options.InstanceName = configuration["Redis:InstanceName"] ?? "CleanArchitecture:";
            });
        }
        else
        {
            LogCacheInMemory(logger);
        }

        services.AddHybridCache(options =>
        {
            options.MaximumPayloadBytes = 1024 * 1024;
            options.MaximumKeyLength = 1024;
            options.DefaultEntryOptions = new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(15),
                LocalCacheExpiration = TimeSpan.FromMinutes(5)
            };
        });

        return services;
    }

    private static IServiceCollection AddDistributedLocking(
        this IServiceCollection services,
        IConfiguration configuration,
        ILogger logger)
    {
        var redisConnection = configuration["Redis:ConnectionString"];
        var hasRedis = !string.IsNullOrWhiteSpace(redisConnection);

        if (hasRedis)
        {
            services.AddSingleton<IDistributedLockProvider>(sp =>
            {
                var connection = ConnectionMultiplexer.Connect(redisConnection!);
                return new RedisDistributedLockProvider(connection.GetDatabase());
            });

            LogLocksRedis(logger);
        }
        else
        {
            services.AddSingleton<IDistributedLockProvider>(_ =>
                new PostgresDistributedLockProvider(
                    GetWriteConnectionString(configuration)!));

            LogLocksPostgres(logger);
        }

        return services;
    }

    private static IServiceCollection AddServices(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);

        // Configure and validate outbox options
        services.AddOptions<OutboxOptions>()
            .BindConfiguration("Outbox")
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<OutboxOptions>, OutboxOptionsValidator>();
        services.AddSingleton<OutboxSignal>();

        services.AddTransient<IDomainEventsDispatcher, DomainEventsDispatcher>();

        // Configure and validate encryption options
        services.AddOptions<EncryptionOptions>()
            .BindConfiguration("Encryption")
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<EncryptionOptions>, EncryptionOptionsValidator>();

        services.AddSingleton<IEncryptor, Encryptor>();
        services.AddScoped<IEntityDeleter, EntityDeleter>();

        return services;
    }

    private static string MaskConnectionString(string? connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
        {
            return string.Empty;
        }

        // Mask password and other sensitive fields
        // Timeout guards against catastrophic backtracking (S6444); runs on startup-only connection strings
        var masked = System.Text.RegularExpressions.Regex.Replace(
            connectionString,
            @"(Password|Pwd|User\s*Id|Username)\s*=\s*[^;]+",
            "$1=****",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase,
            TimeSpan.FromMilliseconds(100));
        return masked;
    }

    private static IServiceCollection AddDatabase(this IServiceCollection services, IConfiguration configuration,
        ILogger logger)
    {
        string? writeConnectionString = GetWriteConnectionString(configuration);
        string? readConnectionString = GetReadConnectionString(configuration);

        // Masked up front (startup only); CA1873 flags a call expression inside a log argument
        string maskedWrite = MaskConnectionString(writeConnectionString);
        LogWriteDatabase(logger, maskedWrite);
        if (!string.IsNullOrWhiteSpace(readConnectionString))
        {
            string maskedRead = MaskConnectionString(readConnectionString);
            LogReadDatabase(logger, maskedRead);
        }

        // database interceptors
        services.AddScoped<AuditableEntityInterceptor>();
        services.AddScoped<EntityIdGenerationInterceptor>();

        // database seeding
        services.AddTransient<DbSeeder>();

        // write database context
        services.AddDbContext<ApplicationDbContext>((serviceProvider, options) => options
            .UseNpgsql(writeConnectionString, npgsqlOptions =>
            {
                // Configure EF Core resilient execution for transient Npgsql failures
                npgsqlOptions.EnableRetryOnFailure(
                    maxRetryCount: 5,
                    maxRetryDelay: TimeSpan.FromSeconds(10),
                    errorCodesToAdd: null);
                npgsqlOptions.MigrationsHistoryTable(HistoryRepository.DefaultTableName, SchemaNameConstants.Default);
            })
            .UseSnakeCaseNamingConvention()
            .UseAsyncSeeding((context, _, _) =>
            {
                var dbSeeder = serviceProvider.GetRequiredService<DbSeeder>();
                return dbSeeder.SeedAsync(context);
            })
            .UseSeeding((context, _) => // this is required when using with synchronous `Migrate()` method
            {
                var dbSeeder = serviceProvider.GetRequiredService<DbSeeder>();
                dbSeeder.SeedAsync(context).GetAwaiter().GetResult();
            })
            .AddInterceptors(
                serviceProvider.GetRequiredService<EntityIdGenerationInterceptor>(),
                serviceProvider.GetRequiredService<AuditableEntityInterceptor>()
            ));

        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());

        if (!string.IsNullOrWhiteSpace(readConnectionString))
        {
            // read-only database context configured to point to a read replica
            services.AddDbContext<ReadOnlyApplicationDbContext>(options => options
                .UseNpgsql(readConnectionString, npgsqlOptions =>
                {
                    npgsqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(10),
                        errorCodesToAdd: null);
                    npgsqlOptions.MigrationsHistoryTable(HistoryRepository.DefaultTableName,
                        SchemaNameConstants.Default);
                })
                .UseSnakeCaseNamingConvention());

            services.AddScoped<IReadOnlyApplicationDbContext>(sp =>
                sp.GetRequiredService<ReadOnlyApplicationDbContext>());
        }
        else
        {
            // Fallback: use the write context for reads when no replica configured
            services.AddScoped<IReadOnlyApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());
        }

        return services;
    }

    private static IServiceCollection AddHealthChecks(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        ILogger logger)
    {
        if (environment.IsEnvironment("Testing"))
        {
            return services;
        }

        var healthChecksBuilder = services.AddHealthChecks();

        // PostgreSQL health check (always present)
        healthChecksBuilder.AddNpgSql(
            GetWriteConnectionString(configuration)!,
            name: "postgresql",
            tags: PostgreSqlHealthCheckTags);

        // Redis health check (if configured)
        var redisConnection = configuration["Redis:ConnectionString"];
        if (!string.IsNullOrWhiteSpace(redisConnection))
        {
            healthChecksBuilder.AddRedis(
                redisConnection,
                name: "redis",
                tags: RedisHealthCheckTags);

            LogHealthChecksWithRedis(logger);
        }
        else
        {
            LogHealthChecksPostgresOnly(logger);
        }

        return services;
    }

    private static IServiceCollection AddAuthenticationInternal(
        this IServiceCollection services
    )
    {
        services.AddHttpContextAccessor();
        services.AddScoped<IUserContext, UserContext>();
        services.AddSingleton<IHasher, Hasher>();

        return services;
    }

    private static IServiceCollection AddBackgroundJobs(this IServiceCollection services, IConfiguration configuration,
        IHostEnvironment environment)
    {
        // Prefer dedicated Hangfire connection if provided; fallback to main database connection
        var hangfireConn = configuration.GetConnectionString(HangfireDatabaseConnectionKey);
        var mainConn = GetWriteConnectionString(configuration);
        var effectiveConn = string.IsNullOrWhiteSpace(hangfireConn) ? mainConn : hangfireConn;

        services.AddHangfire(config =>
            config.UsePostgreSqlStorage(options =>
                options.UseNpgsqlConnection(effectiveConn)));

        services.AddHangfireServer(options =>
        {
            options.ServerName = "CleanArchitecture.JobServer";
            options.WorkerCount = Environment.ProcessorCount * 2; // Adjust worker count based on your needs
            options.SchedulePollingInterval = TimeSpan.FromSeconds(10); // Adjust polling interval as needed
        });

        services.AddScoped<IBackgroundJob, HangfireBackgroundJob>();
        services.AddTransient<IRecurringJobConfigurator, HangfireRecurringJobConfigurator>();
        if (!environment.IsEnvironment("Testing"))
        {
            services.AddHostedService<OutboxMessageHostedService>();
        }

        return services;
    }

    private static IServiceCollection AddEmailIntegration(this IServiceCollection services,
        IConfiguration configuration)
    {
        // Configure and validate email options
        services.AddOptions<EmailOptions>()
            .BindConfiguration("Email")
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<EmailOptions>, EmailOptionsValidator>();

        var provider = configuration["Email:Provider"];
        if (string.Equals(provider, "SES", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IEmailSender, SesEmailSender>();
        }
        else
        {
            // Default to dummy sender
            services.AddSingleton<IEmailSender, DummyEmailSender>();
        }

        return services;
    }

    private static IServiceCollection AddSmsIntegration(this IServiceCollection services, IConfiguration configuration,
        ILogger logger)
    {
        // Configure and validate SMS options
        services.AddOptions<SmsOptions>()
            .BindConfiguration("Sms")
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<SmsOptions>, SmsOptionsValidator>();

        var provider = configuration["Sms:Provider"];
        LogSmsProvider(logger, provider);
        if (string.Equals(provider, "Twilio", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<ISmsSender, TwilioSmsSender>();
        }
        else
        {
            services.AddSingleton<ISmsSender, DummySmsSender>();
        }

        return services;
    }



    internal static IServiceCollection AddStorageIntegration(this IServiceCollection services)
    {
        services.AddOptions<StorageOptions>()
            .BindConfiguration("Storage")
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<StorageOptions>, StorageOptionsValidator>();
        services.AddSingleton<IStorageFactory, StorageFactory>();

        return services;
    }

    private static IServiceCollection AddCmsIntegration(this IServiceCollection services,
        IConfiguration configuration, ILogger logger)
    {
        services.AddOptions<CmsOptions>()
            .BindConfiguration("Cms")
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<CmsOptions>, CmsOptionsValidator>();

        var provider = configuration["Cms:Provider"];
        LogCmsProvider(logger, provider);
        if (string.Equals(provider, "Strapi", StringComparison.OrdinalIgnoreCase))
        {
            services.AddHttpClient<IContentProvider, StrapiContentProvider>((sp, client) =>
            {
                var strapi = sp.GetRequiredService<IOptions<CmsOptions>>().Value.Strapi;

                // Trailing slash so relative paths ("api/...") append to, rather than replace, any base path.
                var baseUrl = strapi.BaseUrl!.AbsoluteUri;
#pragma warning disable S1075 // A URL path separator, not a file-system path.
                client.BaseAddress = new Uri(baseUrl.EndsWith('/') ? baseUrl : baseUrl + '/');
#pragma warning restore S1075

                if (!string.IsNullOrWhiteSpace(strapi.ApiToken))
                {
                    client.DefaultRequestHeaders.Authorization =
                        new AuthenticationHeaderValue("Bearer", strapi.ApiToken);
                }
            });
        }
        else
        {
            services.AddSingleton<IContentProvider, NullContentProvider>();
        }

        return services;
    }

    // Static class: the generator cannot pick up a logger field, so ILogger is passed explicitly.
    [LoggerMessage(Level = LogLevel.Information, Message = "CMS provider: {Provider} (Strapi when 'Strapi', otherwise no customer-facing content)")]
    private static partial void LogCmsProvider(ILogger logger, string? provider);

    [LoggerMessage(Level = LogLevel.Information, Message = "Configuring HybridCache with Redis L2 cache at {RedisConnection}")]
    private static partial void LogCacheRedis(ILogger logger, string? redisConnection);

    [LoggerMessage(Level = LogLevel.Information, Message = "Configuring HybridCache with L1 in-memory cache only (Redis not configured)")]
    private static partial void LogCacheInMemory(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Distributed locks: Redis provider (high-performance mode)")]
    private static partial void LogLocksRedis(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Distributed locks: PostgreSQL advisory locks (using existing database)")]
    private static partial void LogLocksPostgres(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Configuring write database with connection string: {ConnectionString}")]
    private static partial void LogWriteDatabase(ILogger logger, string? connectionString);

    [LoggerMessage(Level = LogLevel.Information, Message = "Configuring read database with connection string: {ConnectionString}")]
    private static partial void LogReadDatabase(ILogger logger, string? connectionString);

    [LoggerMessage(Level = LogLevel.Information, Message = "Health checks: PostgreSQL + Redis")]
    private static partial void LogHealthChecksWithRedis(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Health checks: PostgreSQL only")]
    private static partial void LogHealthChecksPostgresOnly(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "SmsProvider = {SmsProvider}")]
    private static partial void LogSmsProvider(ILogger logger, string? smsProvider);
}
