export type TextPart = { kind: 'p' | 'h'; text: string } | { kind: 'ul'; items: string[] };

/**
 * Turns plain text from the website content into paragraphs and lists: blank lines separate paragraphs, lines that
 * start with "-", "•" or "*" are list items, and a short line without end punctuation right before a list is its
 * heading. Never produces HTML, so content can't inject markup.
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

/** Links to another site open in a new tab; a value that isn't http(s), mailto, tel or a path is dropped. */
export function safeHref(href: string | null | undefined): string | undefined {
  if (!href) return undefined;
  const v = href.trim();
  if (/^(https?:\/\/|mailto:|tel:)/i.test(v) || (v.startsWith('/') && !v.startsWith('//')) || v.startsWith('#')) return v;
  return undefined;
}

export const isExternal = (href: string | undefined) => !!href && /^https?:\/\//i.test(href);

export const telHref = (phone: string) => `tel:${phone.replace(/[^+\d]/g, '')}`;
