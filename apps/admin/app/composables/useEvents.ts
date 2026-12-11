/**
 * Labels and badge colours for the event registry (DIRACO 3.0 §16). The server decides every rule; these only turn
 * its keys into words.
 */

export const eventStatusLabel: Record<string, string> = {
  pending: 'Waiting',
  delivered: 'Delivered',
  dead_letter: 'Failed',
  no_consumers: 'No consumers',
};

export const deliveryStatusLabel: Record<string, string> = {
  pending: 'Waiting',
  succeeded: 'Succeeded',
  dead_letter: 'Gave up',
};

export const eventClassificationLabel: Record<string, string> = {
  public: 'Public',
  internal: 'Internal',
  personal: 'Personal',
  financial: 'Financial',
};

export function eventStatusBadge(status: string): string {
  if (status === 'delivered' || status === 'succeeded') return 'published';
  if (status === 'dead_letter') return 'danger';
  if (status === 'pending') return 'changed';
  return 'archived';
}

export function eventClassificationBadge(classification: string): string {
  if (classification === 'public') return 'published';
  if (classification === 'personal' || classification === 'financial') return 'changed';
  return '';
}

/** "12 s", "4 min", "3 h", "2 days" */
export function eventAge(seconds?: number | null): string {
  if (seconds === null || seconds === undefined) return '—';
  if (seconds < 60) return `${Math.round(seconds)} s`;
  if (seconds < 3600) return `${Math.round(seconds / 60)} min`;
  if (seconds < 86400) return `${Math.round(seconds / 3600)} h`;
  const days = Math.round(seconds / 86400);
  return `${days} day${days === 1 ? '' : 's'}`;
}
