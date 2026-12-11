import { describe, it, expect } from 'vitest';
import type { CorporateStructure, CorporateStructureNode } from '@arabicdiraco/sdk';
import {
  calendarKindLabel, corporateRoleLabel, corporateSigningLabel, corporateTree, dayText, daysUntil, dueText, percentText,
} from '../../app/composables/useCorporate';

const node = (key: string, top: boolean, extra: Partial<CorporateStructureNode> = {}): CorporateStructureNode => ({
  entity: { key, name: key.toUpperCase(), countryCode: 'AE', status: 'active' }, isTopParent: top,
  ownedByVisibleEntitiesPercent: 0, ownedByPartiesPercent: 0, ownedByHiddenEntitiesPercent: 0, groupInterest: [], directors: 0, openCalendarItems: 0, ...extra,
});
const edge = (owner: string, held: string, sharesPercent: number) => ({ id: `${owner}-${held}`, owner, held, sharesPercent });

describe('corporate labels', () => {
  it('names every role, signing authority and calendar kind the API knows', () => {
    for (const r of ['director', 'chair', 'managing_director', 'secretary', 'authorized_representative', 'auditor', 'supervisory_director'])
      expect(corporateRoleLabel[r]).toBeTruthy();
    for (const s of ['none', 'sole', 'joint']) expect(corporateSigningLabel[s]).toBeTruthy();
    for (const k of ['board_meeting', 'shareholders_meeting', 'filing', 'licence_renewal', 'audit', 'tax', 'other', 'appointment_ends', 'regulatory_expires'])
      expect(calendarKindLabel[k]).toBeTruthy();
  });

  it('writes percentages without trailing zeros and days the same everywhere', () => {
    expect(percentText(80)).toBe('80 %');
    expect(percentText(33.3333)).toBe('33.3333 %');
    expect(percentText(null)).toBe('—');
    expect(dayText('2026-12-10')).toBe('10 Dec 2026');
    expect(dayText(null)).toBe('—');
  });

  it('counts days to a due date', () => {
    const today = new Date(Date.UTC(2026, 11, 11, 15));
    expect(daysUntil('2026-12-11', today)).toBe(0);
    expect(daysUntil('2026-12-21', today)).toBe(10);
    expect(dueText('2026-12-12', today)).toBe('Tomorrow');
    expect(dueText('2026-11-26', today)).toBe('15 days ago');
  });
});

describe('corporate tree', () => {
  it('puts top parents first and nests holdings under their owner, largest first', () => {
    const s: CorporateStructure = {
      asOf: '2026-12-11', someEntitiesHidden: false,
      nodes: [node('ins', false), node('hold', true), node('auto', false), node('lease', false)],
      edges: [edge('hold', 'ins', 80), edge('hold', 'auto', 100), edge('ins', 'lease', 50), edge('auto', 'lease', 25)],
    };
    const rows = corporateTree(s);
    expect(rows.map((r) => `${'-'.repeat(r.depth)}${r.node.entity.key}${r.repeated ? '*' : ''}`))
      .toEqual(['hold', '-auto', '--lease', '-ins', '--lease*']);
    expect(rows[1]!.via?.sharesPercent).toBe(100);
  });

  it('starts a branch for a company whose group owners the reader cannot see', () => {
    const s: CorporateStructure = {
      asOf: '2026-12-11', someEntitiesHidden: true,
      nodes: [node('sub', false, { ownedByHiddenEntitiesPercent: 60 })],
      edges: [],
    };
    const [row] = corporateTree(s);
    expect(row!.depth).toBe(0);
    expect(row!.parentHidden).toBe(true);
  });

  it('ignores edges to companies that are not in the list', () => {
    const s: CorporateStructure = { asOf: '2026-12-11', someEntitiesHidden: true, nodes: [node('hold', true)], edges: [edge('hold', 'gone', 100)] };
    expect(corporateTree(s)).toHaveLength(1);
  });
});
