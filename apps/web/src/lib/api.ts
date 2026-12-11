import { ArabicDiracoClient } from '@arabicdiraco/sdk';

let clientInstance: ArabicDiracoClient | null = null;

export function getBrowserClient(): ArabicDiracoClient {
  if (clientInstance) return clientInstance;

  const baseUrl = typeof window !== 'undefined'
    ? (window as any).__ARABICDIRACO_API_URL__ || 'http://localhost:5000'
    : 'http://localhost:5000';

  clientInstance = new ArabicDiracoClient({ baseUrl });
  return clientInstance;
}
