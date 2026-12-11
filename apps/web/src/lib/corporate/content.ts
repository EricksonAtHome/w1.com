import type { SiteBlock, SiteEntry } from '@arabicdiraco/sdk';

/**
 * Helpers for the DIRACO corporate pages (About, Our Investments, Our Group, Corporate Strategy,
 * Contact and the business activities). Their content comes from the CMS site "diraco"; this site
 * shows it in its own style.
 */

/** Where an entry links to: business activities have their own page here, otherwise its link field. */
export function entryHref(entry: SiteEntry): string | null {
  if (entry.collection === 'divisions') return `/activities/${entry.slug}`;
  return entry.link || null;
}

export function isExternal(href: string | null | undefined): boolean {
  return !!href && /^https?:\/\//i.test(href);
}

const divisionIcons: Record<string, string> = {
  holdings: 'layers',
  'strategic-investments': 'target',
  'private-investments': 'chart',
  acquisitions: 'key',
  'corporate-development': 'trend',
  'asset-management': 'pie'
};

const collectionIcons: Record<string, string> = {
  divisions: 'chart',
  portfolio: 'chart',
  subsidiaries: 'building',
  leadership: 'user',
  news: 'news',
  partners: 'handshake',
  offices: 'pin'
};

export function entryIcon(entry: SiteEntry): string {
  if (entry.collection === 'divisions' && divisionIcons[entry.slug]) return divisionIcons[entry.slug];
  return collectionIcons[entry.collection] ?? 'globe';
}

export function formatDate(iso: string | null | undefined): string {
  if (!iso) return '';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '';
  return date.toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' });
}

/** Key of the entry list a collection block needs; blocks with the same query share it. */
export function collectionKey(block: SiteBlock): string {
  return [block.collection, block.featuredOnly ? 'featured' : 'all', block.limit || 0].join(':');
}

export type TextPart = { kind: 'p'; text: string } | { kind: 'h'; text: string } | { kind: 'ul'; items: string[] };

/**
 * CMS body text as paragraphs and lists. Blank lines separate paragraphs; lines starting with "- "
 * form a list; a single short line directly above a list is its heading.
 */
export function parseText(text: string | null | undefined): TextPart[] {
  if (!text) return [];
  const parts: TextPart[] = [];
  for (const chunk of text.replace(/\r\n/g, '\n').split(/\n\s*\n/)) {
    const lines = chunk.split('\n').map((l) => l.trim()).filter(Boolean);
    let paragraph: string[] = [];
    let list: string[] = [];
    const flushParagraph = () => {
      if (paragraph.length) parts.push({ kind: 'p', text: paragraph.join(' ') });
      paragraph = [];
    };
    const flushList = () => {
      if (list.length) parts.push({ kind: 'ul', items: list });
      list = [];
    };
    for (const line of lines) {
      if (/^[-•*]\s+/.test(line)) {
        if (paragraph.length === 1 && paragraph[0].length <= 60 && !/[.!?:؟]$/.test(paragraph[0])) {
          parts.push({ kind: 'h', text: paragraph[0] });
          paragraph = [];
        } else {
          flushParagraph();
        }
        list.push(line.replace(/^[-•*]\s+/, ''));
      } else {
        flushList();
        paragraph.push(line);
      }
    }
    flushParagraph();
    flushList();
  }
  return parts;
}
