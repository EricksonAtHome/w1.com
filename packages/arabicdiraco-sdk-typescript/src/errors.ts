export interface ArabicDiracoApiErrorPayload {
  code: string;
  message: string;
  requestId?: string;
  details?: Record<string, unknown>;
}

export class ArabicDiracoApiError extends Error {
  public readonly code: string;
  public readonly requestId?: string;
  public readonly statusCode: number;
  public readonly details?: Record<string, unknown>;
  public readonly payload: ArabicDiracoApiErrorPayload;

  constructor(statusCode: number, payload: ArabicDiracoApiErrorPayload) {
    super(payload.message || `Arabic Diraco API Error (${payload.code || statusCode})`);
    this.name = "ArabicDiracoApiError";
    this.statusCode = statusCode;
    this.code = payload.code || "UNKNOWN_ERROR";
    this.requestId = payload.requestId;
    this.details = payload.details;
    this.payload = payload;
  }
}
