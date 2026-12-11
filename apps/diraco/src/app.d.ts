// See https://svelte.dev/docs/kit/types#app.d.ts
import type { UserProfile } from '@arabicdiraco/sdk';
import type { Language } from '$lib/language';

declare global {
  namespace App {
    interface Error {
      message: string;
    }
    interface Locals {
      /** Signed in through the central DIRACO auth platform, or null. */
      user: UserProfile | null;
      /** Language chosen with the EN | عربي switch in the navbar. */
      lang: Language;
    }
  }
}

export {};
