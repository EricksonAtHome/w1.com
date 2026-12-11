using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Infrastructure.Persistence;
using ArabicDiraco.Infrastructure.Persistence.Cms;
using ArabicDiraco.Infrastructure.Services;

namespace ArabicDiraco.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IConnectionStringProvider, FileConnectionStringProvider>();
        services.AddSingleton<IContentRealtimePublisher, NullContentRealtimePublisher>();
        services.AddSingleton<ContentChangeInterceptor>();

        var bootstrapConnection = configuration.GetConnectionString("DefaultConnection");

        services.AddDbContext<ArabicDiracoDbContext>((sp, options) =>
        {
            var connectionString = sp.GetRequiredService<IConnectionStringProvider>().GetConnectionString()
                                   ?? bootstrapConnection;

            if (string.IsNullOrWhiteSpace(connectionString) || connectionString.Contains("InMemory", StringComparison.OrdinalIgnoreCase))
            {
                var dbName = connectionString != null && connectionString.Contains(':')
                    ? connectionString.Split(':')[1]
                    : "ARABICDIRACO_SetupPending";
                options.UseInMemoryDatabase(dbName);
            }
            else
            {
                options.UseNpgsql(connectionString);
            }

            options.AddInterceptors(sp.GetRequiredService<ContentChangeInterceptor>());
        });

        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ArabicDiracoDbContext>());

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<ICmsRequestContext, CmsRequestContext>();
        services.AddScoped<ICmsRecordQueryExecutor, CmsRecordQueryExecutor>();
        services.AddSingleton<ICmsAuditChain, CmsAuditChainService>();
        services.AddSingleton<ICmsSecurityEventSink, CmsSecurityEventSink>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<ITokenService, TokenService>();
        // Storage & Media Processing
        var storageProvider = configuration["Storage:Provider"] ?? "Local";
        if (storageProvider.Equals("S3", StringComparison.OrdinalIgnoreCase))
        {
            services.AddHttpClient<S3StorageService>();
            services.AddScoped<IStorageService, S3StorageService>();
            services.AddScoped<IMultipartUploadService, S3StorageService>();
        }
        else
        {
            services.AddSingleton<LocalStorageService>();
            services.AddSingleton<IStorageService>(sp => sp.GetRequiredService<LocalStorageService>());
            services.AddSingleton<IMultipartUploadService>(sp => sp.GetRequiredService<LocalStorageService>());
        }

        services.AddScoped<ICdnService, DefaultCdnService>();
        services.AddSingleton<IUploadValidationService, UploadValidationService>();
        services.AddScoped<IStorageQuotaService, StorageQuotaService>();
        services.AddScoped<IStorageCleanupService, StorageCleanupService>();
        services.AddSingleton<IVideoProcessor, VideoProcessor>();
        services.AddScoped<IMediaProcessingJobService, MediaProcessingJobService>();

        services.AddSingleton<IMediaProcessingQueue, ChannelMediaProcessingQueue>();
        services.AddSingleton<IAudioProcessor, AudioProcessor>();
        services.AddSingleton<IImageProcessor, ImageProcessor>();
        services.AddSingleton<UploadLimitService>();
        services.AddSingleton<IUploadLimitService>(sp => sp.GetRequiredService<UploadLimitService>());
        services.AddSingleton<IMediaUploadPolicy>(sp => sp.GetRequiredService<UploadLimitService>());
        services.AddSingleton<IMediaModerationService, MediaModerationService>();
        services.AddScoped<IMediaProcessor, MediaProcessor>();

        services.AddScoped<IRssFeedService, RssFeedService>();
        services.AddScoped<ISearchService, SearchService>();
        services.AddScoped<IRecommendationService, RecommendationService>();
        services.AddSingleton<ICacheService, RedisCacheService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddSingleton<IEmailService, EmailService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<ITrendingService, TrendingService>();
        services.AddScoped<ICommentModerationService, CommentModerationService>();
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();

        // Step 6 services
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IPushNotificationService, PushNotificationService>();
        services.AddScoped<IPlaybackSessionService, PlaybackSessionService>();
        services.AddScoped<IAnalyticsPipelineService, AnalyticsPipelineService>();

        // Step 7 services
        services.AddSingleton<ISecretProvider, EnvironmentSecretProvider>();
        services.AddSingleton<IFeatureFlagService, ArabicDiraco.Application.Services.FeatureFlagService>();
        services.AddScoped<IReconciliationService, ReconciliationService>();

        // Step 8: Developer Platform & Integrations
        services.AddHttpClient<WebhookDeliveryClient>();
        // DIRACO 3.1 G2: reads public GitHub repository metadata for the technology registry (fixed host, no code downloaded).
        services.AddHttpClient<ArabicDiraco.Infrastructure.Technology.GitHubSourceInspector>();
        services.AddTransient<ArabicDiraco.Application.Technology.ITechnologySourceInspector>(sp => sp.GetRequiredService<ArabicDiraco.Infrastructure.Technology.GitHubSourceInspector>());
        services.AddScoped<IMfaService, MfaService>();
        services.AddSingleton<IPaymentAvailability, PaymentAvailability>();
        services.AddScoped<IRequestSignatureService, RequestSignatureService>();
        services.AddScoped<IIdempotencyService, IdempotencyService>();
        services.AddScoped<IPaymentIntegration, DefaultPaymentIntegration>();
        services.AddScoped<IEmailIntegration, DefaultEmailIntegration>();
        services.AddScoped<IPushIntegration, DefaultPushIntegration>();
        services.AddScoped<IStorageIntegration, DefaultStorageIntegration>();
        services.AddScoped<ICdnIntegration, DefaultCdnIntegration>();
        services.AddScoped<IAnalyticsIntegration, DefaultAnalyticsIntegration>();

        return services;
    }
}

