from dataclasses import dataclass
from typing import Optional, List

@dataclass
class Article:
    id: str
    title: str
    slug: str
    summary: Optional[str]
    published_at_utc: str
    author_id: str
    author_name: Optional[str] = None

@dataclass
class Podcast:
    id: str
    title: str
    slug: str
    description: Optional[str]
    creator_id: str
    subscriber_count: int

@dataclass
class PodcastEpisode:
    id: str
    podcast_id: str
    title: str
    episode_number: int
    duration_seconds: int
    play_count: int

@dataclass
class AudioTrack:
    id: str
    title: str
    artist_name: str
    duration_seconds: int
    play_count: int

@dataclass
class Book:
    id: str
    title: str
    author: str
    description: Optional[str]

@dataclass
class RadioStation:
    id: str
    name: str
    stream_url: str
    genre: Optional[str]
    is_live: bool

@dataclass
class CreatorProfile:
    id: str
    display_name: str
    handle: str
    bio: Optional[str]
    follower_count: int
    is_verified: bool
