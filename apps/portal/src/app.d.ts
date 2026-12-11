import type { ResolvedProduct } from '@arabicdiraco/sdk';

declare global {
  namespace App {
    interface Locals {
      /** The live product behind this request's host, found in the product registry. */
      product: ResolvedProduct;
      lang: 'en' | 'ar';
      /** Set by the layout: the main website's origin, which the search form may be sent to. */
      mainSiteOrigin?: string;
    }
  }
}

export {};
