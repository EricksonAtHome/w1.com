namespace ArabicDiraco.Domain.Enums;

public enum UserRole
{
    User = 0,
    Creator = 1,
    Journalist = 2,
    Editor = 3,
    Moderator = 4,
    Admin = 5,
    SuperAdmin = 6
}

public enum UserStatus
{
    Active = 0,
    Suspended = 1,
    Banned = 2
}

public enum ContentPublishStatus
{
    Draft = 0,
    Submitted = 1,
    UnderReview = 2,
    EditorReview = 2,
    Approved = 3,
    Published = 4,
    Archived = 5,
    Scheduled = 6,
    Updated = 7
}

public enum Visibility
{
    Public = 0,
    Unlisted = 1,
    Private = 2
}

public enum VerificationStatus
{
    None = 0,
    Pending = 1,
    Verified = 2,
    Rejected = 3
}

public enum CommentStatus
{
    Visible = 0,
    Pending = 1,
    Removed = 2,
    Hidden = 3
}

public enum FollowTargetType
{
    Creator = 0,
    Podcast = 1,
    RadioStation = 2
}

public enum MediaType
{
    Audio = 0,
    Image = 1,
    Video = 2,
    Document = 3,
    Epub = 4,
    Pdf = 5,
    Book = 6
}

public enum MediaStatus
{
    Uploading = 0,
    Uploaded = 1,
    Processing = 2,
    Ready = 3,
    Failed = 4,
    Deleted = 5
}

public enum ProcessingStatus
{
    Pending = 0,
    Processing = 1,
    Ready = 2,
    Failed = 3
}

public enum ModerationStatus
{
    Pending = 0,
    Reviewing = 1,
    Approved = 2,
    Rejected = 3,
    Removed = 4
}

public enum ReportReason
{
    Spam = 0,
    Harassment = 1,
    HateSpeech = 2,
    Copyright = 3,
    Inappropriate = 4,
    Misinformation = 5,
    Other = 6,
    IllegalContent = 7
}

public enum ContentType
{
    Article = 0,
    NewsArticle = 0,
    UserArticle = 1,
    Podcast = 2,
    PodcastEpisode = 3,
    AudioTrack = 4,
    RadioStation = 5,
    Book = 6,
    Comment = 7,
    Playlist = 8,
    Collection = 9,
    User = 10
}

public enum AudioType
{
    Music = 0,
    Podcast = 1,
    Interview = 2,
    Audiobook = 3,
    NewsAudio = 4,
    Other = 5
}

public enum AnalyticsEventType
{
    ArticleView = 0,
    PodcastPlay = 1,
    AudioPlay = 2,
    BookRead = 3,
    RadioListen = 4
}

public enum NotificationType
{
    NewEpisode = 0,
    NewPost = 1,
    CommentReply = 2,
    ContentLike = 3,
    ModerationUpdate = 4,
    SecurityAlert = 5,
    SystemAnnouncement = 6,
    NewFollower = 7,
    VerificationResult = 8,
    BreakingNews = 9,
    SubscriptionEvent = 10,
    CreatorUpdate = 11,
    ModerationResult = 12
}

public enum JobType
{
    MEDIA_METADATA = 0,
    AUDIO_TRANSCODE = 1,
    AUDIO_HLS = 2,
    IMAGE_PROCESSING = 3,
    VIDEO_METADATA = 4,
    VIDEO_TRANSCODE = 5,
    VIDEO_HLS = 6,
    THUMBNAIL_GENERATION = 7,
    CLEANUP = 8
}

public enum JobStatus
{
    QUEUED = 0,
    PROCESSING = 1,
    COMPLETED = 2,
    FAILED = 3,
    CANCELLED = 4,
    RETRYABLE = 5,
    DEAD_LETTER = 6,
    FAILED_PERMANENTLY = 7
}

public enum JobPriority
{
    LOW = 0,
    NORMAL = 1,
    HIGH = 2,
    CRITICAL = 3
}

public enum AbuseEventType
{
    ExcessiveUploads = 0,
    ExcessiveComments = 1,
    RepeatedFailedLogins = 2,
    SpamFollows = 3,
    SpamLikes = 4,
    SuspiciousApiActivity = 5,
    ReportAbuse = 6
}

public enum StreamingProtocol
{
    HLS = 0,
    DASH = 1
}

public enum ContentAccessTier
{
    Free = 0,
    SubscriberOnly = 1,
    Premium = 2
}

public enum DeviceType
{
    Web = 0,
    Ios = 1,
    Android = 2,
    Desktop = 3,
    Tv = 4
}

public enum SubscriptionStatus
{
    Trial = 0,
    Active = 1,
    PastDue = 2,
    Cancelled = 3,
    Expired = 4
}

public enum EntitlementSource
{
    Purchase = 0,
    Subscription = 1,
    Admin = 2,
    Promotion = 3
}

public enum PaymentStatus
{
    Pending = 0,
    Authorized = 1,
    Paid = 2,
    Failed = 3,
    Refunded = 4,
    Cancelled = 5
}

public enum TransactionType
{
    Charge = 0,
    Refund = 1,
    Fee = 2,
    Payout = 3,
    Adjustment = 4
}

public enum EarningSource
{
    Subscription = 0,
    Purchase = 1,
    Donation = 2,
    Other = 3
}

public enum PayoutStatus
{
    Pending = 0,
    Processing = 1,
    Paid = 2,
    Failed = 3
}

public enum RecommendationEventType
{
    Viewed = 0,
    Played = 1,
    Completed = 2,
    Skipped = 3,
    Liked = 4,
    Saved = 5,
    Followed = 6,
    Opened = 7,
    Dismissed = 8
}

public enum ContentAccessReason
{
    Free = 0,
    Subscription = 1,
    Purchase = 2,
    Promotion = 3,
    Owner = 4,
    Admin = 5,
    NotAuthorized = 6
}

