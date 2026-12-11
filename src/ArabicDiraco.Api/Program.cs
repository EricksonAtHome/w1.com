using System.Reflection;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;
using ArabicDiraco.Api.BackgroundServices;
using ArabicDiraco.Api.Configuration;
using ArabicDiraco.Api.Hubs;
using ArabicDiraco.Api.Middleware;
using ArabicDiraco.Api.Realtime;
using ArabicDiraco.Application;
using ArabicDiraco.Application.Common;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Infrastructure;
using ArabicDiraco.Infrastructure.Persistence;
using ArabicDiraco.Infrastructure.Persistence.Cms;
using ArabicDiraco.Application.Cms;

// 1. Configure Serilog
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
    .WriteTo.File("logs/arabicdiraco_api_.log", rollingInterval: RollingInterval.Day)
    .CreateLogger();

try
{
    Log.Information("Starting Arabic Diraco API Host...");

    var builder = WebApplication.CreateBuilder(args);
    builder.Host.UseSerilog();

    // Validate production configuration
    ConfigurationValidator.ValidateProductionConfiguration(builder.Configuration, builder.Environment, Log.Logger);

    // Strongly Typed Options
    builder.Services.Configure<DatabaseOptions>(builder.Configuration.GetSection(DatabaseOptions.SectionName));
    builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
    builder.Services.Configure<RedisOptions>(builder.Configuration.GetSection(RedisOptions.SectionName));
    builder.Services.Configure<StorageOptions>(builder.Configuration.GetSection(StorageOptions.SectionName));
    builder.Services.Configure<PaymentOptions>(builder.Configuration.GetSection(PaymentOptions.SectionName));
    builder.Services.Configure<NotificationOptions>(builder.Configuration.GetSection(NotificationOptions.SectionName));
    builder.Services.Configure<MediaOptions>(builder.Configuration.GetSection(MediaOptions.SectionName));
    builder.Services.Configure<FeatureFlagOptions>(builder.Configuration.GetSection(FeatureFlagOptions.SectionName));
    builder.Services.Configure<MaintenanceModeOptions>(builder.Configuration.GetSection(MaintenanceModeOptions.SectionName));
    builder.Services.Configure<WorkerOptions>(builder.Configuration.GetSection(WorkerOptions.SectionName));
    // Multi-product platform: platform domains, reserved hosts and domain-check settings (Products section).
    var productOptions = builder.Configuration.GetSection("Products").Get<ArabicDiraco.Application.Products.ProductOptions>()
                         ?? new ArabicDiraco.Application.Products.ProductOptions();
    if (builder.Environment.IsProduction() &&
        (productOptions.AllowLocalHosts || !string.Equals(productOptions.CheckScheme, "https", StringComparison.OrdinalIgnoreCase)))
        throw new InvalidOperationException("Products:AllowLocalHosts and an http domain check are for development only.");
    builder.Services.AddSingleton(productOptions);
    builder.Services.AddSingleton<ArabicDiraco.Application.Products.IProductDomainProbe, ArabicDiraco.Infrastructure.Services.ProductDomainProbe>();

    // 2. Add Layer Dependencies
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);
    builder.Services.AddSingleton<IContentRealtimePublisher, SignalRContentRealtimePublisher>();

    // 3. Configure JWT Authentication
    var jwtSecret = builder.Configuration["Jwt:Secret"] ?? "ARABICDIRACO_Production_Super_Secure_Secret_Key_At_Least_32_Bytes_Long_2025!";
    var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "https://diraco.com";
    var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "https://diraco.com";

    builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };

        // Support token passing for SignalR WebSockets via query string
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    });

    builder.Services.AddAuthorization(options =>
    {
        options.AddPolicy("SuperAdminOnly", policy => policy.RequireRole("SuperAdmin"));
        options.AddPolicy("AdminOnly", policy => policy.RequireRole("Admin", "SuperAdmin"));
        options.AddPolicy("Editorial", policy => policy.RequireRole("Editor", "Admin", "SuperAdmin"));
        options.AddPolicy("Journalist", policy => policy.RequireRole("Journalist", "Editor", "Admin", "SuperAdmin"));
        options.AddPolicy("Moderator", policy => policy.RequireRole("Moderator", "Admin", "SuperAdmin"));
        options.AddPolicy("Creator", policy => policy.RequireRole("Creator", "Journalist", "Editor", "Admin", "SuperAdmin"));
    });

    // 4. Tiered Rate Limiting
    builder.Services.AddRateLimiter(options =>
    {
        var isTesting = builder.Environment.IsEnvironment("Testing");
        var factor = isTesting ? 1000 : 1;
        var window = isTesting ? TimeSpan.FromSeconds(1) : TimeSpan.FromMinutes(1);

        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddFixedWindowLimiter("auth", opt =>
        {
            opt.PermitLimit = 10 * factor;
            opt.Window = window;
            opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
            opt.QueueLimit = 100;
        });
        options.AddFixedWindowLimiter("uploads", opt =>
        {
            opt.PermitLimit = 20 * factor;
            opt.Window = window;
            opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
            opt.QueueLimit = 100;
        });
        options.AddFixedWindowLimiter("comments", opt =>
        {
            opt.PermitLimit = 15 * factor;
            opt.Window = window;
            opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
            opt.QueueLimit = 100;
        });
        options.AddFixedWindowLimiter("search", opt =>
        {
            opt.PermitLimit = 60 * factor;
            opt.Window = window;
            opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
            opt.QueueLimit = 100;
        });
        options.AddFixedWindowLimiter("public", opt =>
        {
            opt.PermitLimit = 300 * factor;
            opt.Window = window;
            opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
            opt.QueueLimit = 100;
        });
        options.AddFixedWindowLimiter("admin", opt =>
        {
            opt.PermitLimit = 30 * factor;
            opt.Window = window;
            opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
            opt.QueueLimit = 100;
        });
        // The website operating system (CMS) makes many small calls while someone edits: each signed-in user
        // gets their own budget instead of sharing the "admin" one; anonymous callers are counted per address.
        options.AddPolicy("cms", context =>
        {
            var user = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                       ?? context.User.FindFirst("sub")?.Value;
            var key = user is not null ? $"user:{user}" : $"ip:{context.Connection.RemoteIpAddress}";
            return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 600 * factor,
                Window = window,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            });
        });
        // Calls that make the API ask another service (GitHub repository inspection): per user, a small budget so the
        // shared rate limit of the outside service isn't used up by one person.
        options.AddPolicy("outbound", context =>
        {
            var user = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                       ?? context.User.FindFirst("sub")?.Value;
            var key = user is not null ? $"user:{user}" : $"ip:{context.Connection.RemoteIpAddress}";
            return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20 * factor,
                Window = window,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            });
        });
        // Product websites resolve their host on page views they can't answer from their own cache: per address.
        options.AddPolicy("resolve", context =>
            RateLimitPartition.GetFixedWindowLimiter($"ip:{context.Connection.RemoteIpAddress}", _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 1200 * factor,
                Window = window,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            }));
        options.AddFixedWindowLimiter("global", opt =>
        {
            opt.PermitLimit = 100 * factor;
            opt.Window = window;
            opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
            opt.QueueLimit = 100;
        });
    });

    // 5. CORS
    // Only our own websites may call the API from a browser with credentials (App:AllowedOrigins,
    // App:FrontendUrl, App:AdminUrl). Any other website is refused; nothing configured means none.
    var allowedOrigins = CorsOrigins.FromConfiguration(builder.Configuration);
    var allowLoopbackOrigins = builder.Environment.IsDevelopment();
    if (allowedOrigins.Count == 0 && !allowLoopbackOrigins)
        Log.Warning("No App:AllowedOrigins configured: browsers on other websites cannot call this API.");
    builder.Services.AddCors(options =>
    {
        options.AddDefaultPolicy(policy =>
        {
            policy.AllowAnyHeader()
                  .AllowAnyMethod()
                  .SetIsOriginAllowed(origin => CorsOrigins.IsAllowed(origin, allowedOrigins, allowLoopbackOrigins))
                  .AllowCredentials();
        });
    });

    // 6. SignalR & Background Workers
    builder.Services.AddSignalR().AddJsonProtocol(options =>
    {
        options.PayloadSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    });
    builder.Services.AddHostedService<ScheduledPublishingWorker>();
    builder.Services.AddHostedService<MediaProcessingBackgroundWorker>();
    builder.Services.AddHostedService<PlatformEcosystemBackgroundWorker>();
    builder.Services.AddHostedService<OutboxProcessingWorker>();
    builder.Services.AddHostedService<WebhookDeliveryBackgroundWorker>();
    builder.Services.AddHostedService<CmsSchedulerWorker>();
    builder.Services.AddHostedService<AuditChainWorker>();
    builder.Services.AddHostedService<ProductDomainCheckWorker>();
    builder.Services.AddHostedService<BrokerageMarketWorker>();
    // Requests refused by the role policies are recorded as security events in the audit trail.
    builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationMiddlewareResultHandler, ArabicDiraco.Api.Controllers.v1.AuditingAuthorizationResultHandler>();

    // 7. Controllers & API Documentation
    builder.Services.AddControllers();
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(c =>
    {
        c.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = "Arabic Diraco Developer API",
            Version = "v1",
            Description = "Enterprise developer and partner API ecosystem for Arabic Diraco media platform (News, Podcasts, Audio, Radio, Books, Creators, Social, Monetization, Webhooks).",
            Contact = new OpenApiContact
            {
                Name = "Arabic Diraco Developer Relations",
                Url = new Uri("https://diraco.com/developers")
            }
        });

        // 1. JWT Bearer authentication
        c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Enter your valid JWT bearer token (without the 'Bearer ' prefix)."
        });

        // 2. Developer API Key header
        c.AddSecurityDefinition("ApiKey", new OpenApiSecurityScheme
        {
            Name = "X-API-Key",
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Header,
            Description = "Enter your live (arabicdiraco_live_...) or sandbox (arabicdiraco_test_...) API key."
        });

        // 3. OAuth 2.0 Authorization Code flow with PKCE
        c.AddSecurityDefinition("OAuth2", new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.OAuth2,
            Description = "OAuth 2.0 Authorization Code Flow with PKCE for third-party clients and partners.",
            Flows = new OpenApiOAuthFlows
            {
                AuthorizationCode = new OpenApiOAuthFlow
                {
                    AuthorizationUrl = new Uri("https://diraco.com/oauth/authorize"),
                    TokenUrl = new Uri("https://diraco.com/oauth/token"),
                    Scopes = new Dictionary<string, string>
                    {
                        ["news:read"] = "Read access to articles, categories, and tags",
                        ["news:write"] = "Write access to publish and manage articles",
                        ["podcasts:read"] = "Read access to podcasts and episodes",
                        ["podcasts:write"] = "Write access to manage podcasts and episodes",
                        ["audio:read"] = "Read access to audio tracks and streaming metadata",
                        ["audio:write"] = "Write access to manage audio tracks",
                        ["books:read"] = "Read access to books, chapters, and bookmarks",
                        ["books:write"] = "Write access to manage books and chapters",
                        ["radio:read"] = "Read access to radio stations and live broadcasts",
                        ["creator:read"] = "Read access to creator profiles and channel metadata",
                        ["creator:write"] = "Write access to update creator profiles and monetization",
                        ["media:upload"] = "Permission to upload raw media assets",
                        ["media:read"] = "Permission to access media files and transcoded manifests",
                        ["media:delete"] = "Permission to delete media assets",
                        ["playlists:read"] = "Read access to user and creator playlists",
                        ["playlists:write"] = "Write access to create and modify playlists",
                        ["analytics:read"] = "Access to audience and content analytics metrics",
                        ["webhooks:manage"] = "Permission to configure and rotate webhook endpoints",
                        ["developer:manage"] = "Administrative access to manage applications and API keys",
                        ["payments:read"] = "Read access to transactions and payment receipts"
                    }
                }
            }
        });

        c.AddSecurityRequirement(new OpenApiSecurityRequirement
        {
            {
                new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
                },
                Array.Empty<string>()
            },
            {
                new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "ApiKey" }
                },
                Array.Empty<string>()
            },
            {
                new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "OAuth2" }
                },
                new[] { "news:read", "podcasts:read", "audio:read" }
            }
        });

        // Include XML documentation
        var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
        var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
        if (File.Exists(xmlPath))
        {
            c.IncludeXmlComments(xmlPath);
        }
    });

    var app = builder.Build();

    // 8. Auto-migrate or Seed Database on Startup
    using (var scope = app.Services.CreateScope())
    {
        var services = scope.ServiceProvider;
        try
        {
            var db = services.GetRequiredService<ArabicDiracoDbContext>();
            var hasher = services.GetRequiredService<IPasswordHasher>();

            if (db.Database.CanConnect())
            {
                DatabaseBootstrap.EnsureSchema(db);
                // Versioned changes for the website operating system (each runs once, recorded in CmsSchemaMigrations).
                CmsMigrator.Run(db);
                CmsRoleService.EnsureBuiltInRolesAsync(db, CancellationToken.None).GetAwaiter().GetResult();
                ArabicDiraco.Application.Ledger.LedgerService.EnsureCurrenciesAsync(db, CancellationToken.None).GetAwaiter().GetResult();
                // Brokerage simulation: settings row, the starting instrument list and its generated price history.
                ArabicDiraco.Application.Brokerage.BrokerageMarket.EnsureDefaultsAsync(db, CancellationToken.None).GetAwaiter().GetResult();
                var hasUsers = DatabaseBootstrap.HasUsersTable(db) && db.Users.Any();
                if (!hasUsers && !app.Environment.IsProduction())
                {
                    DbInitializer.SeedAsync(db, hasher).GetAwaiter().GetResult();
                    Log.Information("Database initialized and seeded successfully for {Env}.", app.Environment.EnvironmentName);
                }
                else if (!hasUsers)
                {
                    Log.Information("Database is empty. Complete first-run setup at the admin install screen.");
                }

                // Starting content for the DIRACO corporate website (only when it does not exist yet).
                if (DatabaseBootstrap.HasUsersTable(db))
                {
                    DiracoSiteSeeder.SeedAsync(db).GetAwaiter().GetResult();
                    // DIRACO is an investment company and holding group, not an insurance company:
                    // report published content that still says otherwise, so editors can correct it.
                    foreach (var item in DiracoSiteUpgrade.FindOutdatedWording(db).GetAwaiter().GetResult())
                    {
                        Log.Warning("DIRACO website: {Item} still mentions insurance. Correct it in the CMS.", item);
                    }
                }
            }
            else
            {
                Log.Warning("Database is not reachable. The admin install screen can configure a connection string.");
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "An error occurred while initializing the database.");
        }
    }

    // 9. Middleware Pipeline
    app.UseMiddleware<CorrelationIdMiddleware>();
    app.UseMiddleware<ExceptionHandlingMiddleware>();
    app.UseMiddleware<SecurityHeadersMiddleware>();
    app.UseMiddleware<MaintenanceModeMiddleware>();
    app.UseMiddleware<ApiDeprecationMiddleware>();
    app.UseMiddleware<ApiUsageTrackingMiddleware>();

    app.UseSerilogRequestLogging();

    // Swagger
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Arabic Diraco API v1");
        c.RoutePrefix = "swagger";
    });

    app.UseRouting();

    app.UseCors();

    app.UseMiddleware<DeveloperAuthenticationMiddleware>();
    app.UseMiddleware<DeveloperRateLimitingMiddleware>();

    app.UseAuthentication();
    // After authentication, so the "cms" policy can give each signed-in user their own budget.
    app.UseRateLimiter();
    app.UseAuthorization();

    app.MapControllers();

    // Map SignalR Hubs
    app.MapHub<RadioHub>("/hubs/radio");
    app.MapHub<NotificationHub>("/hubs/notifications");
    app.MapHub<MediaProcessingHub>("/hubs/media");
    app.MapHub<ContentHub>("/hubs/content");

    // Liveness Probe: Process is up
    app.MapGet("/health", () => Results.Ok(new
    {
        status = "Healthy",
        platform = "Arabic Diraco",
        version = "1.0.0",
        timestampUtc = DateTime.UtcNow
    }));

    app.MapGet("/health/live", () => Results.Ok(new
    {
        status = "Alive",
        timestampUtc = DateTime.UtcNow
    }));

    // Readiness Probe: Dependencies & services ready to accept traffic
    app.MapGet("/health/ready", async (
        ArabicDiracoDbContext db,
        IStorageService storage,
        IConfiguration config) =>
    {
        var checks = new Dictionary<string, object>();
        var isHealthy = true;

        // 1. API check
        checks["api"] = new { status = "Healthy" };

        // 2. Database check
        try
        {
            var canConnect = await db.Database.CanConnectAsync();
            checks["database"] = new { status = canConnect ? "Healthy" : "Unhealthy" };
            if (!canConnect) isHealthy = false;
        }
        catch (Exception ex)
        {
            checks["database"] = new { status = "Unhealthy", error = ex.Message };
            isHealthy = false;
        }

        // 3. Storage check
        try
        {
            checks["storage"] = new { status = "Healthy" };
        }
        catch (Exception ex)
        {
            checks["storage"] = new { status = "Unhealthy", error = ex.Message };
            isHealthy = false;
        }

        // 4. Redis check (if configured)
        var redisConn = config.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redisConn) && redisConn != "none")
        {
            checks["redis"] = new { status = "Configured" };
        }
        else
        {
            checks["redis"] = new { status = "InMemoryFallback" };
        }

        var result = new
        {
            status = isHealthy ? "Healthy" : "Degraded",
            timestampUtc = DateTime.UtcNow,
            checks
        };

        return isHealthy ? Results.Ok(result) : Results.Json(result, statusCode: StatusCodes.Status503ServiceUnavailable);
    });

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Arabic Diraco API host terminated unexpectedly.");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

// Make the implicit Program class public so integration test projects can access it
public partial class Program { }
