import json
import urllib.request
import urllib.error
import urllib.parse
from typing import Optional, Dict, Any, List
from .errors import ArabicDiracoApiError
from .models import Article, Podcast, PodcastEpisode, AudioTrack, Book, RadioStation, CreatorProfile

class ArabicDiracoClient:
    def __init__(
        self,
        api_key: Optional[str] = None,
        access_token: Optional[str] = None,
        base_url: str = "https://api.diraco.com"
    ):
        self.base_url = base_url.rstrip("/")
        self.api_key = api_key
        self.access_token = access_token

    def _request(
        self,
        method: str,
        path: str,
        params: Optional[Dict[str, Any]] = None,
        body: Optional[Dict[str, Any]] = None
    ) -> Any:
        url = f"{self.base_url}{path}"
        if params:
            query_string = urllib.parse.urlencode({k: v for k, v in params.items() if v is not None})
            if query_string:
                url = f"{url}?{query_string}"

        headers = {
            "Accept": "application/json",
            "User-Agent": "ArabicDiraco-Python-SDK/1.0"
        }

        if self.api_key:
            headers["X-API-Key"] = self.api_key
        elif self.access_token:
            headers["Authorization"] = f"Bearer {self.access_token}"

        data = None
        if body is not None:
            data = json.dumps(body).encode("utf-8")
            headers["Content-Type"] = "application/json"

        req = urllib.request.Request(url, data=data, headers=headers, method=method)

        try:
            with urllib.request.urlopen(req) as resp:
                raw = resp.read().decode("utf-8")
                return json.loads(raw) if raw else None
        except urllib.error.HTTPError as e:
            raw_err = e.read().decode("utf-8")
            code = "HTTP_ERROR"
            msg = e.reason
            req_id = None
            details = None

            try:
                err_json = json.loads(raw_err)
                if "error" in err_json:
                    code = err_json["error"].get("code", code)
                    msg = err_json["error"].get("message", msg)
                    details = err_json["error"].get("details")
                req_id = err_json.get("requestId")
            except Exception:
                pass

            raise ArabicDiracoApiError(e.code, code, msg, req_id, details) from None

    # News
    def get_articles(self, page: int = 1, page_size: int = 20) -> Dict[str, Any]:
        return self._request("GET", "/api/v1/news", {"page": page, "pageSize": page_size})

    def get_article_by_id(self, article_id: str) -> Dict[str, Any]:
        return self._request("GET", f"/api/v1/news/{article_id}")

    # Podcasts
    def get_podcasts(self, page: int = 1, page_size: int = 20) -> Dict[str, Any]:
        return self._request("GET", "/api/v1/podcasts", {"page": page, "pageSize": page_size})

    def get_podcast_by_id(self, podcast_id: str) -> Dict[str, Any]:
        return self._request("GET", f"/api/v1/podcasts/{podcast_id}")

    def get_episodes(self, podcast_id: str, page: int = 1, page_size: int = 20) -> Dict[str, Any]:
        return self._request("GET", f"/api/v1/podcasts/{podcast_id}/episodes", {"page": page, "pageSize": page_size})

    # Audio
    def get_audio_tracks(self, page: int = 1, page_size: int = 20) -> Dict[str, Any]:
        return self._request("GET", "/api/v1/audio", {"page": page, "pageSize": page_size})

    # Books
    def get_books(self, page: int = 1, page_size: int = 20) -> Dict[str, Any]:
        return self._request("GET", "/api/v1/books", {"page": page, "pageSize": page_size})

    # Radio
    def get_radio_stations(self) -> List[Dict[str, Any]]:
        return self._request("GET", "/api/v1/radio/stations")

    # Creators
    def get_creators(self, query: Optional[str] = None, page: int = 1, page_size: int = 20) -> Dict[str, Any]:
        return self._request("GET", "/api/v1/creators", {"query": query, "page": page, "pageSize": page_size})

    def export_creator_data(self) -> Dict[str, Any]:
        return self._request("GET", "/api/v1/creators/me/export")

    # Search
    def search(self, query: str) -> Dict[str, Any]:
        return self._request("GET", "/api/v1/search", {"q": query})

    # Status
    def get_status(self) -> Dict[str, Any]:
        return self._request("GET", "/api/v1/status")
