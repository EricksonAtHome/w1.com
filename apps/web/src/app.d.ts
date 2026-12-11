import type { ArabicDiracoClient, UserProfile } from '@arabicdiraco/sdk';

declare global {
  namespace App {
    interface Locals {
      arabicdiraco: ArabicDiracoClient;
      user: UserProfile | null;
      accessToken?: string;
      siteSessionToken?: string;
    }
    interface PageData {
      user?: UserProfile | null;
      title?: string;
      description?: string;
      canonicalUrl?: string;
      ogImage?: string;
      jsonLd?: Record<string, unknown>;
    }
  }
}

export {};
