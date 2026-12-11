from typing import Optional, Dict, Any

class ArabicDiracoApiError(Exception):
    def __init__(
        self,
        status_code: int,
        code: str,
        message: str,
        request_id: Optional[str] = None,
        details: Optional[Dict[str, Any]] = None
    ):
        super().__init__(message or f"Arabic Diraco API Error ({code or status_code})")
        self.status_code = status_code
        self.code = code
        self.message = message
        self.request_id = request_id
        self.details = details or {}
