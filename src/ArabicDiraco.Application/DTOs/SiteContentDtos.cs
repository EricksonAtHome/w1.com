using System.Text.Json;

namespace ArabicDiraco.Application.DTOs;

public record SiteDto(
    Guid Id,
    string Key,
    string Name,
    string? Tagline,
    string? LogoUrl,
    string? ContactEmail,
    string? ContactPhone,
    string? Address,
    string? FooterText,
    string? LegalNotice,
    JsonElement Navigation,
    JsonElement FooterLinks,
    JsonElement SocialLinks,
    string? DefaultSeoTitle,
    string? DefaultSeoDescription,
    string? DefaultOgImageUrl,
    DateTime? UpdatedAtUtc,
    JsonElement Translations);

public record UpsertSiteRequest(
    string Name,
    string? Tagline,
    string? LogoUrl,
    string? ContactEmail,
    string? ContactPhone,
    string? Address,
    string? FooterText,
    string? LegalNotice,
    JsonElement? Navigation,
    JsonElement? FooterLinks,
    JsonElement? SocialLinks,
    string? DefaultSeoTitle,
    string? DefaultSeoDescription,
    string? DefaultOgImageUrl,
    JsonElement? Translations = null);

public record SitePageSummaryDto(
    Guid Id,
    string Slug,
    string Title,
    string? Kicker,
    bool IsPublished,
    int SortOrder,
    DateTime? UpdatedAtUtc);

public record SitePageDto(
    Guid Id,
    string Slug,
    string Title,
    string? Kicker,
    string? Summary,
    string? HeroImageUrl,
    string? BackHref,
    string? BackLabel,
    JsonElement Sections,
    string? SeoTitle,
    string? SeoDescription,
    string? OgImageUrl,
    bool IsPublished,
    int SortOrder,
    DateTime? UpdatedAtUtc,
    JsonElement Translations);

public record UpsertSitePageRequest(
    string Slug,
    string Title,
    string? Kicker,
    string? Summary,
    string? HeroImageUrl,
    string? BackHref,
    string? BackLabel,
    JsonElement? Sections,
    string? SeoTitle,
    string? SeoDescription,
    string? OgImageUrl,
    bool IsPublished,
    int SortOrder,
    JsonElement? Translations = null);

public record SiteEntryDto(
    Guid Id,
    string Collection,
    string Slug,
    string Title,
    string? Kicker,
    string? Summary,
    string? Body,
    string? ImageUrl,
    string? Link,
    JsonElement Fields,
    string? SeoTitle,
    string? SeoDescription,
    bool IsPublished,
    bool IsFeatured,
    int SortOrder,
    DateTime? PublishedAtUtc,
    DateTime? UpdatedAtUtc,
    JsonElement Translations);

public record UpsertSiteEntryRequest(
    string Collection,
    string Slug,
    string Title,
    string? Kicker,
    string? Summary,
    string? Body,
    string? ImageUrl,
    string? Link,
    JsonElement? Fields,
    string? SeoTitle,
    string? SeoDescription,
    bool IsPublished,
    bool IsFeatured,
    int SortOrder,
    DateTime? PublishedAtUtc,
    JsonElement? Translations = null);

public record SiteCollectionCountDto(string Collection, int Count);
