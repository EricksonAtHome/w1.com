import type { Component } from 'vue';
import {
  Activity, Blocks, Box, Boxes, Building2, CandlestickChart, Database, FileText, Folder, Handshake, Image, Landmark, LayoutGrid, List, MapPin, Menu, Network, Package, Scale, Settings, Shield, ShoppingBag, Stamp, Star, Tag, Users, Wallet,
} from 'lucide-vue-next';
import type { CmsField, CmsRegistry } from '@arabicdiraco/sdk';

/** Icons a collection or module can choose (by name). */
export const cmsIcons: Record<string, Component> = {
  database: Database, blocks: Blocks, shield: Shield, box: Box, building: Building2, file: FileText, folder: Folder,
  image: Image, grid: LayoutGrid, pin: MapPin, package: Package, bag: ShoppingBag, star: Star, tag: Tag, users: Users,
  stamp: Stamp, handshake: Handshake, boxes: Boxes, landmark: Landmark, menu: Menu, scale: Scale, activity: Activity, network: Network,
  candlestick: CandlestickChart, wallet: Wallet, list: List, settings: Settings,
};

export const cmsIcon = (name?: string | null): Component => (name && cmsIcons[name]) || Database;

export const cmsFieldTypes: { value: string; label: string; hint: string }[] = [
  { value: 'text', label: 'Text', hint: 'A short line, such as a name' },
  { value: 'textarea', label: 'Long text', hint: 'Paragraphs' },
  { value: 'number', label: 'Number', hint: 'Prices, amounts, positions' },
  { value: 'boolean', label: 'Yes / no', hint: 'A switch' },
  { value: 'select', label: 'Choice', hint: 'One or more options from a list' },
  { value: 'relationship', label: 'Relationship', hint: 'Links to records of another collection' },
  { value: 'image', label: 'Image', hint: 'A picture address or upload' },
  { value: 'date', label: 'Date', hint: 'A day' },
  { value: 'datetime', label: 'Date and time', hint: 'A moment, stored in UTC' },
  { value: 'email', label: 'E-mail', hint: 'An e-mail address' },
  { value: 'url', label: 'Link', hint: 'A web address' },
  { value: 'slug', label: 'Slug', hint: 'A URL name, made from another field' },
  { value: 'color', label: 'Colour', hint: '#rrggbb' },
  { value: 'group', label: 'Group', hint: 'Fields kept together' },
  { value: 'array', label: 'List', hint: 'Repeating rows of fields' },
  { value: 'json', label: 'JSON', hint: 'Structured data for developers' },
];

export const cmsTypeLabel = (type: string) => cmsFieldTypes.find((t) => t.value === type)?.label ?? type;

export const cmsStatusLabel: Record<string, string> = {
  draft: 'Draft', published: 'Published', changed: 'Changes not published', archived: 'Archived',
};

/** The field engine's error details: path → message. */
export function cmsFieldErrors(err: unknown): Record<string, string> {
  const details = (err as { details?: unknown })?.details;
  if (!details || typeof details !== 'object' || Array.isArray(details)) return {};
  const out: Record<string, string> = {};
  for (const [k, v] of Object.entries(details as Record<string, unknown>)) if (typeof v === 'string') out[k] = v;
  return out;
}

export function cmsErrorCode(err: unknown): string | undefined {
  return (err as { code?: string })?.code;
}

export function cmsDate(value?: string | null, withTime = true): string {
  if (!value) return '—';
  const d = new Date(value);
  if (Number.isNaN(d.getTime())) return value;
  return withTime ? d.toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' }) : d.toLocaleDateString(undefined, { dateStyle: 'medium' });
}

/** A short, readable version of a stored value for tables and diffs. */
export function cmsDisplay(value: unknown, field?: CmsField, relations?: Record<string, { title: string }>): string {
  if (value === null || value === undefined || value === '') return '—';
  if (field?.type === 'relationship') {
    const ids = Array.isArray(value) ? value : [value];
    return ids.map((id) => relations?.[String(id)]?.title ?? String(id).slice(0, 8)).join(', ');
  }
  if (field?.type === 'select') {
    const labels = (Array.isArray(value) ? value : [value]).map((v) => field.options?.find((o) => o.value === v)?.label ?? String(v));
    return labels.join(', ');
  }
  if (field?.type === 'boolean' || typeof value === 'boolean') return value ? 'Yes' : 'No';
  if (field?.type === 'datetime') return cmsDate(String(value));
  if (field?.type === 'date') return cmsDate(String(value), false);
  if (field?.type === 'array' && Array.isArray(value)) return `${value.length} ${value.length === 1 ? 'row' : 'rows'}`;
  if (Array.isArray(value)) return value.map((v) => cmsDisplay(v)).join(', ');
  if (typeof value === 'object') return JSON.stringify(value);
  const text = String(value);
  return text.length > 120 ? `${text.slice(0, 117)}…` : text;
}

/** Signed-in user's registry: menu entries, collections and allowed actions, shared by the layout and pages. */
export const useCmsRegistry = () => {
  const registry = useState<CmsRegistry | null>('cms_registry', () => null);
  const loading = useState('cms_registry_loading', () => false);

  const load = async (force = false) => {
    if (loading.value || (registry.value && !force)) return;
    loading.value = true;
    try {
      registry.value = await useArabicDiracoClient().cms.registry();
    } catch {
      registry.value = null; // the API may be older or unreachable: the rest of the admin keeps working
    } finally {
      loading.value = false;
    }
  };

  const can = (resource: string, action: string) =>
    !!registry.value?.resources.find((r) => r.key === resource)?.allowedActions.includes(action);

  const canCollection = (slug: string, action: string) =>
    !!registry.value?.collections.find((c) => c.slug === slug)?.allowedActions.includes(action);

  return { registry, load, can, canCollection };
};

/**
 * A plain deep copy of JSON data. Unlike structuredClone it also copies Vue's reactive proxies, which field
 * definitions and form values often are.
 */
export function cmsClone<T>(value: T): T {
  return value === undefined ? value : (JSON.parse(JSON.stringify(value)) as T);
}

/** An empty value of the right shape for a new field value. */
export function cmsEmptyValue(field: CmsField): unknown {
  if (field.defaultValue !== undefined && field.defaultValue !== null) return cmsClone(field.defaultValue);
  if (field.hasMany) return [];
  switch (field.type) {
    case 'boolean': return false;
    case 'group': return Object.fromEntries((field.fields ?? []).map((f) => [f.name, cmsEmptyValue(f)]));
    case 'array': return [];
    default: return null;
  }
}

/** Whether a field's condition lets it show, given the values of its level. */
export function cmsFieldVisible(field: CmsField, siblings: Record<string, unknown>): boolean {
  const c = field.condition;
  if (!c?.field) return true;
  const other = siblings?.[c.field];
  if (c.notEmpty) return !(other === null || other === undefined || other === '' || (Array.isArray(other) && other.length === 0));
  if (c.equalsValue !== undefined) return JSON.stringify(other) === JSON.stringify(c.equalsValue);
  return true;
}

/** A stored value as readable text, for diffs and details. */
export const cmsPretty = (v: unknown): string => (v === undefined || v === null ? '—' : typeof v === 'string' ? v : JSON.stringify(v, null, 2));

/** Saves a downloaded file in the browser. */
export function cmsSaveFile(blob: Blob, fileName: string) {
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = fileName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

export const cmsActorLabels: Record<string, string> = { user: 'Person', ai: 'AI agent', automation: 'Automation', system: 'System' };

/** The built-in roles, for screens that may not list roles (asking for access). */
export const cmsBuiltInRoles: { key: string; name: string; description: string }[] = [
  { key: 'viewer', name: 'Viewer', description: 'Read content only.' },
  { key: 'marketing-manager', name: 'Marketing Manager', description: 'Edit and publish existing content.' },
  { key: 'editor', name: 'Editor', description: 'Create, edit, publish and delete content.' },
  { key: 'content-manager', name: 'Content Manager', description: 'All content, and designing collections.' },
  { key: 'administrator', name: 'Administrator', description: 'Everything except changing Super Administrators.' },
];

/** Local date input value (yyyy-mm-dd) a number of days from today. */
export function cmsDateInput(daysFromNow: number): string {
  const d = new Date();
  d.setDate(d.getDate() + daysFromNow);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

/** The end of a local day (from a date input) as an ISO time. */
export function cmsEndOfDay(date: string): string {
  const [y, m, d] = date.split('-').map(Number);
  return new Date(y!, (m ?? 1) - 1, d ?? 1, 23, 59, 0).toISOString();
}
