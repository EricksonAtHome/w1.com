import type { CmsImpact } from '@arabicdiraco/sdk';

/** Execution governance: labels and badge styles for impact classes (DIRACO 3.0 §20). */
export const cmsImpactLabels: Record<CmsImpact, string> = { low: 'Low impact', medium: 'Medium impact', high: 'High impact', critical: 'Critical' };

export const cmsImpactShort: Record<CmsImpact, string> = { low: 'Low', medium: 'Medium', high: 'High', critical: 'Critical' };

/** Badge class: critical stands out, high is marked, the rest stay quiet. */
export const cmsImpactClass = (impact?: string | null) => (impact === 'critical' ? 'danger' : impact === 'high' ? 'changed' : '');

export const cmsPeople = (n: number) => `${n} ${n === 1 ? 'person' : 'people'}`;
