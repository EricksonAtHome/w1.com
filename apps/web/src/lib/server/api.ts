import { error, type RequestEvent } from '@sveltejs/kit';
import { ArabicDiracoClient, ArabicDiracoApiError } from '@arabicdiraco/sdk';

export function getApiClient(event: RequestEvent): ArabicDiracoClient {
  return event.locals.arabicdiraco;
}

export function handleApiError(err: unknown): never {
  if (err instanceof ArabicDiracoApiError) {
    throw error(err.statusCode, {
      message: err.payload.message || 'API request failed',
      code: err.payload.code || 'API_ERROR',
      requestId: err.payload.requestId
    } as any);
  }

  const message = err instanceof Error ? err.message : 'Internal Server Error';
  throw error(500, {
    message,
    code: 'INTERNAL_SERVER_ERROR'
  } as any);
}
