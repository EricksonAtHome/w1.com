<script setup lang="ts">
import type { SiteBlock, SiteBlockItem } from '@arabicdiraco/sdk';
import { siteCollections } from '~/composables/useSiteCollections';
import { blockTemplates } from '~/composables/useBlockTemplates';

/** Ordered content blocks of a page. Each block type shows only the fields it uses. */
const blocks = defineModel<SiteBlock[]>({ required: true });

type Field =
  | 'heading' | 'intro' | 'body' | 'imageUrl' | 'button' | 'link' | 'collection' | 'emptyText' | 'items'
  | 'variant' | 'priceLabels';
type ItemField = 'title' | 'icon' | 'text' | 'href' | 'email' | 'phone' | 'imageUrl' | 'featured' | 'value' | 'valueAlt' | 'note' | 'noteAlt' | 'list' | 'buttonLabel';

interface BlockType {
  type: string;
  label: string;
  help: string;
  fields: Field[];
  /** Labels that differ from the usual ones, e.g. the band's text is its closing line. */
  labels?: Partial<Record<Field, string>>;
  /** What one item is called and which of its fields are edited (label or placeholder per field). */
  items?: { noun: string; max?: number; fields: Partial<Record<ItemField, string>> };
  /** Per style (the block's variant; "standard" when it has none): fields, labels, items or help that differ. */
  variants?: Record<string, Partial<Pick<BlockType, 'help' | 'fields' | 'labels' | 'items'>>>;
}

const blockTypes: BlockType[] = [
  { type: 'text', label: 'Text', help: 'A heading with paragraphs. Leave a blank line between paragraphs; start lines with "- " for a list.', fields: ['heading', 'body'] },
  { type: 'split', label: 'Text with image', help: 'Text on the left, optional image on the right, with a text link.', fields: ['heading', 'body', 'imageUrl', 'link'] },
  { type: 'cards', label: 'Cards', help: 'A row of cards with an icon, title, text and optional link.', fields: ['heading', 'intro', 'items'],
    items: { noun: 'card', fields: { title: 'Title', icon: 'Icon', text: 'Text', href: 'Link (optional), e.g. /corporate/governance' } } },
  { type: 'collection', label: 'Collection list', help: 'Shows items from a collection (divisions, portfolio, leadership, news …). Hidden when empty, unless an intro or empty text is set.', fields: ['heading', 'intro', 'collection', 'emptyText', 'link'] },
  { type: 'notice', label: 'Notice', help: 'Highlighted statement, e.g. regulatory information.', fields: ['heading', 'body'] },
  { type: 'cta', label: 'Call to action', help: 'Heading, sentence, one button and a text link.', fields: ['heading', 'body', 'button', 'link'] },
  { type: 'contacts', label: 'Enquiry types', help: 'Contact cards. An empty email or phone uses the site\'s general contact details.', fields: ['heading', 'intro', 'items'],
    items: { noun: 'enquiry type', fields: { title: 'Title', icon: 'Icon', text: 'Text', email: 'Email (optional)', phone: 'Phone (optional)' } } },
  { type: 'contactDetails', label: 'Company contact details', help: 'Shows the company name, address, email and phone from the site settings.', fields: ['heading', 'emptyText'] },
  { type: 'hero', label: 'Homepage header', help: 'Buttons and optional image of the homepage header. Its headline, label and text are the page title, kicker and summary.', fields: ['variant', 'imageUrl', 'button', 'link'],
    variants: {
      standard: { help: 'Buttons and optional image of the homepage header. Its headline, label and text are the page title, kicker and summary. Without an image the DIRACO globe artwork is shown.' },
      cover: { help: 'The headline sits on a large picture, with an optional small floating card. Its headline, label and text are the page title, kicker and summary.', fields: ['variant', 'imageUrl', 'button', 'link', 'items'],
        items: { noun: 'floating card', max: 1, fields: { title: 'Card title, e.g. Coffee House', text: 'Card line, e.g. Payment completed', value: 'Amount as shown, e.g. AED 36.17' } } },
      split: { help: 'Dark panel with the headline (page title), summary and button on the left; a picture on the right with small status cards on it. Without a picture a soft relief drawing is shown. The first card line is the card\'s title; the next are status lines, the last one shown as the current step. The cards only illustrate; don\'t put real customer data in them.',
        fields: ['variant', 'imageUrl', 'button', 'body', 'link', 'items'],
        labels: { imageUrl: 'Picture on the right (optional)', body: 'Small line at the bottom left (optional), e.g. Questions about your cover?' },
        items: { noun: 'card line', max: 6, fields: { title: 'Line, e.g. Claim received', text: 'Small line under the card title (first line only)', note: 'Small tag (optional), e.g. Done', value: 'Right side (optional), e.g. Today', imageUrl: 'Small picture next to the card title (first line only, optional)', featured: 'Show as a small card of its own below' } } }
    } },
  { type: 'showcase', label: 'Picture tiles', help: 'Large picture tiles with a label underneath, e.g. ways to pay. A highlighted tile gets a dark label. On phones the tiles are one row to swipe.', fields: ['heading', 'intro', 'items'],
    items: { noun: 'tile', fields: { title: 'Label', imageUrl: 'Picture', href: 'Link (optional)', featured: 'Dark label' } } },
  { type: 'tabs', label: 'Benefits with tabs', help: 'Titles on the left, the picture in the middle and the chosen benefit\'s text on the right.', fields: ['heading', 'intro', 'imageUrl', 'items'],
    labels: { imageUrl: 'Picture in the middle (optional)' },
    items: { noun: 'benefit', fields: { title: 'Title', text: 'Text', buttonLabel: 'Button text (default: Learn more)', href: 'Button link (optional)' } } },
  { type: 'features', label: 'Feature banner and cards', help: 'The first item is a wide coloured banner; the others are cards with a title, text and picture.', fields: ['heading', 'intro', 'items'],
    items: { noun: 'feature', fields: { title: 'Title', text: 'Text', imageUrl: 'Picture (optional)', href: 'Link (optional)' } } },
  { type: 'band', label: 'Dark band with photo cards', help: 'A dark band across the page: heading, photo cards with a name, then a closing line and one button.', fields: ['heading', 'intro', 'items', 'body', 'button'],
    labels: { body: 'Closing line' },
    items: { noun: 'photo card', fields: { title: 'Name', text: 'Line under the name (optional)', imageUrl: 'Photo (optional)', href: 'Link (optional)' } } },
  { type: 'pricing', label: 'Plans and prices', help: 'Plans side by side. Type each price exactly as it should appear; the website never calculates amounts. When a plan has a yearly price, visitors can switch between monthly and yearly.', fields: ['heading', 'intro', 'priceLabels', 'items'],
    items: { noun: 'plan', fields: { title: 'Plan name', text: 'Description', value: 'Monthly price as shown, e.g. AED 29', valueAlt: 'Yearly price as shown (optional)', note: 'Under the monthly price, e.g. per month', noteAlt: 'Under the yearly price, e.g. per year', list: 'What is included, one per line', buttonLabel: 'Button text', href: 'Button link', featured: 'Highlight this plan' } } },
  { type: 'testimonials', label: 'Customer quotes', help: 'Only real quotes from real customers who agreed to be named. A quote without a name is not shown, and the section stays hidden until it has one.', fields: ['heading', 'intro', 'items'],
    items: { noun: 'quote', fields: { text: 'Quote', title: 'Name', note: 'Role or company', imageUrl: 'Portrait (optional)', featured: 'Highlight' } } },
  { type: 'faq', label: 'Questions and answers', help: 'Questions that open to show the answer, then a line with a button for other questions.', fields: ['heading', 'intro', 'items', 'body', 'button'],
    labels: { body: 'Line before the button, e.g. Have a different question?' },
    items: { noun: 'question', fields: { title: 'Question', text: 'Answer' } } }
];

const icons = ['building', 'chart', 'shield', 'globe', 'compass', 'clock', 'scale', 'handshake', 'check', 'document', 'leaf', 'news', 'users', 'user', 'mail', 'phone', 'pin'];
const layouts = [
  { value: 'cards', label: 'Cards' },
  { value: 'rows', label: 'Rows' },
  { value: 'list', label: 'Compact list' },
  { value: 'people', label: 'People (portraits)' },
  { value: 'news', label: 'News list' },
  { value: 'showcase', label: 'Showcase (large coloured tiles)' }
];

const openIndex = ref<number | null>(null);

function info(type: string): BlockType {
  return blockTypes.find((b) => b.type === type) ?? { type, label: type, help: '', fields: ['heading', 'body'] };
}

/** The block type's settings for this block's style: a style can change the fields, labels, items and help. */
function cfg(block: SiteBlock): BlockType {
  const base = info(block.type);
  const style = base.variants?.[block.variant || 'standard'];
  if (!style) return base;
  return { ...base, ...style, labels: { ...base.labels, ...style.labels } };
}

const label = (block: SiteBlock, field: Field, fallback: string) => cfg(block).labels?.[field] ?? fallback;
const itemInfo = (block: SiteBlock) => cfg(block).items;
const hasItem = (block: SiteBlock, field: ItemField) => !!itemInfo(block)?.fields[field];
const itemLabel = (block: SiteBlock, field: ItemField) => itemInfo(block)?.fields[field] ?? '';
const canAddItem = (block: SiteBlock) => {
  const max = itemInfo(block)?.max;
  return !max || (block.items?.length ?? 0) < max;
};
const listText = (item: SiteBlockItem) => (item.list ?? []).join('\n');
function setList(item: SiteBlockItem, value: string) {
  const lines = value.split('\n');
  if (lines.some((l) => l.trim())) item.list = lines;
  else delete item.list;
}

function has(block: SiteBlock, field: Field) {
  return cfg(block).fields.includes(field);
}

const newType = ref('text');

function add() {
  const block: SiteBlock = { type: newType.value };
  if (newType.value === 'collection') {
    block.collection = 'divisions';
    block.layout = 'cards';
  }
  if (cfg(block).items) block.items = [];
  // The model only changes once the page has taken the new list, so count the new list itself.
  const next = [...blocks.value, block];
  blocks.value = next;
  openIndex.value = next.length - 1;
}

function move(index: number, delta: number) {
  const next = [...blocks.value];
  const [item] = next.splice(index, 1);
  next.splice(index + delta, 0, item!);
  blocks.value = next;
  openIndex.value = index + delta;
}

function remove(index: number) {
  if (!confirm('Remove this block?')) return;
  blocks.value = blocks.value.filter((_, i) => i !== index);
  openIndex.value = null;
}

function addItem(block: SiteBlock) {
  const item: SiteBlockItem = { title: '', text: '' };
  if (hasItem(block, 'icon')) item.icon = block.type === 'contacts' ? 'mail' : 'globe';
  block.items = [...(block.items ?? []), item];
}

// ---- ready-made sets of sections ----
const templateKey = ref('');
const chosenTemplate = computed(() => blockTemplates.find((t) => t.key === templateKey.value));
function addTemplate() {
  const template = chosenTemplate.value;
  if (!template) return;
  const incoming = template.blocks();
  const header = incoming.find((b) => b.type === 'hero');
  const rest = incoming.filter((b) => b.type !== 'hero');
  if (blocks.value.length && rest.length && !confirm(`Add the sections of "${template.label}" below the blocks this page already has?`)) return;
  // A page has one header: the set's header goes first, or replaces the page's header when the editor agrees.
  const next = [...blocks.value];
  const current = next.findIndex((b) => b.type === 'hero');
  if (header) {
    if (current === -1) next.unshift(header);
    else if (confirm('This page already has a header. Replace it with the one from this set?')) next[current] = header;
  }
  blocks.value = [...next, ...rest];
  templateKey.value = '';
  openIndex.value = null;
}

function removeItem(block: SiteBlock, index: number) {
  block.items = (block.items ?? []).filter((_, i) => i !== index);
}

function moveItem(block: SiteBlock, index: number, delta: number) {
  const next = [...(block.items ?? [])];
  const [item] = next.splice(index, 1);
  next.splice(index + delta, 0, item!);
  block.items = next;
}

function setLimit(block: SiteBlock, value: string) {
  const n = Number(value);
  if (n > 0) block.limit = n;
  else delete block.limit;
}
</script>

<template>
  <div class="site-list">
    <p v-if="!blocks.length" class="site-muted">This page has no blocks yet.</p>

    <div v-for="(block, index) in blocks" :key="index" class="site-block">
      <div class="site-block-head">
        <strong>{{ info(block.type).label }}</strong>
        <span class="site-muted">{{ block.heading || block.collection || '' }}</span>
        <button type="button" class="site-icon-btn" :disabled="index === 0" title="Move up" @click="move(index, -1)">↑</button>
        <button type="button" class="site-icon-btn" :disabled="index === blocks.length - 1" title="Move down" @click="move(index, 1)">↓</button>
        <button type="button" class="btn btn-secondary" @click="openIndex = openIndex === index ? null : index">
          {{ openIndex === index ? 'Close' : 'Edit' }}
        </button>
        <button type="button" class="site-icon-btn" title="Remove block" @click="remove(index)">✕</button>
      </div>

      <div v-if="openIndex === index" class="site-block-body">
        <p class="site-hint">{{ cfg(block).help }}</p>

        <div v-if="has(block, 'heading')" class="site-field">
          <label class="site-label" :for="`b${index}-heading`">Heading</label>
          <input :id="`b${index}-heading`" v-model="block.heading" class="form-input" />
        </div>
        <div v-if="has(block, 'intro')" class="site-field">
          <label class="site-label" :for="`b${index}-intro`">Intro sentence</label>
          <input :id="`b${index}-intro`" v-model="block.intro" class="form-input" />
        </div>
        <div v-if="has(block, 'variant')" class="site-field">
          <label class="site-label" :for="`b${index}-variant`">Style</label>
          <select :id="`b${index}-variant`" v-model="block.variant" class="form-input">
            <option :value="undefined">Standard</option>
            <option value="cover">Large picture with the headline on it</option>
            <option value="split">Split: dark text panel and a picture with status cards</option>
          </select>
        </div>
        <div v-if="has(block, 'body') && !has(block, 'items')" class="site-field">
          <label class="site-label" :for="`b${index}-body`">Text</label>
          <textarea :id="`b${index}-body`" v-model="block.body" class="form-input" rows="6"></textarea>
        </div>
        <SitesImageField v-if="has(block, 'imageUrl')" :id="`b${index}-image`" v-model="block.imageUrl" :label="label(block, 'imageUrl', 'Image (optional)')" />
        <div v-if="has(block, 'priceLabels')" class="site-row">
          <div class="site-field">
            <label class="site-label" :for="`b${index}-monthly`">Monthly choice</label>
            <input :id="`b${index}-monthly`" v-model="block.monthlyLabel" class="form-input" placeholder="Monthly" />
          </div>
          <div class="site-field">
            <label class="site-label" :for="`b${index}-yearly`">Yearly choice</label>
            <input :id="`b${index}-yearly`" v-model="block.yearlyLabel" class="form-input" placeholder="Yearly" />
          </div>
          <div class="site-field">
            <label class="site-label" :for="`b${index}-yearnote`">Note on yearly (optional)</label>
            <input :id="`b${index}-yearnote`" v-model="block.yearlyNote" class="form-input" placeholder="e.g. 2 months free" />
          </div>
        </div>

        <template v-if="has(block, 'collection')">
          <div class="site-row">
            <div class="site-field">
              <label class="site-label" :for="`b${index}-collection`">Collection</label>
              <select :id="`b${index}-collection`" v-model="block.collection" class="form-input">
                <option v-for="c in siteCollections" :key="c.key" :value="c.key">{{ c.label }}</option>
              </select>
            </div>
            <div class="site-field">
              <label class="site-label" :for="`b${index}-layout`">Layout</label>
              <select :id="`b${index}-layout`" v-model="block.layout" class="form-input">
                <option v-for="l in layouts" :key="l.value" :value="l.value">{{ l.label }}</option>
              </select>
            </div>
          </div>
          <div class="site-row">
            <div class="site-field">
              <label class="site-label" :for="`b${index}-filter`">Only items with sector / kicker</label>
              <input :id="`b${index}-filter`" v-model="block.filter" class="form-input" placeholder="e.g. Real estate (optional)" />
            </div>
            <div class="site-field">
              <label class="site-label" :for="`b${index}-limit`">Maximum number of items</label>
              <input :id="`b${index}-limit`" :value="block.limit ?? ''" type="number" min="0" class="form-input" placeholder="All" @input="setLimit(block, ($event.target as HTMLInputElement).value)" />
            </div>
          </div>
          <label class="site-check"><input v-model="block.featuredOnly" type="checkbox" /> Only featured items</label>
        </template>

        <div v-if="has(block, 'emptyText')" class="site-field">
          <label class="site-label" :for="`b${index}-empty`">Text when there is nothing to show</label>
          <input :id="`b${index}-empty`" v-model="block.emptyText" class="form-input" placeholder="Leave empty to hide the block" />
        </div>

        <div v-if="has(block, 'button')" class="site-row">
          <div class="site-field">
            <label class="site-label" :for="`b${index}-btn`">Button text</label>
            <input :id="`b${index}-btn`" v-model="block.buttonLabel" class="form-input" />
          </div>
          <div class="site-field">
            <label class="site-label" :for="`b${index}-btnhref`">Button link</label>
            <input :id="`b${index}-btnhref`" v-model="block.buttonHref" class="form-input" placeholder="/contact" />
          </div>
        </div>
        <div v-if="has(block, 'link')" class="site-row">
          <div class="site-field">
            <label class="site-label" :for="`b${index}-link`">Text link</label>
            <input :id="`b${index}-link`" v-model="block.linkLabel" class="form-input" />
          </div>
          <div class="site-field">
            <label class="site-label" :for="`b${index}-linkhref`">Text link address</label>
            <input :id="`b${index}-linkhref`" v-model="block.linkHref" class="form-input" placeholder="/about" />
          </div>
        </div>

        <div v-if="has(block, 'items') && itemInfo(block)" class="site-field">
          <span class="site-label">{{ itemInfo(block)!.noun.charAt(0).toUpperCase() + itemInfo(block)!.noun.slice(1) }}s</span>
          <div v-for="(item, i) in block.items ?? []" :key="i" class="site-sub">
            <div v-if="hasItem(block, 'title') || hasItem(block, 'icon')" class="site-row">
              <label v-if="hasItem(block, 'title')" class="site-item-field"><span>{{ itemLabel(block, 'title') }}</span><input v-model="item.title" class="form-input" :aria-label="`${itemInfo(block)!.noun} ${i + 1}: ${itemLabel(block, 'title')}`" /></label>
              <label v-if="hasItem(block, 'icon')" class="site-item-field"><span>Icon</span><select v-model="item.icon" class="form-input" :aria-label="`${itemInfo(block)!.noun} ${i + 1} icon`">
                <option v-for="icon in icons" :key="icon" :value="icon">{{ icon }}</option>
              </select></label>
            </div>
            <label v-if="hasItem(block, 'text')" class="site-item-field"><span>{{ itemLabel(block, 'text') }}</span><textarea v-model="item.text" class="form-input" rows="2" :aria-label="`${itemInfo(block)!.noun} ${i + 1}: ${itemLabel(block, 'text')}`"></textarea></label>
            <div v-if="hasItem(block, 'value') || hasItem(block, 'valueAlt')" class="site-row">
              <label v-if="hasItem(block, 'value')" class="site-item-field"><span>{{ itemLabel(block, 'value') }}</span><input v-model="item.value" class="form-input" :aria-label="`${itemInfo(block)!.noun} ${i + 1}: ${itemLabel(block, 'value')}`" /></label>
              <label v-if="hasItem(block, 'valueAlt')" class="site-item-field"><span>{{ itemLabel(block, 'valueAlt') }}</span><input v-model="item.valueAlt" class="form-input" :aria-label="`${itemInfo(block)!.noun} ${i + 1}: ${itemLabel(block, 'valueAlt')}`" /></label>
            </div>
            <div v-if="hasItem(block, 'note') || hasItem(block, 'noteAlt')" class="site-row">
              <label v-if="hasItem(block, 'note')" class="site-item-field"><span>{{ itemLabel(block, 'note') }}</span><input v-model="item.note" class="form-input" :aria-label="`${itemInfo(block)!.noun} ${i + 1}: ${itemLabel(block, 'note')}`" /></label>
              <label v-if="hasItem(block, 'noteAlt')" class="site-item-field"><span>{{ itemLabel(block, 'noteAlt') }}</span><input v-model="item.noteAlt" class="form-input" :aria-label="`${itemInfo(block)!.noun} ${i + 1}: ${itemLabel(block, 'noteAlt')}`" /></label>
            </div>
            <label v-if="hasItem(block, 'list')" class="site-item-field"><span>{{ itemLabel(block, 'list') }}</span><textarea :value="listText(item)" class="form-input" rows="4" :aria-label="`${itemInfo(block)!.noun} ${i + 1}: ${itemLabel(block, 'list')}`" @input="setList(item, ($event.target as HTMLTextAreaElement).value)"></textarea></label>
            <SitesImageField v-if="hasItem(block, 'imageUrl')" :id="`b${index}-i${i}-image`" v-model="item.imageUrl" :label="itemLabel(block, 'imageUrl')" />
            <div v-if="hasItem(block, 'buttonLabel') || hasItem(block, 'href')" class="site-row">
              <label v-if="hasItem(block, 'buttonLabel')" class="site-item-field"><span>{{ itemLabel(block, 'buttonLabel') }}</span><input v-model="item.buttonLabel" class="form-input" :aria-label="`${itemInfo(block)!.noun} ${i + 1}: ${itemLabel(block, 'buttonLabel')}`" /></label>
              <label v-if="hasItem(block, 'href')" class="site-item-field"><span>{{ itemLabel(block, 'href') }}</span><input v-model="item.href" class="form-input" :aria-label="`${itemInfo(block)!.noun} ${i + 1}: ${itemLabel(block, 'href')}`" /></label>
            </div>
            <div v-if="hasItem(block, 'email') || hasItem(block, 'phone')" class="site-row">
              <label v-if="hasItem(block, 'email')" class="site-item-field"><span>{{ itemLabel(block, 'email') }}</span><input v-model="item.email" type="email" class="form-input" :aria-label="`${itemInfo(block)!.noun} ${i + 1}: ${itemLabel(block, 'email')}`" /></label>
              <label v-if="hasItem(block, 'phone')" class="site-item-field"><span>{{ itemLabel(block, 'phone') }}</span><input v-model="item.phone" class="form-input" :aria-label="`${itemInfo(block)!.noun} ${i + 1}: ${itemLabel(block, 'phone')}`" /></label>
            </div>
            <label v-if="hasItem(block, 'featured')" class="site-check"><input v-model="item.featured" type="checkbox" /> {{ itemLabel(block, 'featured') }}</label>
            <div class="site-actions">
              <button type="button" class="site-icon-btn" :disabled="i === 0" title="Move up" @click="moveItem(block, i, -1)">↑</button>
              <button type="button" class="site-icon-btn" :disabled="i === (block.items?.length ?? 0) - 1" title="Move down" @click="moveItem(block, i, 1)">↓</button>
              <button type="button" class="btn btn-secondary" @click="removeItem(block, i)">Remove</button>
            </div>
          </div>
          <div v-if="canAddItem(block)"><button type="button" class="btn btn-secondary" @click="addItem(block)">Add {{ itemInfo(block)!.noun }}</button></div>
        </div>

        <div v-if="has(block, 'body') && has(block, 'items')" class="site-field">
          <label class="site-label" :for="`b${index}-body`">{{ label(block, 'body', 'Text') }}</label>
          <input :id="`b${index}-body`" v-model="block.body" class="form-input" />
        </div>
      </div>
    </div>

    <div class="site-actions" style="align-items: center">
      <select v-model="newType" class="form-input" style="width: auto" aria-label="Block type">
        <option v-for="b in blockTypes" :key="b.type" :value="b.type">{{ b.label }}</option>
      </select>
      <button type="button" class="btn btn-secondary" @click="add">Add block</button>
    </div>
    <div class="site-actions" style="align-items: center">
      <select v-model="templateKey" class="form-input" style="width: auto" aria-label="Set of sections">
        <option value="">Add a set of sections…</option>
        <option v-for="t in blockTemplates" :key="t.key" :value="t.key">{{ t.label }}</option>
      </select>
      <button type="button" class="btn btn-secondary" :disabled="!chosenTemplate" @click="addTemplate">Add sections</button>
    </div>
    <p v-if="chosenTemplate" class="site-hint">{{ chosenTemplate.help }}</p>
  </div>
</template>
