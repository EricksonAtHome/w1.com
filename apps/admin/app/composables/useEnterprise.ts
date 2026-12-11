/**
 * Labels and badge styles for legal entities, the regulatory register and the ledger. The API decides everything
 * (permissions, the second-person rule, balances); these only describe what it returns.
 */

export const regulatoryStatusLabel: Record<string, string> = {
  open: 'Open', in_review: 'In review', approved: 'Approved', rejected: 'Rejected', not_applicable: 'Not applicable',
};

export const regulatoryStatusBadge = (status: string, expired = false) =>
  expired ? 'danger' : status === 'approved' || status === 'not_applicable' ? 'published' : status === 'rejected' ? 'danger' : status === 'in_review' ? 'changed' : '';

export const regulatoryCategoryLabel: Record<string, string> = {
  licence: 'Licence', legal_review: 'Legal review', registration: 'Registration', policy: 'Policy', other: 'Other',
};

export const regulatoryDecisionLabel: Record<string, string> = {
  approved: 'Approve', rejected: 'Reject', not_applicable: 'Not applicable',
};

export const ledgerAccountTypeLabel: Record<string, string> = {
  asset: 'Asset', liability: 'Liability', equity: 'Equity', income: 'Income', expense: 'Expense',
};

export const ledgerPeriodBadge = (status: string) => (status === 'open' ? 'published' : status === 'closed' ? 'changed' : 'archived');

export const monthNames = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'];

export const periodLabel = (year: number, month: number) => `${monthNames[month - 1] ?? month} ${year}`;

/** Today as yyyy-mm-dd in the browser's own day (used only to prefill date inputs; the server checks the period). */
export function todayInput(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

/** "1250.50" → "1,250.50" for reading; amounts stay text from the server, so nothing is rounded here. */
export function groupDigits(amount: string | null | undefined): string {
  if (!amount) return '';
  const negative = amount.startsWith('-');
  const [whole = '', fraction] = (negative ? amount.slice(1) : amount).split('.');
  const grouped = whole.replace(/\B(?=(\d{3})+(?!\d))/g, ',');
  return `${negative ? '−' : ''}${grouped}${fraction !== undefined ? `.${fraction}` : ''}`;
}

/** ISO 3166-1 codes for the country picker, with names in English. */
export function countryOptions(): { code: string; name: string }[] {
  const codes = [
    'AE', 'SA', 'QA', 'KW', 'BH', 'OM', 'EG', 'JO', 'LB', 'MA', 'TN', 'DZ', 'IQ', 'TR',
    'NL', 'BE', 'LU', 'DE', 'FR', 'GB', 'IE', 'ES', 'PT', 'IT', 'CH', 'AT', 'SE', 'NO', 'DK', 'FI', 'PL',
    'US', 'CA', 'SG', 'HK', 'IN', 'PK', 'CN', 'JP', 'AU', 'ZA', 'NG', 'KE',
  ];
  let names: Intl.DisplayNames | null = null;
  try {
    names = new Intl.DisplayNames(['en'], { type: 'region' });
  } catch {
    names = null;
  }
  return codes.map((code) => ({ code, name: names?.of(code) ?? code })).sort((a, b) => a.name.localeCompare(b.name));
}

export const commonTimeZones = [
  'Asia/Dubai', 'Asia/Riyadh', 'Asia/Qatar', 'Asia/Kuwait', 'Asia/Bahrain', 'Asia/Muscat', 'Africa/Cairo',
  'Europe/Amsterdam', 'Europe/Brussels', 'Europe/London', 'Europe/Luxembourg', 'Europe/Berlin', 'Europe/Paris',
  'America/New_York', 'Asia/Singapore', 'UTC',
];
