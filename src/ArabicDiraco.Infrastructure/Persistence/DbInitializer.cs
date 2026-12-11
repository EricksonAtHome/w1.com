using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Infrastructure.Persistence;

public static class DbInitializer
{
    public static async Task SeedAsync(ArabicDiracoDbContext db, IPasswordHasher hasher)
    {
        if (await db.Users.AnyAsync())
            return;

        var defaultPasswordHash = hasher.HashPassword("ArabicDiracoPlatform2025!");

        // 1. Users & Roles
        var superAdmin = new User
        {
            Email = "superadmin@diraco.com",
            Username = "superadmin",
            DisplayName = "Super Admin",
            PasswordHash = defaultPasswordHash,
            Role = UserRole.SuperAdmin,
            Status = UserStatus.Active,
            EmailConfirmed = true
        };

        var admin = new User
        {
            Email = "admin@diraco.com",
            Username = "admin",
            DisplayName = "Arabic Diraco Administrator",
            PasswordHash = defaultPasswordHash,
            Role = UserRole.Admin,
            Status = UserStatus.Active,
            EmailConfirmed = true
        };

        var editor = new User
        {
            Email = "editor@diraco.com",
            Username = "chief_editor",
            DisplayName = "Editorial Director",
            PasswordHash = defaultPasswordHash,
            Role = UserRole.Editor,
            Status = UserStatus.Active,
            EmailConfirmed = true
        };

        var journalist = new User
        {
            Email = "journalist@diraco.com",
            Username = "sarah_journalist",
            DisplayName = "Sarah Jenkins",
            Bio = "Senior Investigative Reporter at Arabic Diraco Media",
            AvatarUrl = "https://images.unsplash.com/photo-1534528741775-53994a69daeb?auto=format&fit=crop&w=400&q=80",
            PasswordHash = defaultPasswordHash,
            Role = UserRole.Journalist,
            Status = UserStatus.Active,
            EmailConfirmed = true
        };

        var creator = new User
        {
            Email = "creator@diraco.com",
            Username = "alex_sound",
            DisplayName = "Alex Vance",
            Bio = "Independent Electronic & Ambient Producer, Podcast Host",
            AvatarUrl = "https://images.unsplash.com/photo-1507003211169-0a1dd7228f2d?auto=format&fit=crop&w=400&q=80",
            PasswordHash = defaultPasswordHash,
            Role = UserRole.Creator,
            Status = UserStatus.Active,
            EmailConfirmed = true
        };

        var regularUser = new User
        {
            Email = "listener@diraco.com",
            Username = "music_fan",
            DisplayName = "David Miller",
            Bio = "Avid listener and reader.",
            PasswordHash = defaultPasswordHash,
            Role = UserRole.User,
            Status = UserStatus.Active,
            EmailConfirmed = true
        };

        var creator2 = new User
        {
            Email = "alex@diraco.com",
            Username = "alex_creator",
            DisplayName = "Alex Creator",
            Bio = "Electronic producer and sound designer.",
            PasswordHash = defaultPasswordHash,
            Role = UserRole.Creator,
            Status = UserStatus.Active,
            EmailConfirmed = true
        };

        var user1 = new User
        {
            Email = "user1@diraco.com",
            Username = "user1",
            DisplayName = "Test User One",
            PasswordHash = defaultPasswordHash,
            Role = UserRole.User,
            Status = UserStatus.Active,
            EmailConfirmed = true
        };

        var user2 = new User
        {
            Email = "user2@diraco.com",
            Username = "user2",
            DisplayName = "Test User Two",
            PasswordHash = defaultPasswordHash,
            Role = UserRole.User,
            Status = UserStatus.Active,
            EmailConfirmed = true
        };

        var creator1 = new User
        {
            Email = "creator1@diraco.com",
            Username = "creator1",
            DisplayName = "Creator One",
            PasswordHash = defaultPasswordHash,
            Role = UserRole.Creator,
            Status = UserStatus.Active,
            EmailConfirmed = true
        };

        var testCreator2 = new User
        {
            Email = "creator2@diraco.com",
            Username = "creator2",
            DisplayName = "Creator Two",
            PasswordHash = defaultPasswordHash,
            Role = UserRole.Creator,
            Status = UserStatus.Active,
            EmailConfirmed = true
        };

        var moderator = new User
        {
            Email = "moderator@diraco.com",
            Username = "moderator",
            DisplayName = "Content Moderator",
            PasswordHash = defaultPasswordHash,
            Role = UserRole.Admin,
            Status = UserStatus.Active,
            EmailConfirmed = true
        };

        db.Users.AddRange(superAdmin, admin, editor, journalist, creator, creator2, regularUser, user1, user2, creator1, testCreator2, moderator);
        await db.SaveChangesAsync();

        // 2. Creator Profiles
        var journalistProfile = new CreatorProfile
        {
            UserId = journalist.Id,
            Handle = "sarahjenkins",
            DisplayName = "Sarah Jenkins",
            Username = "sarahjenkins",
            Bio = "Investigative journalist uncovering technology, policy, and global media shifts.",
            IsVerified = true,
            FollowerCount = 1420,
            TotalViews = 38200
        };

        var creatorProfile = new CreatorProfile
        {
            UserId = creator.Id,
            Handle = "alexvance",
            DisplayName = "Alex Vance",
            Username = "alexvance",
            Bio = "Sound designer, composer and producer exploring generative audio and deep conversations.",
            Website = "https://alexvance.audio",
            IsVerified = true,
            FollowerCount = 3890,
            TotalPlays = 142500,
            TotalViews = 51200,
            SubscriptionsEnabled = true,
            PaidContentEnabled = true,
            DonationEnabled = true,
            DefaultSubscriptionPrice = 4.99m,
            Currency = "EUR",
            MonetizationApprovedByAdmin = true,
            SubscriberCount = 120,
            TotalRevenue = 598.80m
        };


        var creator1Profile = new CreatorProfile
        {
            UserId = creator1.Id,
            Handle = "creator1",
            DisplayName = "Creator One",
            Username = "creator1",
            Bio = "Independent creator on Arabic Diraco",
            IsVerified = false
        };

        var creator2Profile = new CreatorProfile
        {
            UserId = testCreator2.Id,
            Handle = "creator2",
            DisplayName = "Creator Two",
            Username = "creator2",
            Bio = "Audio and podcast producer",
            IsVerified = false
        };

        db.CreatorProfiles.AddRange(journalistProfile, creatorProfile, creator1Profile, creator2Profile);

        // 3. Categories
        var catNews = new Category { Name = "News & Politics", Slug = "news-politics", Description = "Global reporting and investigative journalism", SortOrder = 1 };
        var catTech = new Category { Name = "Technology", Slug = "technology", Description = "Emerging tech, computing, and digital frontiers", SortOrder = 2 };
        var catCulture = new Category { Name = "Culture & Arts", Slug = "culture-arts", Description = "Cinema, literature, philosophy and modern society", SortOrder = 3 };
        var catMusic = new Category { Name = "Music & Sound", Slug = "music-sound", Description = "Original tracks, sonic explorations, and audio mixes", SortOrder = 4 };
        var catScience = new Category { Name = "Science & Space", Slug = "science-space", Description = "Frontiers of cosmology, biology, and scientific discovery", SortOrder = 5 };

        db.Categories.AddRange(catNews, catTech, catCulture, catMusic, catScience);

        // 4. Tags
        var tagAi = new Tag { Name = "Artificial Intelligence", Slug = "artificial-intelligence", UsageCount = 12 };
        var tagAudio = new Tag { Name = "Audio Production", Slug = "audio-production", UsageCount = 8 };
        var tagBreaking = new Tag { Name = "Breaking", Slug = "breaking", UsageCount = 5 };
        var tagInvestigation = new Tag { Name = "Investigation", Slug = "investigation", UsageCount = 9 };
        var tagFuture = new Tag { Name = "Future Trends", Slug = "future-trends", UsageCount = 15 };

        db.Tags.AddRange(tagAi, tagAudio, tagBreaking, tagInvestigation, tagFuture);
        await db.SaveChangesAsync();

        // 5. Articles
        var breakingArticle = new Article
        {
            Title = "Global Coalition Unveils Next-Generation Clean Energy Consensus",
            Slug = "global-coalition-unveils-next-gen-clean-energy-consensus",
            Summary = "World delegates reach historic agreement on next-decade carbon targets and decentralised power grids.",
            Content = "Delegates representing over 90 sovereign states have ratified a unified roadmap prioritizing decentralized renewable microgrids, sovereign battery reserve standards, and accelerated deployment of fusion prototyping. The treaty marks the most comprehensive multilateral energy accord of the decade.",
            CoverImageUrl = "https://images.unsplash.com/photo-1473341304170-971dccb5ac1e?auto=format&fit=crop&w=1200&q=80",
            AudioVersionUrl = "/api/v1/audio/samples/news_brief_01.mp3",
            Publisher = "Arabic Diraco World News",
            AuthorId = journalist.Id,
            Status = ContentPublishStatus.Published,
            IsBreakingNews = true,
            BreakingNewsStartedAtUtc = DateTime.UtcNow.AddHours(-2),
            BreakingNewsEndedAtUtc = DateTime.UtcNow.AddHours(22),
            IsFeatured = true,
            IsProfessionalNews = true,
            PublishedAtUtc = DateTime.UtcNow.AddHours(-2),
            ViewCount = 18420,
            LikeCount = 943,
            CommentCount = 87
        };

        var techArticle = new Article
        {
            Title = "The Quantum Co-Processor Revolution in Modern Signal Processing",
            Slug = "quantum-coprocessor-revolution-signal-processing",
            Summary = "How ultra-low power neuromorphic chips are transforming audio decoding, speech synthesis, and real-time streaming.",
            Content = "Signal engineering is witnessing a sea-change as hybrid silicon architectures integrate localized neuromorphic accelerators capable of processing raw acoustic streams in microseconds without latency penalties. Consumer hardware can now reconstruct lossless multidimensional acoustics directly on-device.",
            CoverImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?auto=format&fit=crop&w=1200&q=80",
            Publisher = "Arabic Diraco Tech Dispatch",
            AuthorId = journalist.Id,
            Status = ContentPublishStatus.Published,
            IsBreakingNews = false,
            IsFeatured = true,
            IsProfessionalNews = true,
            PublishedAtUtc = DateTime.UtcNow.AddDays(-1),
            ViewCount = 12100,
            LikeCount = 765,
            CommentCount = 42
        };

        db.Articles.AddRange(breakingArticle, techArticle);
        await db.SaveChangesAsync();

        db.ArticleCategories.Add(new ArticleCategory { ArticleId = breakingArticle.Id, CategoryId = catNews.Id });
        db.ArticleCategories.Add(new ArticleCategory { ArticleId = techArticle.Id, CategoryId = catTech.Id });
        db.ArticleTags.Add(new ArticleTag { ArticleId = breakingArticle.Id, TagId = tagBreaking.Id });
        db.ArticleTags.Add(new ArticleTag { ArticleId = techArticle.Id, TagId = tagAi.Id });

        // 6. Podcasts & Episodes
        var podcast1 = new Podcast
        {
            Title = "Arabic Diraco Global Dispatch",
            Slug = "arabicdiraco-global-dispatch",
            Description = "In-depth analysis of worldwide geopolitical transitions, investigative stories, and cultural dialogues with leaders and journalists.",
            CoverImageUrl = "https://images.unsplash.com/photo-1590602847861-f357a9332bbc?auto=format&fit=crop&w=800&q=80",
            Language = "en",
            AuthorName = "Arabic Diraco Editorial Bureau",
            Category = "News",
            SubCategory = "World News",
            CreatorId = journalist.Id,
            SubscriberCount = 8420,
            TotalEpisodes = 2
        };

        var podcast2 = new Podcast
        {
            Title = "The Sonic Horizon",
            Slug = "the-sonic-horizon",
            Description = "Exploring synthetic soundscapes, modular synthesis, and the intersection of human creativity with digital instruments.",
            CoverImageUrl = "https://images.unsplash.com/photo-1511671782779-c97d3d27a1d4?auto=format&fit=crop&w=800&q=80",
            Language = "en",
            AuthorName = "Alex Vance",
            Category = "Music",
            SubCategory = "Electronic",
            CreatorId = creator.Id,
            SubscriberCount = 12900,
            TotalEpisodes = 2
        };

        db.Podcasts.AddRange(podcast1, podcast2);
        await db.SaveChangesAsync();

        var ep1 = new PodcastEpisode
        {
            PodcastId = podcast1.Id,
            Title = "Episode 1: The New Architecture of Global Grid Systems",
            Slug = "ep1-new-architecture-global-grids",
            Description = "Sarah Jenkins speaks with energy architects regarding decentralized sovereign power networks.",
            AudioFileUrl = "https://cdn.diraco.com/audio/episodes/dispatch_ep01.mp3",
            StreamingUrl = "/api/v1/audio/stream/dispatch_ep01",
            EpisodeNumber = 1,
            SeasonNumber = 1,
            DurationSeconds = 2410,
            FileSizeBytes = 38500000,
            Status = ContentPublishStatus.Published,
            PublishedAtUtc = DateTime.UtcNow.AddDays(-3),
            Hosts = "Sarah Jenkins",
            Guests = "Dr. Elena Rostova",
            PlayCount = 4210,
            LikeCount = 312
        };

        var ep2 = new PodcastEpisode
        {
            PodcastId = podcast2.Id,
            Title = "Episode 1: Generative Acoustics and Analog Resonance",
            Slug = "ep1-generative-acoustics-analog-resonance",
            Description = "An immersive journey into non-repeating harmonic synthesis and hardware oscillators.",
            AudioFileUrl = "https://cdn.diraco.com/audio/episodes/horizon_ep01.mp3",
            StreamingUrl = "/api/v1/audio/stream/horizon_ep01",
            EpisodeNumber = 1,
            SeasonNumber = 1,
            DurationSeconds = 3150,
            FileSizeBytes = 50200000,
            Status = ContentPublishStatus.Published,
            PublishedAtUtc = DateTime.UtcNow.AddDays(-2),
            Hosts = "Alex Vance",
            PlayCount = 9820,
            LikeCount = 890
        };

        db.PodcastEpisodes.AddRange(ep1, ep2);

        // 7. Audio Tracks (SoundCloud-like)
        var track1 = new AudioTrack
        {
            Title = "Luminescence (Original Ambient Mix)",
            Slug = "luminescence-original-ambient-mix",
            Description = "Atmospheric synth pad arrangement recorded at 432Hz with tape degradation effects.",
            ArtworkUrl = "https://images.unsplash.com/photo-1514525253161-7a46d19cd819?auto=format&fit=crop&w=800&q=80",
            CreatorId = creator.Id,
            AudioFileUrl = "https://cdn.diraco.com/audio/tracks/luminescence.mp3",
            StreamingUrl = "/api/v1/audio/stream/luminescence",
            DurationSeconds = 348,
            Genre = "Ambient",
            AudioType = AudioType.Music,
            Visibility = Visibility.Public,
            Status = ContentPublishStatus.Published,
            WaveformDataJson = "[0.12, 0.25, 0.45, 0.78, 0.92, 0.65, 0.81, 0.54, 0.32, 0.45, 0.67, 0.88, 0.95, 0.73, 0.42, 0.20]",
            PlayCount = 28400,
            LikeCount = 2190,
            CommentCount = 143
        };

        var track2 = new AudioTrack
        {
            Title = "Field Recording: Nordic Coast Winds & Ice Fractures",
            Slug = "nordic-coast-winds-ice-fractures",
            Description = "Binaural hydrophone and contact mic recording captured in northern Tromsø.",
            ArtworkUrl = "https://images.unsplash.com/photo-1517411032315-54ef2cb783bb?auto=format&fit=crop&w=800&q=80",
            CreatorId = creator.Id,
            AudioFileUrl = "https://cdn.diraco.com/audio/tracks/nordic_winds.mp3",
            StreamingUrl = "/api/v1/audio/stream/nordic_winds",
            DurationSeconds = 520,
            Genre = "Field Recording",
            AudioType = AudioType.Music,
            Visibility = Visibility.Public,
            Status = ContentPublishStatus.Published,
            WaveformDataJson = "[0.05, 0.18, 0.30, 0.42, 0.35, 0.60, 0.75, 0.40, 0.28, 0.50, 0.62, 0.48, 0.35, 0.20]",
            PlayCount = 15300,
            LikeCount = 1120,
            CommentCount = 89
        };

        db.AudioTracks.AddRange(track1, track2);

        // 8. Radio Stations & Schedules
        var station1 = new RadioStation
        {
            Name = "Arabic Diraco World News Radio",
            Slug = "arabicdiraco-world-news-radio",
            Description = "24/7 commercial-free live international news, editorial briefings, and global correspondence.",
            ArtworkUrl = "https://images.unsplash.com/photo-1498050108023-c5249f4df085?auto=format&fit=crop&w=800&q=80",
            StreamUrl = "https://stream.diraco.com/live/world-news.m3u8",
            Genre = "News & Talk",
            Country = "Global",
            Language = "en",
            IsActive = true,
            IsLive = true,
            CurrentProgramTitle = "The Hourly World Report",
            CurrentProgramDescription = "Live correspondence from bureaus in London, Tokyo, and New York.",
            CurrentTrackTitle = "Correspondent Briefing",
            CurrentArtistName = "Arabic Diraco News Desk",
            ListenersCount = 3840
        };

        var station2 = new RadioStation
        {
            Name = "Arabic Diraco Indie & Electronic Lounge",
            Slug = "arabicdiraco-indie-electronic-lounge",
            Description = "Continuous curation of downtempo, underground electronica, ambient, and modern indie productions.",
            ArtworkUrl = "https://images.unsplash.com/photo-1470225620780-dba8ba36b745?auto=format&fit=crop&w=800&q=80",
            StreamUrl = "https://stream.diraco.com/live/indie-lounge.m3u8",
            Genre = "Electronic",
            Country = "Global",
            Language = "en",
            IsActive = true,
            IsLive = true,
            CurrentProgramTitle = "Deep Resonance Hours",
            CurrentProgramDescription = "Continuous smooth transitions curated by resident selectors.",
            CurrentTrackTitle = "Astral Drift",
            CurrentArtistName = "Komorebi Duo",
            ListenersCount = 5910
        };

        db.RadioStations.AddRange(station1, station2);
        await db.SaveChangesAsync();

        db.RadioScheduleItems.Add(new RadioScheduleItem
        {
            StationId = station1.Id,
            DayOfWeek = DayOfWeek.Monday,
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(10, 0, 0),
            ShowTitle = "Morning Global Brief",
            ShowDescription = "Daily macro recap of markets, political developments, and key headlines.",
            HostName = "Sarah Jenkins"
        });

        // 9. Digital Books & Chapters
        var book1 = new Book
        {
            Title = "The Architecture of Decentralized Information",
            Slug = "architecture-decentralized-information",
            Description = "A foundational treatise on distributed media protocols, peer-to-peer verification, and the preservation of historical consensus.",
            AuthorNames = "Marcus Vance & Dr. K. Holst",
            Publisher = "Arabic Diraco Academic Press",
            CoverImageUrl = "https://images.unsplash.com/photo-1544716278-ca5e3f4abd8c?auto=format&fit=crop&w=800&q=80",
            Language = "en",
            PublicationDate = new DateTime(2024, 11, 15, 0, 0, 0, DateTimeKind.Utc),
            Isbn = "978-0-123456-78-9",
            Genre = "Technology & Society",
            Format = MediaType.Epub,
            TotalChapters = 2,
            EstimatedReadingTimeMinutes = 45,
            ReadCount = 3410,
            LikeCount = 428
        };

        db.Books.Add(book1);
        await db.SaveChangesAsync();

        var ch1 = new BookChapter
        {
            BookId = book1.Id,
            ChapterNumber = 1,
            Title = "Chapter 1: The Fragmentation of the Public Square",
            Content = "Throughout human history, media distribution was characterized by physical constraints: printing presses, broadcast antennas, and physical conduits. The transition to digital platforms dismantled distribution costs while concentrating algorithmic curation within closed corporate silos. This chapter examines the structural mechanics of informational fragmentation.",
            WordCount = 1200,
            EstimatedReadingTimeMinutes = 6
        };

        var ch2 = new BookChapter
        {
            BookId = book1.Id,
            ChapterNumber = 2,
            Title = "Chapter 2: Cryptographic Provenance and Open Ledgers",
            Content = "To counteract misinformation without restoring monopolistic gatekeepers, content distribution networks require tamper-evident provenance mechanisms. By attaching immutable cryptographic signatures to journalistic artifacts at creation time, readers can independently verify source authenticity.",
            WordCount = 1450,
            EstimatedReadingTimeMinutes = 7
        };

        db.BookChapters.AddRange(ch1, ch2);

        // 10. Sample Reading Progress
        db.ReadingProgresses.Add(new ReadingProgress
        {
            UserId = regularUser.Id,
            BookId = book1.Id,
            ChapterId = ch1.Id,
            PositionLocator = "epubcfi(/6/4[chap01]!/4/2/10)",
            Percentage = 45.0m,
            LastReadAtUtc = DateTime.UtcNow.AddHours(-5)
        });

        // 11. Playlists & Collections
        var playlist = new Playlist
        {
            UserId = creator.Id,
            Title = "Deep Focus & Study Ambient",
            Description = "Instrumental soundscapes and atmospheric textures designed for prolonged concentration.",
            CoverImageUrl = "https://images.unsplash.com/photo-1506744038136-46273834b3fb?auto=format&fit=crop&w=800&q=80",
            IsPublic = true
        };
        db.Playlists.Add(playlist);
        await db.SaveChangesAsync();

        db.PlaylistItems.Add(new PlaylistItem { PlaylistId = playlist.Id, ContentType = ContentType.AudioTrack, ContentId = track1.Id, SortOrder = 1 });
        db.PlaylistItems.Add(new PlaylistItem { PlaylistId = playlist.Id, ContentType = ContentType.AudioTrack, ContentId = track2.Id, SortOrder = 2 });

        var collection = new Collection
        {
            UserId = editor.Id,
            Title = "Arabic Diraco Editorial Essentials: Issue 01",
            Description = "Curated multi-format media package: premier investigative article, podcast discussion, and soundtrack.",
            CoverImageUrl = "https://images.unsplash.com/photo-1457369804613-52c61a468e7d?auto=format&fit=crop&w=800&q=80",
            IsPublic = true
        };
        db.Collections.Add(collection);
        await db.SaveChangesAsync();

        db.CollectionItems.Add(new CollectionItem { CollectionId = collection.Id, ContentType = ContentType.NewsArticle, ContentId = breakingArticle.Id, SortOrder = 1 });
        db.CollectionItems.Add(new CollectionItem { CollectionId = collection.Id, ContentType = ContentType.PodcastEpisode, ContentId = ep1.Id, SortOrder = 2 });
        db.CollectionItems.Add(new CollectionItem { CollectionId = collection.Id, ContentType = ContentType.Book, ContentId = book1.Id, SortOrder = 3 });

        // 12. Social: Comments & Likes
        db.Comments.Add(new Comment
        {
            UserId = regularUser.Id,
            ContentType = ContentType.NewsArticle,
            ContentId = breakingArticle.Id,
            Content = "Incredible reporting. The breakdown of renewable microgrids and battery storage standards is the most thorough I've read this year.",
            ModerationStatus = ModerationStatus.Approved,
            LikeCount = 14
        });

        db.Likes.Add(new Like { UserId = regularUser.Id, ContentType = ContentType.NewsArticle, ContentId = breakingArticle.Id });
        db.Likes.Add(new Like { UserId = regularUser.Id, ContentType = ContentType.AudioTrack, ContentId = track1.Id });
        db.Follows.Add(new Follow { FollowerId = regularUser.Id, FolloweeId = creator.Id });
        db.Subscriptions.Add(new Subscription { UserId = regularUser.Id, TargetType = ContentType.Podcast, TargetId = podcast1.Id });

        // 13. Featured Content
        db.FeaturedContents.Add(new FeaturedContent
        {
            ContentType = ContentType.NewsArticle,
            ContentId = breakingArticle.Id,
            Position = 1,
            StartAtUtc = DateTime.UtcNow.AddDays(-1),
            EndAtUtc = DateTime.UtcNow.AddDays(30),
            CreatedById = admin.Id
        });

        // 14. Step 6: Personalization & User Preferences
        db.UserPreferences.Add(new UserPreference
        {
            UserId = regularUser.Id,
            Language = "en",
            Country = "US",
            ThemePreference = "dark",
            ExplicitContentAllowed = true,
            AutoplayEnabled = true,
            EmailNotificationsEnabled = true,
            PushNotificationsEnabled = true,
            PersonalizedRecommendationsEnabled = true
        });

        db.UserInterests.Add(new UserInterest
        {
            UserId = regularUser.Id,
            CategoryId = catTech.Id,
            Weight = 2.0
        });
        db.UserInterests.Add(new UserInterest
        {
            UserId = regularUser.Id,
            CategoryId = catCulture.Id,
            Weight = 1.5
        });

        db.UserNotificationPreferences.Add(new UserNotificationPreference
        {
            UserId = regularUser.Id,
            PushEnabled = true,
            EmailEnabled = true,
            CreatorUpdates = true,
            PodcastUpdates = true,
            BreakingNews = true,
            Recommendations = true
        });

        db.UserDevices.Add(new UserDevice
        {
            UserId = regularUser.Id,
            DeviceId = "device-iphone-15-pro",
            DeviceType = DeviceType.Ios,
            Platform = "iOS 18.0",
            AppVersion = "1.0.0",
            PushToken = "apns_sample_push_token_mock",
            LastActiveAtUtc = DateTime.UtcNow
        });

        // A playback session needs a real media row: a made-up id breaks the foreign key on PostgreSQL.
        if (track1.AudioMediaId is { } track1MediaId)
        db.PlaybackSessions.Add(new PlaybackSession
        {
            UserId = regularUser.Id,
            MediaId = track1MediaId,
            ContentType = ContentType.AudioTrack,
            ContentId = track1.Id,
            PositionSeconds = 125,
            DurationSeconds = 345,
            PlaybackSpeed = 1.0,
            Completed = false,
            StartedAtUtc = DateTime.UtcNow.AddHours(-2),
            LastSeenAtUtc = DateTime.UtcNow.AddHours(-1)
        });

        // 15. Step 6: Monetization, Subscriptions, Entitlements & Promotions
        var sampleSub = new CreatorSubscription
        {
            UserId = regularUser.Id,
            CreatorId = creator.Id,
            Price = 4.99m,
            Currency = "EUR",
            Status = SubscriptionStatus.Active,
            StartedAtUtc = DateTime.UtcNow.AddDays(-10),
            ExpiresAtUtc = DateTime.UtcNow.AddDays(20)
        };
        db.CreatorSubscriptions.Add(sampleSub);

        db.ContentEntitlements.Add(new ContentEntitlement
        {
            UserId = regularUser.Id,
            ContentType = ContentType.Book,
            ContentId = book1.Id,
            Source = EntitlementSource.Purchase,
            StartsAtUtc = DateTime.UtcNow.AddDays(-5),
            ExpiresAtUtc = null
        });

        db.Promotions.AddRange(
            new Promotion
            {
                Title = "Welcome to Arabic Diraco Platform",
                Code = "WELCOME50",
                Type = "Discount",
                DiscountPercentage = 50.0m,
                StartsAtUtc = DateTime.UtcNow.AddDays(-10),
                ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
                IsActive = true
            },
            new Promotion
            {
                Title = "VIP Creator Community",
                Code = "VIP10",
                Type = "CreatorPromo",
                DiscountPercentage = 10.0m,
                StartsAtUtc = DateTime.UtcNow.AddDays(-10),
                ExpiresAtUtc = DateTime.UtcNow.AddDays(60),
                IsActive = true
            }
        );

        // 16. Step 6: Analytics Daily Aggregations
        db.DailyContentStats.Add(new DailyContentStats
        {
            Date = DateOnly.FromDateTime(DateTime.UtcNow.Date),
            ContentType = ContentType.NewsArticle,
            ContentId = breakingArticle.Id,
            ViewsCount = 1500,
            PlaysCount = 0,
            CompletionsCount = 1200,
            UniqueUsersCount = 1100,
            LikesCount = 45,
            SavesCount = 30,
            SharesCount = 18,
            CommentsCount = 12
        });

        db.DailyCreatorStats.Add(new DailyCreatorStats
        {
            Date = DateOnly.FromDateTime(DateTime.UtcNow.Date),
            CreatorId = creator.Id,
            NewFollowersCount = 15,
            NewSubscribersCount = 5,
            ViewsCount = 2400,
            PlaysCount = 1800,
            GrossRevenue = 24.95m,
            NetRevenue = 21.20m
        });

        // 17. Step 8: Developer Platform Seeding
        using var sha = System.Security.Cryptography.SHA256.Create();
        var devAccount = new DeveloperAccount
        {
            UserId = regularUser.Id,
            DisplayName = "David Miller (Developer)",
            CompanyName = "Acme Media Labs",
            Website = "https://acme-media.example.com",
            Description = "Third-party podcast discovery and analytics platform integration.",
            Status = DeveloperAccountStatus.Active
        };
        db.DeveloperAccounts.Add(devAccount);

        var devAppProd = new DeveloperApplication
        {
            DeveloperAccountId = devAccount.Id,
            Name = "Acme Podcast Player (Prod)",
            Description = "Production client integration for Arabic Diraco media ecosystem",
            Website = "https://acme-media.example.com",
            CallbackUrl = "https://acme-media.example.com/oauth/callback",
            Environment = AppEnvironment.Production,
            Status = AppStatus.Active,
            ClientType = ClientType.Confidential,
            Classification = AppClassification.Developer,
            RateLimitTier = RateLimitTier.Pro,
            ClientId = "arabicdiraco_app_acme_prod_client",
            ClientSecretHash = Convert.ToHexString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes("arabicdiraco_sec_acme_prod_secret_1234567890"))).ToLowerInvariant()
        };

        var devAppSandbox = new DeveloperApplication
        {
            DeveloperAccountId = devAccount.Id,
            Name = "Acme Podcast Player (Sandbox)",
            Description = "Sandbox testing client integration",
            Website = "https://sandbox.acme-media.example.com",
            CallbackUrl = "https://sandbox.acme-media.example.com/oauth/callback",
            Environment = AppEnvironment.Sandbox,
            Status = AppStatus.Active,
            ClientType = ClientType.Public,
            Classification = AppClassification.Developer,
            RateLimitTier = RateLimitTier.Free,
            ClientId = "arabicdiraco_app_acme_test_client",
            ClientSecretHash = null
        };
        db.DeveloperApplications.AddRange(devAppProd, devAppSandbox);

        var liveKey = new ApiKey
        {
            ApplicationId = devAppProd.Id,
            Name = "Production Server Key",
            KeyPrefix = "arabicdiraco_live_prod",
            SecretHash = Convert.ToHexString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes("arabicdiraco_live_prod_key_1234567890abcdef"))).ToLowerInvariant(),
            Environment = AppEnvironment.Production,
            Status = ApiKeyStatus.Active,
            Scopes = "news:read,podcasts:read,audio:read,books:read,radio:read,analytics:read"
        };

        var testKey = new ApiKey
        {
            ApplicationId = devAppSandbox.Id,
            Name = "Sandbox Test Key",
            KeyPrefix = "arabicdiraco_test_sand",
            SecretHash = Convert.ToHexString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes("arabicdiraco_test_sandbox_key_1234567890abcdef"))).ToLowerInvariant(),
            Environment = AppEnvironment.Sandbox,
            Status = ApiKeyStatus.Active,
            Scopes = "news:read,podcasts:read,audio:read,books:read,radio:read,creator:write,media:upload"
        };
        db.ApiKeys.AddRange(liveKey, testKey);

        var webhookEndpoint = new WebhookEndpoint
        {
            ApplicationId = devAppProd.Id,
            Url = "https://webhook.site/acme-events",
            SecretHash = Convert.ToHexString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes("whsec_seeded_secret_1234567890"))).ToLowerInvariant(),
            Events = "article.published,episode.published,podcast.published",
            Status = WebhookEndpointStatus.Active
        };
        db.WebhookEndpoints.Add(webhookEndpoint);

        // Seed some API usage telemetry
        db.ApiUsageEvents.AddRange(
            new ApiUsageEvent
            {
                ApplicationId = devAppProd.Id,
                ApiKeyId = liveKey.Id,
                Endpoint = "/api/v1/news",
                Method = "GET",
                StatusCode = 200,
                ResponseTimeMs = 24,
                TimestampUtc = DateTime.UtcNow.AddHours(-3)
            },
            new ApiUsageEvent
            {
                ApplicationId = devAppProd.Id,
                ApiKeyId = liveKey.Id,
                Endpoint = "/api/v1/podcasts",
                Method = "GET",
                StatusCode = 200,
                ResponseTimeMs = 38,
                TimestampUtc = DateTime.UtcNow.AddHours(-2)
            },
            new ApiUsageEvent
            {
                ApplicationId = devAppProd.Id,
                ApiKeyId = liveKey.Id,
                Endpoint = "/api/v1/search",
                Method = "GET",
                StatusCode = 200,
                ResponseTimeMs = 45,
                TimestampUtc = DateTime.UtcNow.AddHours(-1)
            }
        );

        await db.SaveChangesAsync();
    }
}
