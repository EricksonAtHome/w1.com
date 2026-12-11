import { ArabicDiracoClient } from '@arabicdiraco/sdk';

let clientInstance: ArabicDiracoClient | null = null;

export const useArabicDiracoClient = (): ArabicDiracoClient => {
  const config = useRuntimeConfig();
  const baseUrl = import.meta.server
    ? (config.arabicDiracoInternalApiUrl || 'http://localhost:5000')
    : (config.public?.arabicDiracoApiUrl || 'http://localhost:5000');

  const tokenCookie = useCookie<string | null>('arabicdiraco_admin_token', { readonly: true });

  if (import.meta.server) {
    return new ArabicDiracoClient({
      baseUrl,
      accessToken: tokenCookie.value || undefined,
    });
  }

  if (!clientInstance) {
    clientInstance = new ArabicDiracoClient({
      baseUrl,
      accessToken: tokenCookie.value || undefined,
    });
  } else if (tokenCookie.value) {
    clientInstance.setAccessToken(tokenCookie.value);
  }

  return clientInstance;
};
