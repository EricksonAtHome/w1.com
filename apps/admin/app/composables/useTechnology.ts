/**
 * Labels and badge colours for the technology registry (DIRACO 3.1 G2). The server decides every rule; these only
 * turn its keys into words.
 */

export const techStageLabel: Record<string, string> = {
  research: 'Research',
  licence_review: 'Licence review',
  security_review: 'Security review',
  compatibility_review: 'Compatibility review',
  technical_proposal: 'Technical proposal',
  approval: 'Waiting for approval',
  integration: 'Integration',
  testing: 'Testing',
  monitoring: 'Monitoring',
};

export const techClassificationLabel: Record<string, string> = {
  evaluate: 'Needs evaluation',
  approved_integration: 'Approved for integration',
  approved_reference: 'Architectural reference',
  rejected: 'Rejected',
};

export const techMethodLabel: Record<string, string> = {
  library: 'Library (linked into our code)',
  service: 'Separate service',
  tool: 'Build or developer tool',
  reference: 'Reference only (no code used)',
};

export const techMethodShort: Record<string, string> = { library: 'Library', service: 'Service', tool: 'Tool', reference: 'Reference' };

export const techCategoryLabel: Record<string, string> = {
  cms: 'CMS', automation: 'Automation', ai: 'AI', analytics: 'Analytics', monitoring: 'Monitoring', security: 'Security',
  identity: 'Identity', finance: 'Finance', documents: 'Documents', search: 'Search', data: 'Data', business: 'Business',
  devtools: 'Developer tools', other: 'Other',
};

export const techOutcomeLabel: Record<string, string> = {
  allowed: 'Allowed',
  review: 'Needs review',
  owner: 'Owner must accept',
  forbidden: 'Not allowed',
};

export const techMaintenanceLabel: Record<string, string> = {
  active: 'Active', slow: 'Slow', stale: 'Stale', archived: 'Archived', unknown: 'Not inspected',
};

export const techSecurityLabel: Record<string, string> = {
  none_published: 'No advisories',
  older_only: 'Older advisories only',
  recent_moderate: 'Recent advisories',
  recent_high: 'Recent high or critical',
  unknown: 'Unknown',
};

export const techDecisionLabel: Record<string, string> = {
  created: 'Added', updated: 'Updated', stage: 'Stage changed', classification: 'Classification changed', inspected: 'Inspected on GitHub',
  licence_accepted: 'Licence accepted', approved: 'Approved for integration', approval_reset: 'Approval withdrawn', deleted: 'Removed',
};

/** Badge class: published (green), changed (amber), danger (red), archived (grey). */
export const techOutcomeBadge = (outcome: string) =>
  outcome === 'allowed' ? 'published' : outcome === 'forbidden' ? 'danger' : 'changed';

export const techClassificationBadge = (c: string) =>
  c === 'approved_integration' ? 'published' : c === 'rejected' ? 'danger' : c === 'approved_reference' ? '' : 'changed';

export const techMaintenanceBadge = (s: string) =>
  s === 'active' ? 'published' : s === 'slow' ? 'changed' : s === 'unknown' ? 'archived' : 'danger';

export const techSecurityBadge = (s: string) =>
  s === 'none_published' || s === 'older_only' ? 'published' : s === 'recent_high' ? 'danger' : s === 'unknown' ? 'archived' : 'changed';

export const techSeverityBadge = (s: string) =>
  s === 'critical' || s === 'high' ? 'danger' : s === 'medium' || s === 'moderate' ? 'changed' : 'archived';

/** The licence outcome as the badge text, counting an owner acceptance. */
export const techLicenceText = (l: { outcome: string; accepted: boolean }) =>
  l.outcome === 'owner' && l.accepted ? 'Accepted by owner' : techOutcomeLabel[l.outcome] ?? l.outcome;

export const techLicenceBadge = (l: { outcome: string; accepted: boolean }) =>
  l.outcome === 'owner' && l.accepted ? 'published' : techOutcomeBadge(l.outcome);
