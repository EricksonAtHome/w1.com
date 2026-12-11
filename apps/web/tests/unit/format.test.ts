import { describe, it, expect } from 'vitest';
import {
  formatDuration,
  formatRelativeTime,
  formatCompactNumber,
  truncateText,
  slugify
} from '../../src/lib/utils/format';

describe('formatDuration', () => {
  it('formats zero and sub-minute durations correctly', () => {
    expect(formatDuration(0)).toBe('0:00');
    expect(formatDuration(5)).toBe('0:05');
    expect(formatDuration(45)).toBe('0:45');
    expect(formatDuration(59)).toBe('0:59');
  });

  it('formats minute durations correctly', () => {
    expect(formatDuration(60)).toBe('1:00');
    expect(formatDuration(75)).toBe('1:15');
    expect(formatDuration(599)).toBe('9:59');
    expect(formatDuration(3599)).toBe('59:59');
  });

  it('formats hour-length durations correctly', () => {
    expect(formatDuration(3600)).toBe('1:00:00');
    expect(formatDuration(3665)).toBe('1:01:05');
    expect(formatDuration(7325)).toBe('2:02:05');
  });

  it('handles negative or invalid values gracefully', () => {
    expect(formatDuration(-10)).toBe('0:00');
    expect(formatDuration(NaN)).toBe('0:00');
  });
});

describe('formatCompactNumber', () => {
  it('formats numbers less than 1,000 as direct strings', () => {
    expect(formatCompactNumber(0)).toBe('0');
    expect(formatCompactNumber(42)).toBe('42');
    expect(formatCompactNumber(999)).toBe('999');
  });

  it('formats thousands with K suffix', () => {
    expect(formatCompactNumber(1000)).toBe('1K');
    expect(formatCompactNumber(1500)).toBe('1.5K');
    expect(formatCompactNumber(25400)).toBe('25.4K');
    expect(formatCompactNumber(999999)).toBe('1000K');
  });

  it('formats millions with M suffix', () => {
    expect(formatCompactNumber(1000000)).toBe('1M');
    expect(formatCompactNumber(2500000)).toBe('2.5M');
  });

  it('handles NaN gracefully', () => {
    expect(formatCompactNumber(NaN)).toBe('0');
  });
});

describe('truncateText', () => {
  it('returns original string when shorter than maxLength', () => {
    expect(truncateText('Hello', 10)).toBe('Hello');
    expect(truncateText('Hello', 5)).toBe('Hello');
  });

  it('truncates and adds ellipsis when exceeding maxLength', () => {
    expect(truncateText('Hello World', 5)).toBe('Hello...');
    expect(truncateText('Breaking news reporting across Arabic Diraco network', 13)).toBe('Breaking news...');
  });

  it('handles empty input gracefully', () => {
    expect(truncateText('', 10)).toBe('');
  });
});

describe('slugify', () => {
  it('converts title to clean URL slug', () => {
    expect(slugify('Hello World')).toBe('hello-world');
    expect(slugify('Breaking: Big Tech Update in 2026!')).toBe('breaking-big-tech-update-in-2026');
    expect(slugify('   leading and trailing whitespace   ')).toBe('leading-and-trailing-whitespace');
    expect(slugify('Multiple---Dashes--and__underscores')).toBe('multiple-dashes-and-underscores');
  });
});
