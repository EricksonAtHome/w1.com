// Core API Models for Arabic Diraco Platform

export type ContentType = "Article" | "Podcast" | "PodcastEpisode" | "AudioTrack" | "RadioStation" | "Book";
export type ContentAccessTier = "Free" | "Metered" | "SubscriberOnly" | "Premium";
export type UserRole = "User" | "Creator" | "Editor" | "Admin" | "SuperAdmin";
export type MediaType = "Audio" | "Video" | "Image" | "Document" | "Epub" | "Pdf";
export type MediaStatus = "Pending" | "Processing" | "Ready" | "Failed";

export interface User {
  id: string;
  email: string;
  username: string;
  displayName: string;
  role: UserRole;
  avatarUrl?: string;
  bio?: string;
  isEmailVerified: boolean;
  createdAtUtc: string;
}

export interface UserProfile extends User {
  followerCount: number;
  followingCount: number;
  isCreator: boolean;
  creatorProfileId?: string;
}

export interface AuthResponse {
  accessToken: string;
  refreshToken?: string;
  tokenType: string;
  expiresIn: number;
  userId?: string;
  user?: User;
}

export interface Article {
  id: string;
  title: string;
  slug: string;
  subheadline?: string;
  summary?: string;
  body?: string;
  heroImageUrl?: string;
  coverImageUrl?: string;
  coverImageCaption?: string;
  authorId: string;
  authorName?: string;
  authorUsername?: string;
  authorAvatarUrl?: string;
  author?: {
    id?: string;
    displayName: string;
    username: string;
    avatarUrl?: string;
  };
  category?: any;
  categoryNames?: string[];
  tags?: string[];
  isBreakingNews: boolean;
  isFeatured: boolean;
  accessTier: ContentAccessTier;
  viewCount: number;
  likeCount: number;
  commentCount: number;
  shareCount: number;
  readingTimeMinutes?: number;
  bodyHtml?: string;
  bodyMarkdown?: string;
  content?: string;
  isLiked?: boolean;
  isSaved?: boolean;
  publishedAtUtc: string;
  updatedAtUtc?: string;
}

export interface ArticleFilterParams {
  category?: string;
  tag?: string;
  query?: string;
  breakingOnly?: boolean;
  featuredOnly?: boolean;
  page?: number;
  pageSize?: number;
}

export interface ArticleComment {
  id: string;
  contentId: string;
  contentType: ContentType;
  userId: string;
  userName: string;
  userAvatarUrl?: string;
  text: string;
  likeCount: number;
  parentCommentId?: string;
  createdAtUtc: string;
  replies?: ArticleComment[];
}

export interface Podcast {
  id: string;
  title: string;
  slug: string;
  description?: string;
  creatorId: string;
  creatorName?: string;
  authorName?: string;
  creatorUsername?: string;
  creatorAvatarUrl?: string;
  creator?: {
    id?: string;
    displayName?: string;
    username?: string;
  };
  coverImageUrl?: string;
  language?: string;
  category?: string;
  subscriberCount: number;
  totalEpisodes: number;
  rssFeedUrl?: string;
  createdAtUtc: string;
}

export interface PodcastFilterParams {
  query?: string;
  category?: string;
  page?: number;
  pageSize?: number;
}

export interface PodcastEpisode {
  id: string;
  podcastId: string;
  podcastTitle?: string;
  podcastSlug?: string;
  title: string;
  slug: string;
  description?: string;
  episodeNumber: number;
  seasonNumber: number;
  durationSeconds: number;
  playCount: number;
  audioUrl?: string;
  audioStreamUrl?: string;
  coverImageUrl?: string;
  accessTier: ContentAccessTier;
  hosts?: string;
  guests?: string;
  transcript?: string;
  transcriptText?: string;
  likeCount?: number;
  isLiked?: boolean;
  isSaved?: boolean;
  publishedAtUtc: string;
}

export interface AudioTrack {
  id: string;
  title: string;
  slug?: string;
  artistName: string;
  artist?: string;
  artistId?: string;
  creator?: { displayName?: string };
  albumTitle?: string;
  coverImageUrl?: string;
  durationSeconds: number;
  playCount: number;
  likeCount?: number;
  audioUrl?: string;
  streamUrl?: string;
  description?: string;
  genre?: string;
  bpm?: number;
  accessTier: ContentAccessTier;
  isLiked?: boolean;
  isSaved?: boolean;
  createdAtUtc: string;
}

export interface AudioFilterParams {
  query?: string;
  genre?: string;
  page?: number;
  pageSize?: number;
}

export interface Book {
  id: string;
  title: string;
  slug: string;
  description: string;
  authorNames: string;
  author?: string;
  creator?: { displayName?: string };
  publisher?: string;
  coverImageUrl?: string;
  language?: string;
  publicationDate?: string;
  isbn?: string;
  genre?: string;
  format: MediaType;
  fileUrl?: string;
  totalChapters: number;
  pageCount?: number;
  estimatedReadingTimeMinutes: number;
  readCount: number;
  likeCount: number;
  accessTier: ContentAccessTier;
  isSaved?: boolean;
  createdAtUtc: string;
}

export interface BookChapter {
  id: string;
  bookId: string;
  chapterNumber: number;
  title: string;
  content?: string;
  contentHtml?: string;
  contentMarkdown?: string;
  estimatedReadMinutes?: number;
  audioUrl?: string;
  durationSeconds?: number;
  createdAtUtc: string;
}

export interface ReadingProgress {
  bookId: string;
  chapterId?: string;
  chapterNumber: number;
  percentage: number;
  lastPositionLocator?: string;
  updatedAtUtc: string;
}

export interface RadioStation {
  id: string;
  name: string;
  slug: string;
  description?: string;
  streamUrl: string;
  genre?: string;
  logoUrl?: string;
  isLive: boolean;
  listenerCount: number;
  currentProgram?: string;
  nowPlayingTrack?: string;
}

export interface CreatorProfile {
  id: string;
  userId: string;
  username: string;
  displayName: string;
  handle: string;
  bio?: string;
  avatarUrl?: string;
  bannerImageUrl?: string;
  followerCount: number;
  subscriberCount: number;
  isVerified: boolean;
  websiteUrl?: string;
  createdAtUtc: string;
}

export interface CreatorFilterParams {
  query?: string;
  isVerifiedOnly?: boolean;
  page?: number;
  pageSize?: number;
}

export interface UnifiedCreatorSummary {
  id?: string;
  username?: string;
  displayName?: string;
  avatarUrl?: string;
}

export interface UnifiedContentItem {
  type: string;
  id: string;
  title: string;
  description?: string;
  imageUrl?: string;
  creator?: UnifiedCreatorSummary;
  publishedAtUtc?: string;
  relevanceScore?: number;
  reason?: string;
}

export interface HomeFeedSection {
  title: string;
  contentType: string;
  items: UnifiedContentItem[];
  totalItems: number;
  rankingMetadata?: string;
}

export interface HomeFeed {
  sections: HomeFeedSection[];
  generatedAtUtc: string;
  isPersonalized: boolean;
}

export interface TrendingItem {
  type: string;
  id: string;
  title: string;
  description?: string;
  imageUrl?: string;
  creator?: UnifiedCreatorSummary;
  score: number;
  playsOrViews: number;
  likes: number;
  saves: number;
  publishedAtUtc?: string;
}

export interface DiscoveryFeed {
  featured: UnifiedContentItem[];
  trending: TrendingItem[];
  forYou: UnifiedContentItem[];
  recent: UnifiedContentItem[];
}

export interface SearchResult {
  query: string;
  articles: Article[];
  podcasts: Podcast[];
  episodes: PodcastEpisode[];
  audio: AudioTrack[];
  books?: Book[];
  creators?: CreatorProfile[];
  radio?: RadioStation[];
}

export interface Playlist {
  id: string;
  title: string;
  description?: string;
  userId: string;
  isPublic: boolean;
  itemCount: number;
  items?: PlaylistItem[];
  createdAtUtc: string;
}

export interface PlaylistItem {
  id: string;
  playlistId: string;
  mediaId: string;
  title?: string;
  creatorName?: string;
  creator?: string;
  durationSeconds?: number;
  artworkUrl?: string;
  streamUrl?: string;
  position: number;
  addedAtUtc: string;
}

export interface SavedItem {
  id: string;
  contentType: ContentType;
  contentId: string;
  title?: string;
  summary?: string;
  imageUrl?: string;
  authorOrCreator?: string;
  author?: string;
  slug?: string;
  createdAtUtc: string;
}

export interface UserHistoryItem {
  id: string;
  type: string;
  title: string;
  creator?: string;
  progressPercentage?: number;
  consumedAtUtc?: string;
}

export interface NotificationItem {
  id: string;
  userId?: string;
  type: string;
  title: string;
  message: string;
  targetUrl?: string;
  isRead: boolean;
  createdAtUtc: string;
}

export interface UserPreferences {
  theme: "light" | "dark" | "system";
  emailNotifications: boolean;
  pushNotifications: boolean;
  autoplayMedia: boolean;
  personalizedRecommendations?: boolean;
  preferredAudioQuality: "auto" | "low" | "medium" | "high";
  interestedCategories: string[];
}

export interface SubscriptionPlan {
  id: string;
  tier: string;
  name: string;
  description: string;
  priceMonthly: number;
  priceYearly: number;
  currency: string;
  features: string[];
}

export interface UserSubscription {
  id: string;
  tier: string;
  status: "Active" | "PastDue" | "Canceled" | "Expired";
  currentPeriodEndUtc: string;
  cancelAtPeriodEnd: boolean;
}

export interface ContentAccessDecision {
  isAllowed: boolean;
  reason?: string;
  requiredTier?: string;
  price?: number;
}

export interface DeviceSession {
  id: string;
  deviceName: string;
  deviceType: "Web" | "Mobile" | "Tablet" | "Desktop" | "SmartTV";
  browser?: string;
  os?: string;
  ipAddress?: string;
  lastActiveAtUtc: string;
  isCurrentDevice: boolean;
}

export interface ArabicDiracoClientOptions {
  baseUrl?: string;
  apiKey?: string;
  accessToken?: string;
  customFetch?: typeof fetch;
}

// ---------------------------------------------------------------------------
// Administrative & CMS Types
// ---------------------------------------------------------------------------

/** Matches the API's PlatformStatsDto (GET /api/v1/admin/stats). */
export interface PlatformStatsDto {
  totalUsers: number;
  totalCreators: number;
  totalArticles: number;
  totalPodcasts: number;
  totalTracks: number;
  totalBooks: number;
  totalRadioStations: number;
  pendingReportsCount: number;
}

export interface AuditLogDto {
  id: string;
  userId?: string;
  userEmail?: string;
  action: string;
  entityName: string;
  entityId?: string;
  detailsJson?: string;
  ipAddress?: string;
  timestampUtc: string;
}

export interface AdminJobDto {
  id: string;
  jobType: string;
  status: string;
  attempts: number;
  maxAttempts: number;
  progress: number;
  errorCode?: string;
  errorMessage?: string;
  startedAtUtc?: string;
  completedAtUtc?: string;
  createdAtUtc: string;
}

export interface AdminMediaItemDto {
  id: string;
  ownerId: string;
  ownerUsername: string;
  fileName: string;
  originalFileName: string;
  contentType: string;
  fileSize: number;
  duration?: number;
  mediaType: string;
  status: string;
  currentVersionNumber: number;
  visibility: string;
  createdAtUtc: string;
  processingJobs: AdminJobDto[];
}

export interface StreamingInfoDto {
  protocol: string;
  manifestUrl: string;
  qualities: number[];
}

export interface MediaVersionDto {
  versionNumber: number;
  storageKey: string;
  streamingStorageKey?: string;
  fileSize: number;
  duration?: number;
  bitrateKbps?: number;
  status: string;
  isActive: boolean;
  createdAtUtc: string;
}

export interface AdminMediaDetailDto {
  id: string;
  ownerId: string;
  ownerUsername: string;
  fileName: string;
  originalFileName: string;
  contentType: string;
  fileSize: number;
  duration?: number;
  mediaType: string;
  status: string;
  processingProgress: number;
  processingError?: string;
  storageKey?: string;
  streamingStorageKey?: string;
  visibility: string;
  currentVersionNumber: number;
  streaming?: StreamingInfoDto;
  versions: MediaVersionDto[];
  jobs: AdminJobDto[];
  createdAtUtc: string;
}

export interface AdminStorageAnalyticsDto {
  totalStorageBytes: number;
  originalStorageBytes: number;
  processedStorageBytes: number;
  mediaCount: number;
  failedJobsCount: number;
  queuedJobsCount: number;
  storageByMediaType: Record<string, number>;
}

export interface JobStatsDto {
  mediaJobs: {
    queued: number;
    processing: number;
    retryable: number;
    completed: number;
    failed: number;
    deadLetter: number;
    total: number;
  };
  outbox: {
    pending: number;
    processed: number;
  };
  timestampUtc: string;
}

export interface DeadLetterJobDto {
  id: string;
  mediaId: string;
  mediaTitle?: string;
  jobType: string;
  status: string;
  priority: string;
  attempts: number;
  maxAttempts: number;
  errorCode?: string;
  errorMessage?: string;
  startedAtUtc?: string;
  completedAtUtc?: string;
  createdAtUtc: string;
  updatedAtUtc?: string;
}

export interface CreatorSubscriptionAdminDto {
  id: string;
  creatorId: string;
  creatorDisplayName: string;
  creatorUsername: string;
  creatorAvatarUrl?: string;
  status: number | string;
  price: number;
  currency: string;
  startedAtUtc: string;
  expiresAtUtc: string;
  cancelledAtUtc?: string;
  isActive: boolean;
}

export interface PaymentAdminDto {
  id: string;
  userId: string;
  creatorId: string;
  amount: number;
  currency: string;
  status: number | string;
  provider: string;
  providerPaymentId: string;
  idempotencyKey?: string;
  description?: string;
  createdAtUtc: string;
}

export interface CreatorPayoutAdminDto {
  id: string;
  creatorId: string;
  amount: number;
  currency: string;
  status: number | string;
  requestedAtUtc: string;
  processedAtUtc?: string;
  referenceId?: string;
}

export interface RevenueSummaryDto {
  grossVolume: number;
  platformFees: number;
  creatorPayouts: number;
  pendingPayouts: number;
  activeSubscriptions: number;
  successfulPaymentsCount: number;
  failedPaymentsCount: number;
}

export interface ContentReportDto {
  id: string;
  reporterId?: string;
  reporterUsername?: string;
  contentType: string;
  contentId: string;
  reason: string;
  notes?: string;
  status: string;
  decision?: string;
  moderatorNotes?: string;
  moderatorId?: string;
  createdAtUtc: string;
  reviewedAtUtc?: string;
}

export interface ResolveReportRequest {
  decision: string;
  notes?: string;
  takedownContent?: boolean;
  suspendUser?: boolean;
}

export interface UserModerationRequest {
  status: string | number;
  reason?: string;
}

export interface UserAdminDto {
  id: string;
  email: string;
  username: string;
  displayName?: string;
  role: string;
  status: string;
  isCreator: boolean;
  avatarUrl?: string;
  createdAtUtc: string;
}

export interface DeveloperAccountAdminDto {
  id: string;
  userId: string;
  userEmail?: string;
  displayName: string;
  companyName?: string;
  website?: string;
  status: string;
  createdAtUtc: string;
}

export interface DeveloperAppAdminDto {
  id: string;
  developerAccountId: string;
  developerName?: string;
  name: string;
  environment: string;
  status: string;
  classification: string;
  rateLimitTier: string;
  clientId: string;
  createdAtUtc: string;
}

export interface ApiUsageEventDto {
  id: string;
  applicationId?: string;
  endpoint: string;
  httpMethod: string;
  statusCode: number;
  latencyMs: number;
  ipAddress?: string;
  timestampUtc: string;
}

export interface PartnerApplicationDto {
  id: string;
  developerAccountId: string;
  partnerTier: string;
  status: string;
  requestedAtUtc: string;
  reviewedAtUtc?: string;
  reviewNotes?: string;
}

export interface SystemHealthCheck {
  status: "Healthy" | "Degraded" | "Unhealthy";
  error?: string;
}

export interface SystemHealthDto {
  status: "Healthy" | "Degraded" | "Unhealthy";
  timestampUtc: string;
  checks: Record<string, SystemHealthCheck>;
}

export interface ApiStatusDto {
  status: string;
  version: string;
  timestampUtc: string;
  services: Record<string, string>;
}

export interface ReviewArticleRequest {
  newStatus: number;
  editorialNotes?: string;
}

export interface FeaturedContentDto {
  id: string;
  contentType: string;
  contentId: string;
  position: number;
  title?: string;
  description?: string;
  coverImageUrl?: string;
  startAtUtc?: string;
  endAtUtc?: string;
  createdById?: string;
  createdAtUtc: string;
}


// ==========================================
// WEBSITES (CMS-managed sites, e.g. DIRACO)
// ==========================================

/** Languages a CMS website can be shown in besides English (the content itself). */
export type SiteLanguage = "en" | "ar";

/**
 * Translated texts per language, e.g. `{ ar: { title: "…", sections: [{ heading: "…" }] } }`.
 * Same shape as the content, texts only; lists follow the English order. Untranslated texts stay English.
 * Returned by the admin reads; public reads in a language return the translated content instead.
 */
export type SiteTranslations = Partial<Record<Exclude<SiteLanguage, "en">, Record<string, unknown>>>;

/** Options for public website reads. */
export interface SiteReadOptions {
  /** "ar" returns the Arabic texts where they exist; default English. */
  lang?: SiteLanguage;
}

export interface SiteLink {
  label: string;
  href: string;
}

export interface Site {
  id: string;
  key: string;
  name: string;
  tagline?: string | null;
  logoUrl?: string | null;
  contactEmail?: string | null;
  contactPhone?: string | null;
  address?: string | null;
  footerText?: string | null;
  legalNotice?: string | null;
  navigation: SiteLink[];
  footerLinks: SiteLink[];
  socialLinks: SiteLink[];
  defaultSeoTitle?: string | null;
  defaultSeoDescription?: string | null;
  defaultOgImageUrl?: string | null;
  updatedAtUtc?: string | null;
  translations?: SiteTranslations;
}

export type SiteInput = Omit<Site, "id" | "key" | "updatedAtUtc">;

export interface SiteBlockItem {
  title?: string;
  text?: string;
  href?: string;
  icon?: string;
  email?: string;
  phone?: string;
  /** Picture of a tile, card, photo card, portrait or the hero's floating card. */
  imageUrl?: string;
  /** Highlighted tile or plan. */
  featured?: boolean;
  /** Amount shown as text, e.g. a plan's monthly price ("AED 29") or the hero card's amount. */
  value?: string;
  /** A plan's price when paying yearly, shown when visitors choose "Yearly". */
  valueAlt?: string;
  /** Small line under a value or name, e.g. "per user / month" or a person's role. */
  note?: string;
  /** A plan's line under the yearly price, e.g. "per year"; under a yearly price the monthly note is not shown. */
  noteAlt?: string;
  /** Lines of a list, e.g. what a plan includes. */
  list?: string[];
  /** Text of the item's button; the button goes to href. */
  buttonLabel?: string;
}

/** One content block of a page. Which fields are used depends on `type`. */
export interface SiteBlock {
  type:
    | "hero" | "text" | "split" | "cards" | "collection" | "notice" | "cta" | "contacts" | "contactDetails"
    | "showcase" | "tabs" | "features" | "band" | "pricing" | "testimonials" | "faq"
    | string;
  /** Hero: "cover" puts the headline on a large image (the block's or the page's), with an optional floating card. */
  variant?: string;
  /** Pricing: names of the two price choices and a note on the yearly one ("Save 20%"). */
  monthlyLabel?: string;
  yearlyLabel?: string;
  yearlyNote?: string;
  heading?: string;
  intro?: string;
  body?: string;
  imageUrl?: string;
  collection?: string;
  layout?: "cards" | "rows" | "list" | "people" | "news" | string;
  filter?: string;
  featuredOnly?: boolean;
  limit?: number;
  emptyText?: string;
  buttonLabel?: string;
  buttonHref?: string;
  linkLabel?: string;
  linkHref?: string;
  items?: SiteBlockItem[];
}

export interface SitePageSummary {
  id: string;
  slug: string;
  title: string;
  kicker?: string | null;
  isPublished: boolean;
  sortOrder: number;
  updatedAtUtc?: string | null;
}

export interface SitePage {
  id: string;
  slug: string;
  title: string;
  kicker?: string | null;
  summary?: string | null;
  heroImageUrl?: string | null;
  backHref?: string | null;
  backLabel?: string | null;
  sections: SiteBlock[];
  seoTitle?: string | null;
  seoDescription?: string | null;
  ogImageUrl?: string | null;
  isPublished: boolean;
  sortOrder: number;
  updatedAtUtc?: string | null;
  translations?: SiteTranslations;
}

export type SitePageInput = Omit<SitePage, "id" | "updatedAtUtc">;

export interface SiteEntryField {
  label: string;
  value: string;
}

export interface SiteEntry {
  id: string;
  collection: string;
  slug: string;
  title: string;
  kicker?: string | null;
  summary?: string | null;
  body?: string | null;
  imageUrl?: string | null;
  link?: string | null;
  fields: SiteEntryField[];
  seoTitle?: string | null;
  seoDescription?: string | null;
  isPublished: boolean;
  isFeatured: boolean;
  sortOrder: number;
  publishedAtUtc?: string | null;
  updatedAtUtc?: string | null;
  translations?: SiteTranslations;
}

export type SiteEntryInput = Omit<SiteEntry, "id" | "updatedAtUtc">;

export interface SiteCollectionCount {
  collection: string;
  count: number;
}
