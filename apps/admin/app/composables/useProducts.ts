import type { ProductDomain } from '@arabicdiraco/sdk';

/** Labels and badge styles for products and their domains. The API decides everything; these only describe it. */
export const productStatusLabel: Record<string, string> = {
  draft: 'Draft', active: 'Live', maintenance: 'Maintenance', retired: 'Retired',
};

export const productStatusBadge = (status: string) =>
  status === 'active' ? 'published' : status === 'maintenance' ? 'changed' : status === 'retired' ? 'archived' : '';

export const domainCheckLabel: Record<string, string> = {
  pending: 'Not checked yet', connected: 'Connected', not_connected: 'Not connected', wrong_product: 'Shows another product',
};

export const domainCheckBadge = (status: string) =>
  status === 'connected' ? 'published' : status === 'pending' ? '' : 'danger';

export const sslLabel: Record<string, string> = {
  unknown: 'Certificate unknown', valid: 'Certificate valid', expiring: 'Certificate expiring', invalid: 'Certificate invalid', none: 'No HTTPS (local)',
};

export const sslBadge = (status: string) =>
  status === 'valid' ? 'published' : status === 'expiring' ? 'changed' : status === 'invalid' ? 'danger' : '';

/** An active domain whose check or certificate needs attention. */
export const domainHasProblem = (d: ProductDomain) =>
  d.status === 'active' && (['not_connected', 'wrong_product'].includes(d.checkStatus) || ['invalid', 'expiring'].includes(d.sslStatus));

/** The record a DNS provider needs for this host: a CNAME to the portal (an apex domain needs ALIAS/ANAME or A records). */
export function dnsRecordFor(host: string, target: string | null | undefined, platformDomains: string[]) {
  const apex = platformDomains.find((d) => host === d || host.endsWith(`.${d}`));
  const name = apex ? (host === apex ? '@' : host.slice(0, -(apex.length + 1))) : host;
  return { type: host.split('.').length <= 2 ? 'ALIAS' : 'CNAME', name, value: target || '—' };
}
