using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Products;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Application.Services;
using ArabicDiraco.Application.Validators;

namespace ArabicDiraco.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<RegisterRequestValidator>();

        services.AddScoped<AuthService>();
        services.AddScoped<NewsService>();
        services.AddScoped<PodcastService>();
        services.AddScoped<AudioService>();
        services.AddScoped<RadioService>();
        services.AddScoped<BookService>();
        services.AddScoped<PlaylistAndCollectionService>();
        services.AddScoped<SocialService>();
        services.AddScoped<ModerationService>();
        services.AddScoped<AdminService>();
        services.AddScoped<AnalyticsService>();
        services.AddScoped<CreatorService>();
        services.AddScoped<MediaService>();
        services.AddScoped<SiteContentService>();

        // Step 6 services
        services.AddScoped<UserPersonalizationService>();
        services.AddScoped<IUserPersonalizationService>(sp => sp.GetRequiredService<UserPersonalizationService>());
        services.AddScoped<ContentAccessService>();
        services.AddScoped<IContentAccessService>(sp => sp.GetRequiredService<ContentAccessService>());
        services.AddScoped<MonetizationService>();
        services.AddScoped<IMonetizationService>(sp => sp.GetRequiredService<MonetizationService>());
        services.AddScoped<DeviceAndSessionService>();
        services.AddScoped<IDeviceAndSessionService>(sp => sp.GetRequiredService<DeviceAndSessionService>());

        // Step 8 services
        services.AddScoped<IDeveloperAccountService, DeveloperAccountService>();
        services.AddScoped<IDeveloperApplicationService, DeveloperApplicationService>();
        services.AddScoped<IApiKeyService, ApiKeyService>();
        services.AddScoped<IOAuthService, OAuthService>();
        services.AddScoped<IWebhookService, WebhookService>();
        services.AddScoped<IApiUsageService, ApiUsageService>();
        services.AddScoped<IPartnerService, PartnerService>();
        services.AddScoped<ISandboxService, SandboxService>();
        services.AddScoped<ICreatorExportService, CreatorExportService>();

        // Website operating system: modules are compiled in and registered here (no code is loaded at run time).
        services.AddSingleton<ICmsModule, CmsCoreModule>();
        services.AddSingleton<ICmsModule, CmsSecurityModule>();
        services.AddSingleton<ICmsModule, CmsDataModule>();
        services.AddScoped<CmsAccessService>();
        services.AddScoped<CmsModuleService>();
        services.AddScoped<CmsCollectionService>();
        services.AddScoped<CmsRecordService>();
        services.AddScoped<CmsRoleService>();
        services.AddScoped<CmsRegistryService>();
        services.AddScoped<CmsActorHolder>();
        services.AddScoped<CmsApprovalService>();
        services.AddScoped<CmsDelegationService>();
        services.AddScoped<CmsAuditService>();
        foreach (var operation in CmsRecordApprovalOperation.All)
            services.AddSingleton<ICmsApprovalOperation>(operation);
        services.AddSingleton<ICmsApprovalOperation, CmsCollectionDeleteApprovalOperation>();
        services.AddSingleton<ICmsApprovalOperation, CmsRoleRequestApprovalOperation>();
        services.AddScoped<CmsGovernanceService>();
        services.AddSingleton<ICmsApprovalOperation, CmsGovernanceLowerApprovalOperation>();

        // Multi-product platform: product and domain registry (ProductOptions and IProductDomainProbe come from the host).
        services.AddSingleton<ICmsModule, ProductsPlatformModule>();
        services.AddSingleton<IProductModule, ContentProductModule>();
        services.AddSingleton<ProductResolveCache>();
        services.AddScoped<ProductService>();
        services.AddScoped<ProductResolver>();
        services.AddSingleton<ICmsApprovalOperation, ProductStatusApprovalOperation>();
        services.AddSingleton<ICmsApprovalOperation, ProductDeleteApprovalOperation>();

        // Enterprise E1–E2: legal entities, regulatory register, general ledger.
        services.AddSingleton<ICmsModule, Navigation.NavigationPlatformModule>();
        services.AddScoped<Navigation.NavigationService>();
        services.AddSingleton<ICmsModule, Legal.LegalPlatformModule>();
        services.AddScoped<Legal.LegalEntityService>();
        services.AddScoped<Legal.RegulatoryService>();
        services.AddSingleton<ICmsModule, Ledger.LedgerPlatformModule>();
        services.AddScoped<Ledger.LedgerService>();
        services.AddSingleton<ICmsApprovalOperation, Ledger.LedgerPostApprovalOperation>();
        services.AddSingleton<ICmsApprovalOperation, Ledger.LedgerReverseApprovalOperation>();
        services.AddSingleton<ICmsModule, Technology.TechnologyPlatformModule>();
        services.AddScoped<Technology.TechnologyRegistryService>();
        services.AddScoped<Technology.SbomService>();
        services.AddSingleton<ICmsApprovalOperation, Technology.TechnologyApproveApprovalOperation>();
        services.AddSingleton<ICmsApprovalOperation, Technology.TechnologyLicenceApprovalOperation>();

        // DIRACO 3.0 §2: corporate structure, officers, resolutions and the governance calendar.
        services.AddSingleton<ICmsModule, Corporate.CorporatePlatformModule>();
        services.AddScoped<Corporate.CorporateService>();
        services.AddScoped<Corporate.BoardResolutionService>();
        services.AddScoped<Corporate.GovernanceCalendarService>();
        services.AddSingleton<ICmsApprovalOperation, Corporate.ResolutionAdoptApprovalOperation>();

        // DIRACO 3.0 §16: event registry, transactional outbox and per-consumer delivery.
        services.AddSingleton<ICmsModule, Events.PlatformEventsModule>();
        services.AddSingleton<Events.IPlatformEventConsumer, Events.DeveloperWebhooksConsumer>();
        services.AddSingleton<Events.PlatformEventProcessor>();
        services.AddScoped<Events.PlatformEventService>();
        services.AddSingleton<ICmsApprovalOperation, Events.EventReplayApprovalOperation>();

        // DIRACO Brokerage, simulation only: market data, client ledger, order management, simulated broker.
        services.AddSingleton<ICmsModule, Brokerage.BrokeragePlatformModule>();
        services.AddScoped<Brokerage.BrokerageMarket>();
        services.AddScoped<Brokerage.BrokerageLedger>();
        services.AddScoped<Brokerage.IBrokerAdapter, Brokerage.SimulatedBrokerAdapter>();
        services.AddScoped<Brokerage.BrokerAdapters>();
        services.AddScoped<Brokerage.BrokerageOrderService>();
        services.AddScoped<Brokerage.BrokerageAccountService>();
        services.AddScoped<Brokerage.BrokerageAdminService>();
        services.AddSingleton<ICmsApprovalOperation, Brokerage.BrokerageCorrectionApprovalOperation>();

        return services;
    }
}
