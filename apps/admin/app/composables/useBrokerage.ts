import type { BrokerageAccess, BrokerageMoney, BrokerageOrder } from '@arabicdiraco/sdk';

/** Labels and display helpers for the brokerage pages. Amounts always come from the API; nothing is calculated here. */

export const brokerageOrderStatusLabel: Record<string, string> = {
  new: 'New', accepted: 'Working', triggered: 'Triggered', partially_filled: 'Partly filled', filled: 'Filled',
  cancelled: 'Cancelled', rejected: 'Rejected', expired: 'Expired',
};

export const brokerageOrderStatusBadge = (status: string) =>
  status === 'filled' ? 'published'
    : status === 'rejected' ? 'danger'
      : status === 'cancelled' || status === 'expired' ? 'archived'
        : 'changed';

export const brokerageOrderTypeLabel: Record<string, string> = { market: 'Market', limit: 'Limit', stop: 'Stop', stop_limit: 'Stop limit' };
export const brokerageTifLabel: Record<string, string> = { day: 'Day', gtc: 'Good till cancelled' };

export const brokerageAccountStatusLabel: Record<string, string> = { active: 'Active', restricted: 'Sell only', closed: 'Closed' };
export const brokerageAccountStatusBadge = (status: string) => (status === 'active' ? 'published' : status === 'closed' ? 'archived' : 'changed');

export const brokerageInstrumentStatusLabel: Record<string, string> = { active: 'Trading', halted: 'Halted', delisted: 'Delisted' };
export const brokerageInstrumentStatusBadge = (status: string) => (status === 'active' ? 'published' : status === 'halted' ? 'changed' : 'archived');

export const brokerageBehaviourLabel: Record<string, string> = { fill: 'Fills in full', partial: 'Fills in parts', reject: 'Rejects orders' };

export const brokerageEntryTypeLabel: Record<string, string> = { deposit: 'Deposit', withdrawal: 'Withdrawal', trade: 'Trade', correction: 'Correction' };

export const brokerageEventLabel: Record<string, string> = {
  placed: 'Placed', accepted: 'Accepted by the broker', rejected: 'Rejected', triggered: 'Stop reached', fill: 'Filled',
  cancelled: 'Cancelled', modified: 'Changed', expired: 'Expired',
};

/** A money value from the API, such as "$1,234.50" or "AED 1,234.50". */
export function brokerageMoney(m?: BrokerageMoney | null, signed = false): string {
  if (!m) return '—';
  const text = Math.abs(m.amount).toLocaleString('en-US', { style: 'currency', currency: m.currency, minimumFractionDigits: 2, maximumFractionDigits: 2 });
  const sign = m.minor < 0 ? '−' : signed && m.minor > 0 ? '+' : '';
  return `${sign}${text}`;
}

/** A price as the API gives it, in the instrument's currency. */
export function brokeragePrice(value?: number | null, currency = 'USD'): string {
  if (value === null || value === undefined) return '—';
  return value.toLocaleString('en-US', { style: 'currency', currency, minimumFractionDigits: 2, maximumFractionDigits: 6 });
}

export function brokerageQuantity(value?: number | null): string {
  if (value === null || value === undefined) return '—';
  return value.toLocaleString('en-US', { maximumFractionDigits: 8 });
}

export function brokeragePercent(value?: number | null): string {
  if (value === null || value === undefined) return '—';
  const sign = value > 0 ? '+' : value < 0 ? '−' : '';
  return `${sign}${Math.abs(value).toFixed(2)}%`;
}

export const brokerageTrend = (value?: number | null) => (!value ? '' : value > 0 ? 'bk-up' : 'bk-down');

/** "Buy 10 AAPL · Limit 190" */
export function brokerageOrderSummary(o: BrokerageOrder): string {
  const parts = [`${o.side === 'buy' ? 'Buy' : 'Sell'} ${brokerageQuantity(o.quantity)} ${o.symbol}`, brokerageOrderTypeLabel[o.type] ?? o.type];
  if (o.limitPrice != null) parts.push(`limit ${brokeragePrice(o.limitPrice)}`);
  if (o.stopPrice != null) parts.push(`stop ${brokeragePrice(o.stopPrice)}`);
  return parts.join(' · ');
}

/** The signed-in staff member's brokerage permissions, loaded once per page. */
export function useBrokerageAccess() {
  const client = useArabicDiracoClient();
  const access = ref<BrokerageAccess | null>(null);
  const accessError = ref('');
  async function loadAccess() {
    try {
      access.value = await client.brokerage.access();
    } catch (err) {
      accessError.value = errorMessage(err);
    }
  }
  return { access, accessError, loadAccess };
}
