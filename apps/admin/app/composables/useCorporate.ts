/**
 * Labels and the group tree for the corporate record (DIRACO 3.0 §2). The server decides every rule and what each reader
 * may see; these only turn keys into words and lay the visible structure out as a tree.
 */
import type { CorporateStructure, CorporateStructureEdge, CorporateStructureNode } from '@arabicdiraco/sdk';

export const corporateRoleLabel: Record<string, string> = {
  director: 'Director',
  chair: 'Chair',
  managing_director: 'Managing director',
  secretary: 'Company secretary',
  authorized_representative: 'Authorised representative',
  auditor: 'Auditor',
  supervisory_director: 'Supervisory director',
};

export const corporateSigningLabel: Record<string, string> = {
  none: 'Can’t sign',
  sole: 'Signs alone',
  joint: 'Signs jointly',
};

export const resolutionBodyLabel: Record<string, string> = {
  board: 'Board',
  shareholders: 'Shareholders',
};

export const resolutionStatusLabel: Record<string, string> = {
  draft: 'Draft',
  adopted: 'Adopted',
  withdrawn: 'Withdrawn',
};

export const resolutionStatusBadge = (status: string) => (status === 'adopted' ? 'published' : status === 'draft' ? 'changed' : 'archived');

export const calendarKindLabel: Record<string, string> = {
  board_meeting: 'Board meeting',
  shareholders_meeting: 'Shareholders’ meeting',
  filing: 'Filing',
  licence_renewal: 'Licence renewal',
  audit: 'Audit',
  tax: 'Tax',
  other: 'Other',
  appointment_ends: 'Office ends',
  regulatory_expires: 'Regulatory approval expires',
};

export const calendarRecurrenceLabel: Record<string, string> = {
  none: 'Once',
  monthly: 'Every month',
  quarterly: 'Every quarter',
  yearly: 'Every year',
};

export const partyKindLabel: Record<string, string> = { person: 'Person', organization: 'Organisation' };

/** "80 %", "33.3333 %" */
export function percentText(value?: number | null): string {
  if (value === null || value === undefined) return '—';
  return `${Number(value.toFixed(4)).toString()} %`;
}

/** A yyyy-MM-dd day as "10 Dec 2026", the same day wherever the browser is. */
export function dayText(date?: string | null): string {
  if (!date) return '—';
  const d = new Date(`${date.slice(0, 10)}T00:00:00Z`);
  return Number.isNaN(d.getTime()) ? date : d.toLocaleDateString('en-GB', { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' });
}

/** Days from today until a yyyy-MM-dd date (negative when it has passed). */
export function daysUntil(date: string, today = new Date()): number {
  const [y, m, d] = date.split('-').map(Number);
  const target = Date.UTC(y!, (m ?? 1) - 1, d ?? 1);
  const now = Date.UTC(today.getUTCFullYear(), today.getUTCMonth(), today.getUTCDate());
  return Math.round((target - now) / 86_400_000);
}

export function dueText(date: string, today = new Date()): string {
  const days = daysUntil(date, today);
  if (days === 0) return 'Today';
  if (days === 1) return 'Tomorrow';
  if (days === -1) return 'Yesterday';
  return days > 0 ? `In ${days} days` : `${-days} days ago`;
}

export interface CorporateTreeRow {
  node: CorporateStructureNode;
  depth: number;
  /** The holding from the row above; empty for a top row. */
  via?: CorporateStructureEdge;
  /** The entity also appears elsewhere in the tree (held by more than one group company). */
  repeated: boolean;
  /** Why the row is at the top although it has owners in the group: they are hidden from the reader. */
  parentHidden: boolean;
}

/**
 * Lays the visible structure out as rows of a tree: top parents first, each followed by what it holds (largest
 * holding first). An entity held by two group companies appears under both; the second time it is marked as repeated
 * and its own holdings aren't repeated. Entities whose group owners the reader may not see start their own branch.
 */
export function corporateTree(structure: CorporateStructure): CorporateTreeRow[] {
  const nodes = new Map(structure.nodes.map((n) => [n.entity.key, n]));
  const children = new Map<string, CorporateStructureEdge[]>();
  const hasVisibleParent = new Set<string>();
  for (const e of structure.edges) {
    if (!nodes.has(e.owner) || !nodes.has(e.held)) continue;
    children.set(e.owner, [...(children.get(e.owner) ?? []), e]);
    hasVisibleParent.add(e.held);
  }
  for (const list of children.values()) list.sort((a, b) => b.sharesPercent - a.sharesPercent || a.held.localeCompare(b.held));

  const rows: CorporateTreeRow[] = [];
  const placed = new Set<string>();
  const walk = (key: string, depth: number, via: CorporateStructureEdge | undefined, path: Set<string>) => {
    const node = nodes.get(key)!;
    const repeated = placed.has(key);
    rows.push({ node, depth, via, repeated, parentHidden: !via && !node.isTopParent });
    placed.add(key);
    if (repeated || path.has(key)) return;
    path.add(key);
    for (const edge of children.get(key) ?? []) walk(edge.held, depth + 1, edge, path);
    path.delete(key);
  };

  const roots = structure.nodes
    .filter((n) => !hasVisibleParent.has(n.entity.key))
    .sort((a, b) => Number(b.isTopParent) - Number(a.isTopParent) || a.entity.name.localeCompare(b.entity.name));
  for (const root of roots) walk(root.entity.key, 0, undefined, new Set());
  // Anything not reached (only possible with a circle the server should have refused) still gets a row.
  for (const n of structure.nodes) if (!placed.has(n.entity.key)) walk(n.entity.key, 0, undefined, new Set());
  return rows;
}
