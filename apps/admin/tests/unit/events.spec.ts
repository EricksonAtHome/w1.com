import { describe, it, expect } from 'vitest';
import {
  eventAge, eventClassificationBadge, eventStatusBadge, eventStatusLabel, deliveryStatusLabel,
} from '../../app/composables/useEvents';

describe('event log labels', () => {
  it('names every event and delivery status the API returns', () => {
    for (const s of ['pending', 'delivered', 'dead_letter', 'no_consumers']) expect(eventStatusLabel[s]).toBeTruthy();
    for (const s of ['pending', 'succeeded', 'dead_letter']) expect(deliveryStatusLabel[s]).toBeTruthy();
  });

  it('colours failures red and success green', () => {
    expect(eventStatusBadge('dead_letter')).toBe('danger');
    expect(eventStatusBadge('delivered')).toBe('published');
    expect(eventStatusBadge('succeeded')).toBe('published');
    expect(eventStatusBadge('pending')).toBe('changed');
    expect(eventStatusBadge('no_consumers')).toBe('archived');
    expect(eventClassificationBadge('financial')).toBe('changed');
    expect(eventClassificationBadge('internal')).toBe('');
  });

  it('writes waiting times in plain units', () => {
    expect(eventAge(null)).toBe('—');
    expect(eventAge(12)).toBe('12 s');
    expect(eventAge(240)).toBe('4 min');
    expect(eventAge(3 * 3600)).toBe('3 h');
    expect(eventAge(86400)).toBe('1 day');
    expect(eventAge(2 * 86400)).toBe('2 days');
  });
});
