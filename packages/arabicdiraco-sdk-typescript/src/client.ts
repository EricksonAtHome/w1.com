import { ArabicDiracoApiError, ArabicDiracoApiErrorPayload } from "./errors.js";
import { CmsApi } from "./cms.js";
import { ProductsApi } from "./products.js";
import { LedgerApi, LegalEntitiesApi, RegulatoryApi } from "./enterprise.js";
import { TechnologyApi } from "./technology.js";
import { PlatformEventsApi } from "./events.js";
import { CorporateApi } from "./corporate.js";
import { BrokerageApi } from "./brokerage.js";
import { NavigationApi } from "./navigation.js";
import {
  Site,
  SiteInput,
  SitePage,
  SitePageInput,
  SitePageSummary,
  SiteEntry,
  SiteEntryInput,
  SiteReadOptions,
  SiteCollectionCount,
  Article,
  ArticleFilterParams,
  ArticleComment,
  Podcast,
  PodcastFilterParams,
  PodcastEpisode,
  AudioTrack,
  AudioFilterParams,
  Book,
  BookChapter,
  ReadingProgress,
  RadioStation,
  CreatorProfile,
  CreatorFilterParams,
  AuthResponse,
  SearchResult,
  HomeFeed,
  DiscoveryFeed,
  TrendingItem,
  Playlist,
  SavedItem,
  NotificationItem,
  UserPreferences,
  SubscriptionPlan,
  UserSubscription,
  ContentAccessDecision,
  DeviceSession,
  UserProfile,
  UserHistoryItem,
  ArabicDiracoClientOptions,
  ContentType,
  PlatformStatsDto,
  AuditLogDto,
  AdminJobDto,
  AdminMediaItemDto,
  AdminMediaDetailDto,
  AdminStorageAnalyticsDto,
  JobStatsDto,
  DeadLetterJobDto,
  CreatorSubscriptionAdminDto,
  PaymentAdminDto,
  CreatorPayoutAdminDto,
  RevenueSummaryDto,
  ContentReportDto,
  ResolveReportRequest,
  UserModerationRequest,
  UserAdminDto,
  DeveloperAccountAdminDto,
  DeveloperAppAdminDto,
  ApiUsageEventDto,
  PartnerApplicationDto,
  SystemHealthDto,
  ApiStatusDto,
  ReviewArticleRequest,
  FeaturedContentDto
} from "./types.js";

export class ArabicDiracoClient {
  private readonly baseUrl: string;
  private apiKey?: string;
  private accessToken?: string;
  private readonly fetchImpl: typeof fetch;

  /** Website operating system: collections, records, roles and modules. */
  public readonly cms: CmsApi = new CmsApi(
    <T>(path: string, init?: RequestInit) => this.request<T>(path, init),
    (path: string) => this.download(path)
  );

  /** Multi-product platform: products, their domains and host resolution. */
  public readonly products: ProductsApi = new ProductsApi(<T>(path: string, init?: RequestInit) => this.request<T>(path, init));
  /** Legal entities of the group. */
  public readonly legalEntities: LegalEntitiesApi = new LegalEntitiesApi(<T>(path: string, init?: RequestInit) => this.request<T>(path, init));
  /** The regulatory register per product and jurisdiction. */
  public readonly regulatory: RegulatoryApi = new RegulatoryApi(<T>(path: string, init?: RequestInit) => this.request<T>(path, init));
  /** The general ledger per legal entity. */
  public readonly ledger: LedgerApi = new LedgerApi(<T>(path: string, init?: RequestInit) => this.request<T>(path, init));
  /** Open-source technology registry, licence policy and software bills of materials. */
  public readonly technology: TechnologyApi = new TechnologyApi(<T>(path: string, init?: RequestInit) => this.request<T>(path, init));
  /** Platform event registry: event types, the event log, deliveries, dead letters and replay. */
  public readonly events: PlatformEventsApi = new PlatformEventsApi(<T>(path: string, init?: RequestInit) => this.request<T>(path, init));
  /** Corporate record of the group: shareholdings, officers, resolutions and the governance calendar. */
  public readonly corporate: CorporateApi = new CorporateApi(<T>(path: string, init?: RequestInit) => this.request<T>(path, init));
  /** DIRACO Brokerage in simulation: practice accounts, orders, simulated prices; staff pages for accounts, orders and reconciliation. */
  public readonly brokerage: BrokerageApi = new BrokerageApi(<T>(path: string, init?: RequestInit) => this.request<T>(path, init));
  /** The menu bar and footer shared by every DIRACO website. */
  public readonly navigation: NavigationApi = new NavigationApi(<T>(path: string, init?: RequestInit) => this.request<T>(path, init));

  constructor(options?: ArabicDiracoClientOptions) {
    this.baseUrl = (options?.baseUrl || "http://localhost:5000").replace(/\/$/, "");
    this.apiKey = options?.apiKey;
    this.accessToken = options?.accessToken;
    // Wrap the global fetch: calling it detached from window throws "Illegal invocation" in browsers.
    this.fetchImpl = options?.customFetch || ((input, init) => fetch(input, init));
  }

  public setApiKey(apiKey: string): void {
    this.apiKey = apiKey;
  }

  public setAccessToken(accessToken?: string): void {
    this.accessToken = accessToken;
  }

  public getAccessToken(): string | undefined {
    return this.accessToken;
  }

  public getBaseUrl(): string {
    return this.baseUrl;
  }

  /** A file from the API (for example an export), with the name the server gave it. */
  private async download(path: string): Promise<{ blob: Blob; fileName: string | null }> {
    const response = await this.request<Response>(path, { headers: { Accept: "*/*" } }, true);
    const disposition = response.headers.get("content-disposition") || "";
    const match = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition);
    return { blob: await response.blob(), fileName: match ? decodeURIComponent(match[1]) : null };
  }

  private async request<T>(path: string, options: RequestInit = {}, raw = false): Promise<T> {
    const headers: Record<string, string> = {
      "Accept": "application/json",
      ...(options.headers as Record<string, string> || {})
    };

    if (this.apiKey) {
      headers["X-API-Key"] = this.apiKey;
    } else if (this.accessToken) {
      headers["Authorization"] = `Bearer ${this.accessToken}`;
    }

    if (options.body && typeof options.body === "string" && !headers["Content-Type"]) {
      headers["Content-Type"] = "application/json";
    }

    const response = await this.fetchImpl(`${this.baseUrl}${path}`, {
      ...options,
      headers
    });

    if (!response.ok) {
      let errPayload: ArabicDiracoApiErrorPayload = { code: "HTTP_ERROR", message: response.statusText };
      try {
        const json = await response.json();
        if (typeof json.error === "string") {
          errPayload = {
            code: "API_ERROR",
            message: json.error,
            requestId: response.headers?.get?.("x-request-id") || undefined
          };
        } else if (json.error) {
          errPayload = {
            code: json.error.code || "API_ERROR",
            message: json.error.message || response.statusText,
            requestId: json.requestId || response.headers.get("x-request-id") || undefined,
            details: json.error.details
          };
        } else if (json.title || json.detail) {
          errPayload = {
            code: json.title || "API_ERROR",
            message: json.detail || json.title || response.statusText,
            requestId: response.headers?.get?.("x-request-id") || undefined
          };
        } else if (json.code || json.message) {
          errPayload = {
            code: json.code || "API_ERROR",
            message: json.message || response.statusText,
            requestId: json.requestId || response.headers?.get?.("x-request-id") || undefined,
            details: json.details
          };
        }
      } catch {
        // use default fallback
      }
      throw new ArabicDiracoApiError(response.status, errPayload);
    }

    if (raw) {
      return response as unknown as T;
    }

    if (response.status === 204) {
      return {} as T;
    }

    return (await response.json()) as T;
  }

  // ==========================================
  // AUTH & USERS
  // ==========================================

  public async login(body: { email?: string; emailOrUsername?: string; password: string }): Promise<AuthResponse> {
    const res = await this.request<AuthResponse>("/api/v1/auth/login", {
      method: "POST",
      body: JSON.stringify({
        emailOrUsername: body.emailOrUsername || body.email,
        email: body.email,
        password: body.password
      })
    });
    if (res.accessToken) {
      this.setAccessToken(res.accessToken);
    }
    return res;
  }

  public async register(body: { email: string; password: string; username: string; displayName: string }): Promise<AuthResponse> {
    const res = await this.request<AuthResponse>("/api/v1/auth/register", {
      method: "POST",
      body: JSON.stringify(body)
    });
    if (res.accessToken) {
      this.setAccessToken(res.accessToken);
    }
    return res;
  }

  public async refreshToken(body: { refreshToken: string }): Promise<AuthResponse> {
    const res = await this.request<AuthResponse>("/api/v1/auth/refresh", {
      method: "POST",
      body: JSON.stringify(body)
    });
    if (res.accessToken) {
      this.setAccessToken(res.accessToken);
    }
    return res;
  }

  public async logout(): Promise<void> {
    try {
      await this.request<void>("/api/v1/auth/logout", { method: "POST" });
    } finally {
      this.setAccessToken(undefined);
    }
  }

  public async getMe(): Promise<UserProfile> {
    return this.request<UserProfile>("/api/v1/users/me");
  }

  public async updateMe(body: { displayName?: string; bio?: string; avatarUrl?: string }): Promise<UserProfile> {
    return this.request<UserProfile>("/api/v1/users/me", {
      method: "PUT",
      body: JSON.stringify(body)
    });
  }

  public async revokeAllSessions(): Promise<{ message: string }> {
    return this.request<{ message: string }>("/api/v1/users/me/security/revoke-all", {
      method: "POST"
    });
  }

  // ==========================================
  // NEWS & ARTICLES
  // ==========================================

  public async getNews(params?: ArticleFilterParams): Promise<{ items: Article[]; totalCount: number; page: number; pageSize: number }> {
    const query = new URLSearchParams();
    if (params?.category) query.set("category", params.category);
    if (params?.tag) query.set("tag", params.tag);
    if (params?.query) query.set("query", params.query);
    if (params?.breakingOnly) query.set("breakingOnly", "true");
    if (params?.featuredOnly) query.set("featuredOnly", "true");
    if (params?.page) query.set("page", params.page.toString());
    if (params?.pageSize) query.set("pageSize", params.pageSize.toString());

    const qs = query.toString() ? `?${query.toString()}` : "";
    return this.request<{ items: Article[]; totalCount: number; page: number; pageSize: number }>(`/api/v1/news${qs}`);
  }

  public async getBreakingNews(limit = 10): Promise<Article[]> {
    return this.request<Article[]>(`/api/v1/news/breaking?limit=${limit}`);
  }

  public async getFeaturedNews(): Promise<Article[]> {
    return this.request<Article[]>("/api/v1/news/featured");
  }

  public async getArticleBySlugOrId(identifier: string): Promise<Article> {
    return this.request<Article>(`/api/v1/news/${encodeURIComponent(identifier)}`);
  }

  public async getComments(contentId: string, contentType: ContentType = "Article"): Promise<ArticleComment[]> {
    return this.request<ArticleComment[]>(`/api/v1/comments?contentId=${encodeURIComponent(contentId)}&contentType=${encodeURIComponent(contentType)}`);
  }

  public async postComment(body: { contentId: string; contentType: ContentType; text: string; parentCommentId?: string }): Promise<ArticleComment> {
    return this.request<ArticleComment>("/api/v1/comments", {
      method: "POST",
      body: JSON.stringify(body)
    });
  }

  public async toggleReaction(body: { contentId: string; contentType: ContentType; reactionType: string }): Promise<{ isLiked: boolean; newCount: number }> {
    return this.request<{ isLiked: boolean; newCount: number }>("/api/v1/reactions", {
      method: "POST",
      body: JSON.stringify(body)
    });
  }

  // ==========================================
  // PODCASTS & EPISODES
  // ==========================================

  public async getPodcasts(params?: PodcastFilterParams): Promise<{ items: Podcast[]; totalCount: number; page: number; pageSize: number }> {
    const query = new URLSearchParams();
    if (params?.query) query.set("q", params.query);
    if (params?.category) query.set("category", params.category);
    if (params?.page) query.set("page", params.page.toString());
    if (params?.pageSize) query.set("pageSize", params.pageSize.toString());

    const qs = query.toString() ? `?${query.toString()}` : "";
    return this.request<{ items: Podcast[]; totalCount: number; page: number; pageSize: number }>(`/api/v1/podcasts${qs}`);
  }

  public async getPodcastBySlugOrId(identifier: string): Promise<Podcast> {
    return this.request<Podcast>(`/api/v1/podcasts/${encodeURIComponent(identifier)}`);
  }

  public async getEpisodes(podcastId: string, page = 1, pageSize = 20): Promise<{ items: PodcastEpisode[]; totalCount: number }> {
    return this.request<{ items: PodcastEpisode[]; totalCount: number }>(`/api/v1/podcasts/${encodeURIComponent(podcastId)}/episodes?page=${page}&pageSize=${pageSize}`);
  }

  /**
   * Gets an episode by its id. The API counts a play unless `trackPlay` is false.
   * To find an episode by slug, use `getPodcastEpisode`: slugs are only unique within one podcast.
   */
  public async getEpisodeBySlugOrId(identifier: string, options?: { trackPlay?: boolean }): Promise<PodcastEpisode> {
    const qs = options?.trackPlay === false ? "?trackPlay=false" : "";
    return this.request<PodcastEpisode>(`/api/v1/episodes/${encodeURIComponent(identifier)}${qs}`);
  }

  /** Gets one episode of a podcast; each may be given by slug or id. Does not count a play. */
  public async getPodcastEpisode(podcastIdentifier: string, episodeIdentifier: string): Promise<PodcastEpisode> {
    return this.request<PodcastEpisode>(
      `/api/v1/podcasts/${encodeURIComponent(podcastIdentifier)}/episodes/${encodeURIComponent(episodeIdentifier)}`
    );
  }

  public getEpisodeAudioUrl(episodeId: string): string {
    return `${this.baseUrl}/api/v1/episodes/${encodeURIComponent(episodeId)}/audio`;
  }

  // ==========================================
  // AUDIO TRACKS
  // ==========================================

  public async getAudioTracks(params?: AudioFilterParams): Promise<{ items: AudioTrack[]; totalCount: number }> {
    const query = new URLSearchParams();
    if (params?.query) query.set("q", params.query);
    if (params?.genre) query.set("genre", params.genre);
    if (params?.page) query.set("page", params.page.toString());
    if (params?.pageSize) query.set("pageSize", params.pageSize.toString());

    const qs = query.toString() ? `?${query.toString()}` : "";
    return this.request<{ items: AudioTrack[]; totalCount: number }>(`/api/v1/audio${qs}`);
  }

  public async getAudioTrackById(id: string): Promise<AudioTrack> {
    return this.request<AudioTrack>(`/api/v1/audio/${encodeURIComponent(id)}`);
  }

  // ==========================================
  // LIVE RADIO
  // ==========================================

  public async getRadioStations(): Promise<RadioStation[]> {
    return this.request<RadioStation[]>("/api/v1/radio/stations");
  }

  public async getRadioStationBySlugOrId(identifier: string): Promise<RadioStation> {
    return this.request<RadioStation>(`/api/v1/radio/stations/${encodeURIComponent(identifier)}`);
  }

  // ==========================================
  // DIGITAL BOOKS & E-READER
  // ==========================================

  public async getBooks(params?: { genre?: string; query?: string; page?: number; pageSize?: number }): Promise<{ items: Book[]; totalCount: number }> {
    const query = new URLSearchParams();
    if (params?.genre) query.set("genre", params.genre);
    if (params?.query) query.set("q", params.query);
    if (params?.page) query.set("page", params.page.toString());
    if (params?.pageSize) query.set("pageSize", params.pageSize.toString());

    const qs = query.toString() ? `?${query.toString()}` : "";
    return this.request<{ items: Book[]; totalCount: number }>(`/api/v1/books${qs}`);
  }

  public async getBookBySlugOrId(identifier: string): Promise<Book> {
    return this.request<Book>(`/api/v1/books/${encodeURIComponent(identifier)}`);
  }

  public async getBookChapters(bookId: string): Promise<BookChapter[]> {
    return this.request<BookChapter[]>(`/api/v1/books/${encodeURIComponent(bookId)}/chapters`);
  }

  public async getBookChapterById(bookId: string, chapterId: string): Promise<BookChapter> {
    return this.request<BookChapter>(`/api/v1/books/${encodeURIComponent(bookId)}/chapters/${encodeURIComponent(chapterId)}`);
  }

  public async updateReadingProgress(bookId: string, body: { chapterNumber: number; percentage: number; lastPositionLocator?: string }): Promise<ReadingProgress> {
    return this.request<ReadingProgress>(`/api/v1/books/${encodeURIComponent(bookId)}/progress`, {
      method: "POST",
      body: JSON.stringify(body)
    });
  }

  public async getReadingProgress(bookId: string): Promise<ReadingProgress> {
    return this.request<ReadingProgress>(`/api/v1/books/${encodeURIComponent(bookId)}/progress`);
  }

  // ==========================================
  // CREATORS
  // ==========================================

  public async getCreators(params?: CreatorFilterParams): Promise<{ items: CreatorProfile[]; totalCount: number }> {
    const query = new URLSearchParams();
    if (params?.query) query.set("query", params.query);
    if (params?.isVerifiedOnly) query.set("isVerifiedOnly", "true");
    if (params?.page) query.set("page", params.page.toString());
    if (params?.pageSize) query.set("pageSize", params.pageSize.toString());

    const qs = query.toString() ? `?${query.toString()}` : "";
    return this.request<{ items: CreatorProfile[]; totalCount: number }>(`/api/v1/creators${qs}`);
  }

  public async getCreatorByUsername(username: string): Promise<CreatorProfile> {
    return this.request<CreatorProfile>(`/api/v1/creators/${encodeURIComponent(username)}`);
  }

  public async followCreator(creatorId: string): Promise<{ isFollowing: boolean; followerCount: number }> {
    return this.request<{ isFollowing: boolean; followerCount: number }>(`/api/v1/creators/${encodeURIComponent(creatorId)}/follow`, {
      method: "POST"
    });
  }

  public async unfollowCreator(creatorId: string): Promise<{ isFollowing: boolean; followerCount: number }> {
    return this.request<{ isFollowing: boolean; followerCount: number }>(`/api/v1/creators/${encodeURIComponent(creatorId)}/follow`, {
      method: "DELETE"
    });
  }

  public async exportCreatorData(): Promise<unknown> {
    return this.request<unknown>("/api/v1/creators/me/export");
  }

  // ==========================================
  // SEARCH & DISCOVERY
  // ==========================================

  public async search(query: string, type?: string, page = 1): Promise<SearchResult> {
    const q = new URLSearchParams({ q: query });
    if (type) q.set("type", type);
    if (page > 1) q.set("page", page.toString());
    return this.request<SearchResult>(`/api/v1/search?${q.toString()}`);
  }

  public async getHomeFeed(): Promise<HomeFeed> {
    return this.request<HomeFeed>("/api/v1/home");
  }

  public async getDiscoveryFeed(): Promise<DiscoveryFeed> {
    return this.request<DiscoveryFeed>("/api/v1/discovery");
  }

  public async getTrending(category?: string): Promise<TrendingItem[]> {
    const qs = category ? `?category=${encodeURIComponent(category)}` : "";
    return this.request<TrendingItem[]>(`/api/v1/trending${qs}`);
  }

  public async getRecommendations(): Promise<HomeFeed> {
    return this.request<HomeFeed>("/api/v1/recommendations");
  }

  // ==========================================
  // PLAYLISTS & SAVED CONTENT
  // ==========================================

  public async getPlaylists(): Promise<Playlist[]> {
    return this.request<Playlist[]>("/api/v1/playlists");
  }

  public async getPlaylistById(id: string): Promise<Playlist> {
    return this.request<Playlist>(`/api/v1/playlists/${encodeURIComponent(id)}`);
  }

  public async createPlaylist(body: { title: string; description?: string; isPublic?: boolean }): Promise<Playlist> {
    return this.request<Playlist>("/api/v1/playlists", {
      method: "POST",
      body: JSON.stringify(body)
    });
  }

  public async addPlaylistItem(playlistId: string, mediaId: string): Promise<Playlist> {
    return this.request<Playlist>(`/api/v1/playlists/${encodeURIComponent(playlistId)}/items`, {
      method: "POST",
      body: JSON.stringify({ mediaId })
    });
  }

  public async removePlaylistItem(playlistId: string, itemId: string): Promise<Playlist> {
    return this.request<Playlist>(`/api/v1/playlists/${encodeURIComponent(playlistId)}/items/${encodeURIComponent(itemId)}`, {
      method: "DELETE"
    });
  }

  public async getSavedItems(contentType?: ContentType, page = 1, pageSize = 20): Promise<{ items: SavedItem[]; totalCount: number }> {
    const query = new URLSearchParams();
    if (contentType) query.set("contentType", contentType);
    query.set("page", page.toString());
    query.set("pageSize", pageSize.toString());
    return this.request<{ items: SavedItem[]; totalCount: number }>(`/api/v1/saved?${query.toString()}`);
  }

  public async saveItem(body: { contentType: ContentType; contentId: string }): Promise<SavedItem> {
    return this.request<SavedItem>("/api/v1/saved", {
      method: "POST",
      body: JSON.stringify(body)
    });
  }

  public async removeSavedItem(id: string): Promise<void> {
    await this.request<void>(`/api/v1/saved/${encodeURIComponent(id)}`, {
      method: "DELETE"
    });
  }

  // ==========================================
  // NOTIFICATIONS
  // ==========================================

  public async getNotifications(page = 1, pageSize = 20): Promise<{ items: NotificationItem[]; unreadCount: number }> {
    return this.request<{ items: NotificationItem[]; unreadCount: number }>(`/api/v1/notifications?page=${page}&pageSize=${pageSize}`);
  }

  public async markNotificationRead(id: string): Promise<void> {
    await this.request<void>(`/api/v1/notifications/${encodeURIComponent(id)}/read`, {
      method: "PUT"
    });
  }

  public async markAllNotificationsRead(): Promise<void> {
    await this.request<void>("/api/v1/notifications/read-all", {
      method: "PUT"
    });
  }

  // ==========================================
  // PERSONALIZATION & DEVICES
  // ==========================================

  public async getUserPreferences(): Promise<UserPreferences> {
    return this.request<UserPreferences>("/api/v1/personalization/preferences");
  }

  public async updateUserPreferences(body: Partial<UserPreferences>): Promise<UserPreferences> {
    return this.request<UserPreferences>("/api/v1/personalization/preferences", {
      method: "PUT",
      body: JSON.stringify(body)
    });
  }

  public async getUserHistory(page = 1, pageSize = 20): Promise<{ items: UserHistoryItem[]; totalCount: number }> {
    return this.request<{ items: UserHistoryItem[]; totalCount: number }>(`/api/v1/personalization/history?page=${page}&pageSize=${pageSize}`);
  }

  public async getDevices(): Promise<DeviceSession[]> {
    return this.request<DeviceSession[]>("/api/v1/devices");
  }

  public async deviceHandoff(body: { targetDeviceId: string; mediaId: string; positionSeconds: number }): Promise<void> {
    await this.request<void>("/api/v1/devices/handoff", {
      method: "POST",
      body: JSON.stringify(body)
    });
  }

  // ==========================================
  // MONETIZATION & CONTENT ACCESS
  // ==========================================

  public async getSubscriptionPlans(): Promise<SubscriptionPlan[]> {
    return this.request<SubscriptionPlan[]>("/api/v1/subscriptions/plans");
  }

  public async getMySubscription(): Promise<UserSubscription | null> {
    return this.request<UserSubscription | null>("/api/v1/subscriptions/me");
  }

  public async checkContentAccess(contentId: string, contentType: ContentType): Promise<ContentAccessDecision> {
    return this.request<ContentAccessDecision>(`/api/v1/access/check?contentId=${encodeURIComponent(contentId)}&contentType=${encodeURIComponent(contentType)}`);
  }

  public async sendTip(body: { creatorId: string; amount: number; currency: string; message?: string }): Promise<{ transactionId: string; status: string }> {
    return this.request<{ transactionId: string; status: string }>("/api/v1/tips", {
      method: "POST",
      body: JSON.stringify(body)
    });
  }

  // ==========================================
  // ANALYTICS & STATUS
  // ==========================================

  public async sendPlaybackHeartbeat(body: { mediaId: string; positionSeconds: number; durationSeconds: number; isCompleted?: boolean }): Promise<void> {
    await this.request<void>("/api/v1/analytics/heartbeat", {
      method: "POST",
      body: JSON.stringify(body)
    });
  }

  public async trackAnalyticsEvent(body: { eventType: string; contentId?: string; metadata?: Record<string, unknown> }): Promise<void> {
    await this.request<void>("/api/v1/analytics/events", {
      method: "POST",
      body: JSON.stringify(body)
    });
  }

  public async getStatus(): Promise<ApiStatusDto> {
    return this.request<ApiStatusDto>("/api/v1/status");
  }

  // ==========================================
  // ADMINISTRATIVE & CMS API METHODS
  // ==========================================

  public async getPlatformStats(): Promise<PlatformStatsDto> {
    return this.request<PlatformStatsDto>("/api/v1/admin/stats");
  }

  public async getAuditLogs(page = 1, pageSize = 50): Promise<{ items: AuditLogDto[]; totalCount: number; page: number; pageSize: number }> {
    return this.request<{ items: AuditLogDto[]; totalCount: number; page: number; pageSize: number }>(
      `/api/v1/admin/audit-logs?page=${page}&pageSize=${pageSize}`
    );
  }

  public async getAdminUsers(params?: { query?: string; role?: string; status?: string; page?: number; pageSize?: number }): Promise<{ items: UserAdminDto[]; totalCount: number; page: number; pageSize: number }> {
    const searchParams = new URLSearchParams();
    if (params?.query) searchParams.append("query", params.query);
    if (params?.role) searchParams.append("role", params.role);
    if (params?.status) searchParams.append("status", params.status);
    if (params?.page) searchParams.append("page", params.page.toString());
    if (params?.pageSize) searchParams.append("pageSize", params.pageSize.toString());
    const query = searchParams.toString();
    return this.request<{ items: UserAdminDto[]; totalCount: number; page: number; pageSize: number }>(
      `/api/v1/admin/users${query ? `?${query}` : ""}`
    );
  }

  public async updateUserRole(userId: string, newRole: number): Promise<{ message: string }> {
    return this.request<{ message: string }>(`/api/v1/admin/users/${userId}/role`, {
      method: "PUT",
      body: JSON.stringify(newRole)
    });
  }

  public async moderateUserStatus(userId: string, request: UserModerationRequest): Promise<{ message: string }> {
    return this.request<{ message: string }>(`/api/v1/moderation/users/${userId}/status`, {
      method: "POST",
      body: JSON.stringify(request)
    });
  }

  public async getPendingVerifications(page = 1, pageSize = 20): Promise<{ items: CreatorProfile[]; totalCount: number; page: number; pageSize: number }> {
    return this.request<{ items: CreatorProfile[]; totalCount: number; page: number; pageSize: number }>(
      `/api/v1/admin/verification?page=${page}&pageSize=${pageSize}`
    );
  }

  public async verifyCreator(creatorId: string, notes?: string): Promise<{ success: boolean; message: string }> {
    return this.request<{ success: boolean; message: string }>(`/api/v1/admin/creators/${creatorId}/verify`, {
      method: "POST",
      body: JSON.stringify({ notes })
    });
  }

  public async rejectCreator(creatorId: string, notes?: string): Promise<{ success: boolean; message: string }> {
    return this.request<{ success: boolean; message: string }>(`/api/v1/admin/creators/${creatorId}/reject`, {
      method: "POST",
      body: JSON.stringify({ notes })
    });
  }

  public async setMonetizationApproval(creatorId: string, approved: boolean): Promise<{ creatorId: string; monetizationApproved: boolean; message: string }> {
    return this.request<{ creatorId: string; monetizationApproved: boolean; message: string }>(
      `/api/v1/admin/creators/${creatorId}/monetization-approval`,
      {
        method: "PUT",
        body: JSON.stringify({ approved })
      }
    );
  }

  public async getModerationReports(status?: string | number, page = 1, pageSize = 20): Promise<{ items: ContentReportDto[]; totalCount: number; page: number; pageSize: number }> {
    const searchParams = new URLSearchParams();
    if (status !== undefined && status !== "") searchParams.append("status", status.toString());
    searchParams.append("page", page.toString());
    searchParams.append("pageSize", pageSize.toString());
    return this.request<{ items: ContentReportDto[]; totalCount: number; page: number; pageSize: number }>(
      `/api/v1/admin/moderation?${searchParams.toString()}`
    );
  }

  public async resolveReport(reportId: string, request: ResolveReportRequest): Promise<{ message: string }> {
    return this.request<{ message: string }>(`/api/v1/admin/moderation/${reportId}/decision`, {
      method: "POST",
      body: JSON.stringify(request)
    });
  }

  public async getAdminMedia(params?: { query?: string; mediaType?: number | string; status?: number | string; page?: number; pageSize?: number }): Promise<{ items: AdminMediaItemDto[]; totalCount: number; page: number; pageSize: number }> {
    const searchParams = new URLSearchParams();
    if (params?.query) searchParams.append("query", params.query);
    if (params?.mediaType !== undefined && params.mediaType !== "") searchParams.append("mediaType", params.mediaType.toString());
    if (params?.status !== undefined && params.status !== "") searchParams.append("status", params.status.toString());
    if (params?.page) searchParams.append("page", params.page.toString());
    if (params?.pageSize) searchParams.append("pageSize", params.pageSize.toString());
    const query = searchParams.toString();
    return this.request<{ items: AdminMediaItemDto[]; totalCount: number; page: number; pageSize: number }>(
      `/api/v1/admin/media${query ? `?${query}` : ""}`
    );
  }

  public async getAdminMediaDetail(id: string): Promise<AdminMediaDetailDto> {
    return this.request<AdminMediaDetailDto>(`/api/v1/admin/media/${id}`);
  }

  public async reprocessMedia(id: string): Promise<{ success: boolean; jobId: string; message: string }> {
    return this.request<{ success: boolean; jobId: string; message: string }>(`/api/v1/admin/media/${id}/reprocess`, {
      method: "POST"
    });
  }

  public async cancelMediaProcessing(id: string): Promise<{ success: boolean; message: string }> {
    return this.request<{ success: boolean; message: string }>(`/api/v1/admin/media/${id}/cancel`, {
      method: "POST"
    });
  }

  public async deleteAdminMedia(id: string): Promise<void> {
    await this.request<void>(`/api/v1/admin/media/${id}`, {
      method: "DELETE"
    });
  }

  public async getMediaStorageAnalytics(): Promise<AdminStorageAnalyticsDto> {
    return this.request<AdminStorageAnalyticsDto>("/api/v1/admin/storage");
  }

  public async getJobStats(): Promise<JobStatsDto> {
    return this.request<JobStatsDto>("/api/v1/admin/jobs/stats");
  }

  public async getDeadLetterJobs(page = 1, pageSize = 50): Promise<DeadLetterJobDto[]> {
    return this.request<DeadLetterJobDto[]>(`/api/v1/admin/jobs/dead-letter?page=${page}&pageSize=${pageSize}`);
  }

  public async retryDeadLetterJob(jobId: string): Promise<{ message: string }> {
    return this.request<{ message: string }>(`/api/v1/admin/jobs/${jobId}/retry`, {
      method: "POST"
    });
  }

  public async getAdminSubscriptions(params?: { status?: number; creatorId?: string; limit?: number; offset?: number }): Promise<CreatorSubscriptionAdminDto[]> {
    const searchParams = new URLSearchParams();
    if (params?.status !== undefined) searchParams.append("status", params.status.toString());
    if (params?.creatorId) searchParams.append("creatorId", params.creatorId);
    if (params?.limit) searchParams.append("limit", params.limit.toString());
    if (params?.offset) searchParams.append("offset", params.offset.toString());
    const query = searchParams.toString();
    return this.request<CreatorSubscriptionAdminDto[]>(`/api/v1/admin/subscriptions${query ? `?${query}` : ""}`);
  }

  public async getAdminPayments(params?: { status?: number; creatorId?: string; limit?: number; offset?: number }): Promise<PaymentAdminDto[]> {
    const searchParams = new URLSearchParams();
    if (params?.status !== undefined) searchParams.append("status", params.status.toString());
    if (params?.creatorId) searchParams.append("creatorId", params.creatorId);
    if (params?.limit) searchParams.append("limit", params.limit.toString());
    if (params?.offset) searchParams.append("offset", params.offset.toString());
    const query = searchParams.toString();
    return this.request<PaymentAdminDto[]>(`/api/v1/admin/payments${query ? `?${query}` : ""}`);
  }

  public async getAdminPayouts(params?: { status?: number; creatorId?: string; limit?: number; offset?: number }): Promise<CreatorPayoutAdminDto[]> {
    const searchParams = new URLSearchParams();
    if (params?.status !== undefined) searchParams.append("status", params.status.toString());
    if (params?.creatorId) searchParams.append("creatorId", params.creatorId);
    if (params?.limit) searchParams.append("limit", params.limit.toString());
    if (params?.offset) searchParams.append("offset", params.offset.toString());
    const query = searchParams.toString();
    return this.request<CreatorPayoutAdminDto[]>(`/api/v1/admin/payouts${query ? `?${query}` : ""}`);
  }

  public async getAdminRevenueSummary(): Promise<RevenueSummaryDto> {
    return this.request<RevenueSummaryDto>("/api/v1/admin/creators/revenue");
  }

  public async getAdminPlatformAnalytics(): Promise<Record<string, unknown>> {
    return this.request<Record<string, unknown>>("/api/v1/admin/analytics");
  }

  public async getAdminDevelopers(page = 1, pageSize = 50): Promise<{ total: number; page: number; pageSize: number; items: DeveloperAccountAdminDto[] }> {
    return this.request<{ total: number; page: number; pageSize: number; items: DeveloperAccountAdminDto[] }>(
      `/api/v1/admin/developers?page=${page}&pageSize=${pageSize}`
    );
  }

  public async getAdminApplications(page = 1, pageSize = 50): Promise<{ total: number; page: number; pageSize: number; items: DeveloperAppAdminDto[] }> {
    return this.request<{ total: number; page: number; pageSize: number; items: DeveloperAppAdminDto[] }>(
      `/api/v1/admin/applications?page=${page}&pageSize=${pageSize}`
    );
  }

  public async getAdminApiUsage(page = 1, pageSize = 50): Promise<{ total: number; page: number; pageSize: number; items: ApiUsageEventDto[] }> {
    return this.request<{ total: number; page: number; pageSize: number; items: ApiUsageEventDto[] }>(
      `/api/v1/admin/api-usage?page=${page}&pageSize=${pageSize}`
    );
  }

  public async getPendingPartnerApplications(): Promise<PartnerApplicationDto[]> {
    return this.request<PartnerApplicationDto[]>("/api/v1/admin/partner-applications");
  }

  public async reviewPartnerApplication(id: string, request: { approved: boolean; rejectionReason?: string }): Promise<PartnerApplicationDto> {
    return this.request<PartnerApplicationDto>(`/api/v1/admin/partner-applications/${id}/review`, {
      method: "POST",
      body: JSON.stringify(request)
    });
  }

  public async suspendApplication(id: string, reason?: string): Promise<{ success: boolean; message: string }> {
    return this.request<{ success: boolean; message: string }>(`/api/v1/admin/applications/${id}/suspend`, {
      method: "POST",
      body: JSON.stringify({ reason })
    });
  }

  public async getSystemHealth(): Promise<SystemHealthDto> {
    return this.request<SystemHealthDto>("/health/ready");
  }

  public async reviewArticle(id: string, request: ReviewArticleRequest): Promise<Article> {
    return this.request<Article>(`/api/v1/news/${id}/review`, {
      method: "POST",
      body: JSON.stringify(request)
    });
  }

  public async createArticle(body: Record<string, unknown>): Promise<Article> {
    return this.request<Article>("/api/v1/news", {
      method: "POST",
      body: JSON.stringify(body)
    });
  }

  public async updateArticle(id: string, body: Record<string, unknown>): Promise<Article> {
    return this.request<Article>(`/api/v1/news/${id}`, {
      method: "PUT",
      body: JSON.stringify(body)
    });
  }

  public async deleteArticle(id: string): Promise<void> {
    await this.request<void>(`/api/v1/news/${id}`, {
      method: "DELETE"
    });
  }

  public async getFeaturedAdmin(): Promise<FeaturedContentDto[]> {
    return this.request<FeaturedContentDto[]>("/api/v1/admin/featured");
  }

  public async createFeatured(body: { contentType: string; contentId: string; position: number; startAtUtc?: string; endAtUtc?: string }): Promise<FeaturedContentDto> {
    return this.request<FeaturedContentDto>("/api/v1/admin/featured", {
      method: "POST",
      body: JSON.stringify(body)
    });
  }

  public async deleteFeatured(id: string): Promise<void> {
    await this.request<void>(`/api/v1/admin/featured/${id}`, {
      method: "DELETE"
    });
  }

  // ==========================================
  // WEBSITES (CMS-managed sites, e.g. DIRACO)
  // ==========================================

  /** Public: site settings (identity, navigation, footer, default SEO). */
  public async getSite(key: string, options: SiteReadOptions = {}): Promise<Site> {
    return this.request<Site>(`/api/v1/sites/${encodeURIComponent(key)}${siteLangQuery(options)}`);
  }

  /** Public: published pages of a site. */
  public async getSitePages(key: string, options: SiteReadOptions = {}): Promise<SitePageSummary[]> {
    return this.request<SitePageSummary[]>(`/api/v1/sites/${encodeURIComponent(key)}/pages${siteLangQuery(options)}`);
  }

  /** Public: a published page by slug, e.g. "home" or "corporate/governance". */
  public async getSitePage(key: string, slug: string, options: SiteReadOptions = {}): Promise<SitePage> {
    const path = slug.split("/").filter(Boolean).map(encodeURIComponent).join("/");
    return this.request<SitePage>(`/api/v1/sites/${encodeURIComponent(key)}/pages/${path}${siteLangQuery(options)}`);
  }

  /** Public: published entries of a collection. */
  public async getSiteEntries(key: string, params: { collection?: string; featured?: boolean; limit?: number } & SiteReadOptions = {}): Promise<SiteEntry[]> {
    const query = new URLSearchParams();
    if (params.collection) query.set("collection", params.collection);
    if (params.featured) query.set("featured", "true");
    if (params.limit) query.set("limit", String(params.limit));
    if (params.lang && params.lang !== "en") query.set("lang", params.lang);
    const qs = query.toString() ? `?${query.toString()}` : "";
    return this.request<SiteEntry[]>(`/api/v1/sites/${encodeURIComponent(key)}/entries${qs}`);
  }

  /** Public: a published entry by collection and slug. */
  public async getSiteEntry(key: string, collection: string, slug: string, options: SiteReadOptions = {}): Promise<SiteEntry> {
    return this.request<SiteEntry>(`/api/v1/sites/${encodeURIComponent(key)}/entries/${encodeURIComponent(collection)}/${encodeURIComponent(slug)}${siteLangQuery(options)}`);
  }

  /** Admin: all sites. */
  public async getSitesAdmin(): Promise<Site[]> {
    return this.request<Site[]>("/api/v1/admin/sites");
  }

  /** Admin: one site's settings. */
  public async getSiteAdmin(key: string): Promise<Site> {
    return this.request<Site>(`/api/v1/admin/sites/${encodeURIComponent(key)}`);
  }

  /**
   * Admin: upload an image (JPEG, PNG, WebP or GIF, up to 10 MB) for a site.
   * Returns the public address to use as an image on pages, items or the site settings.
   */
  public async uploadSiteImage(key: string, file: Blob, fileName = "image"): Promise<{ url: string }> {
    const form = new FormData();
    form.append("file", file, fileName);
    return this.request<{ url: string }>(`/api/v1/admin/sites/${encodeURIComponent(key)}/images`, { method: "POST", body: form });
  }

  /** Admin: create or update a site's settings. */
  public async saveSite(key: string, body: SiteInput): Promise<Site> {
    return this.request<Site>(`/api/v1/admin/sites/${encodeURIComponent(key)}`, {
      method: "PUT",
      body: JSON.stringify(body)
    });
  }

  /** Admin: all pages of a site, drafts included. */
  public async getSitePagesAdmin(key: string): Promise<SitePageSummary[]> {
    return this.request<SitePageSummary[]>(`/api/v1/admin/sites/${encodeURIComponent(key)}/pages`);
  }

  public async getSitePageAdmin(key: string, id: string): Promise<SitePage> {
    return this.request<SitePage>(`/api/v1/admin/sites/${encodeURIComponent(key)}/pages/${encodeURIComponent(id)}`);
  }

  /** Admin: create a page (no id) or update one (with id). */
  public async saveSitePage(key: string, body: SitePageInput, id?: string): Promise<SitePage> {
    const base = `/api/v1/admin/sites/${encodeURIComponent(key)}/pages`;
    return this.request<SitePage>(id ? `${base}/${encodeURIComponent(id)}` : base, {
      method: id ? "PUT" : "POST",
      body: JSON.stringify(body)
    });
  }

  public async deleteSitePage(key: string, id: string): Promise<void> {
    await this.request<void>(`/api/v1/admin/sites/${encodeURIComponent(key)}/pages/${encodeURIComponent(id)}`, {
      method: "DELETE"
    });
  }

  /** Admin: number of entries per collection. */
  public async getSiteCollectionsAdmin(key: string): Promise<SiteCollectionCount[]> {
    return this.request<SiteCollectionCount[]>(`/api/v1/admin/sites/${encodeURIComponent(key)}/collections`);
  }

  /** Admin: entries of a collection, drafts included. */
  public async getSiteEntriesAdmin(key: string, collection?: string): Promise<SiteEntry[]> {
    const qs = collection ? `?collection=${encodeURIComponent(collection)}` : "";
    return this.request<SiteEntry[]>(`/api/v1/admin/sites/${encodeURIComponent(key)}/entries${qs}`);
  }

  public async getSiteEntryAdmin(key: string, id: string): Promise<SiteEntry> {
    return this.request<SiteEntry>(`/api/v1/admin/sites/${encodeURIComponent(key)}/entries/${encodeURIComponent(id)}`);
  }

  /** Admin: create an entry (no id) or update one (with id). */
  public async saveSiteEntry(key: string, body: SiteEntryInput, id?: string): Promise<SiteEntry> {
    const base = `/api/v1/admin/sites/${encodeURIComponent(key)}/entries`;
    return this.request<SiteEntry>(id ? `${base}/${encodeURIComponent(id)}` : base, {
      method: id ? "PUT" : "POST",
      body: JSON.stringify(body)
    });
  }

  public async deleteSiteEntry(key: string, id: string): Promise<void> {
    await this.request<void>(`/api/v1/admin/sites/${encodeURIComponent(key)}/entries/${encodeURIComponent(id)}`, {
      method: "DELETE"
    });
  }
}

/** "?lang=ar" for a translated read; nothing for English. */
function siteLangQuery(options: SiteReadOptions): string {
  return options.lang && options.lang !== "en" ? `?lang=${encodeURIComponent(options.lang)}` : "";
}
