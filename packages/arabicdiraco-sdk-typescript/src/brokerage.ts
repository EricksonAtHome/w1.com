/**
 * DIRACO Brokerage in simulation mode: practice accounts with simulated money, market, limit and stop orders, a
 * simulated broker and simulated prices. Nothing here moves real money or real securities; every amount comes from
 * the server's client ledger, never from a calculation in the browser.
 *
 * Money is given as `{ minor, currency, amount }`: `minor` is the exact value in cents, `amount` the same value as a
 * number for display.
 */

type Requester = <T>(path: string, init?: RequestInit) => Promise<T>;

const enc = encodeURIComponent;
const json = (method: string, body?: unknown): RequestInit => ({ method, body: JSON.stringify(body ?? {}) });

function query(params: Record<string, string | number | boolean | null | undefined>): string {
  const parts = Object.entries(params)
    .filter(([, v]) => v !== undefined && v !== null && v !== "" && v !== false)
    .map(([k, v]) => `${enc(k)}=${enc(String(v))}`);
  return parts.length ? `?${parts.join("&")}` : "";
}

export type BrokerageOrderSide = "buy" | "sell";
export type BrokerageOrderType = "market" | "limit" | "stop" | "stop_limit";
export type BrokerageTimeInForce = "day" | "gtc";
export type BrokerageOrderStatus =
  | "new" | "accepted" | "triggered" | "partially_filled" | "filled" | "cancelled" | "rejected" | "expired";
export type BrokerageAccountStatus = "active" | "restricted" | "closed";
export type BrokerageInstrumentStatus = "active" | "halted" | "delisted";
export type BrokerageSimulationBehaviour = "fill" | "partial" | "reject";

/** Order statuses that can still trade. */
export const BROKERAGE_OPEN_STATUSES: BrokerageOrderStatus[] = ["accepted", "triggered", "partially_filled"];

export interface BrokerageMoney {
  minor: number;
  currency: string;
  amount: number;
}

export interface BrokerageQuote {
  price: number;
  previousClose?: number | null;
  change?: number | null;
  changePercent?: number | null;
  atUtc: string;
  /** "simulated" or "manual" (set by staff): never a real market price in simulation mode. */
  source: string;
}

export interface BrokerageInstrument {
  id: string;
  symbol: string;
  name: string;
  kind: "stock" | "etf" | string;
  exchange: string;
  currency: string;
  isin?: string | null;
  sector?: string | null;
  quantityDecimals: number;
  priceTick: number;
  status: BrokerageInstrumentStatus | string;
  simulationBehaviour: BrokerageSimulationBehaviour | string;
  quote?: BrokerageQuote | null;
}

export interface BrokeragePriceBar {
  day: string;
  open: number;
  high: number;
  low: number;
  close: number;
  volume: number;
}

export interface BrokerageInstrumentDetail {
  instrument: BrokerageInstrument;
  bars: BrokeragePriceBar[];
  high52w?: number | null;
  low52w?: number | null;
  averageVolume?: number | null;
}

export interface BrokerageAccount {
  id: string;
  number: string;
  mode: "simulation" | string;
  baseCurrency: string;
  status: BrokerageAccountStatus | string;
  statusReason?: string | null;
  openedAtUtc: string;
}

export interface BrokerageCashBalance {
  currency: string;
  balance: BrokerageMoney;
  reserved: BrokerageMoney;
  available: BrokerageMoney;
}

export interface BrokeragePosition {
  instrumentId: string;
  symbol: string;
  name: string;
  currency: string;
  quantity: number;
  /** Shares held back by open sell orders. */
  reserved: number;
  cost: BrokerageMoney;
  averageCost: number;
  price?: number | null;
  marketValue?: BrokerageMoney | null;
  unrealisedGain?: BrokerageMoney | null;
  unrealisedGainPercent?: number | null;
  dayChangePercent?: number | null;
}

export interface BrokeragePortfolio {
  account: BrokerageAccount;
  cash: BrokerageCashBalance[];
  positions: BrokeragePosition[];
  totalValue: BrokerageMoney;
  investedValue: BrokerageMoney;
  buyingPower: BrokerageMoney;
  mode: "simulation" | string;
  /** Always shown with the numbers: the account holds practice money only. */
  notice: string;
}

export interface BrokerageOrder {
  id: string;
  clientOrderId: string;
  accountNumber: string;
  symbol: string;
  instrumentName: string;
  side: BrokerageOrderSide;
  type: BrokerageOrderType;
  timeInForce: BrokerageTimeInForce;
  quantity: number;
  limitPrice?: number | null;
  stopPrice?: number | null;
  status: BrokerageOrderStatus;
  filledQuantity: number;
  averageFillPrice?: number | null;
  filledValue: BrokerageMoney;
  fees: BrokerageMoney;
  reserved: BrokerageMoney;
  rejectReason?: string | null;
  tradingDay: string;
  placedBy: "customer" | "staff" | string;
  createdAtUtc: string;
  closedAtUtc?: string | null;
  canCancel: boolean;
  canModify: boolean;
  version: number;
}

export interface BrokerageOrderEvent {
  sequence: number;
  fromStatus?: string | null;
  toStatus: string;
  kind: string;
  reason?: string | null;
  atUtc: string;
}

export interface BrokerageExecution {
  id: string;
  execId: string;
  orderId: string;
  symbol: string;
  side: BrokerageOrderSide;
  quantity: number;
  price: number;
  value: BrokerageMoney;
  fee: BrokerageMoney;
  venue: string;
  priceSource: string;
  executedAtUtc: string;
  ledgerEntryNumber: number;
}

export interface BrokerageOrderDetail {
  order: BrokerageOrder;
  events: BrokerageOrderEvent[];
  executions: BrokerageExecution[];
}

export interface BrokerageOrderPreview {
  symbol: string;
  side: BrokerageOrderSide;
  type: BrokerageOrderType;
  quantity: number;
  price: number;
  estimatedValue: BrokerageMoney;
  estimatedFee: BrokerageMoney;
  estimatedTotal: BrokerageMoney;
  buyingPower: BrokerageMoney;
  sellableQuantity?: number | null;
  /** Why the order would be refused now; empty when it can be placed. */
  problems: string[];
}

export interface BrokerageActivityLine {
  entryNumber: number;
  type: "deposit" | "withdrawal" | "trade" | "correction" | string;
  description: string;
  atUtc: string;
  book: "cash" | "securities" | string;
  currency: string;
  cash?: BrokerageMoney | null;
  symbol?: string | null;
  quantity?: number | null;
  cashBalanceAfter?: BrokerageMoney | null;
}

export interface BrokeragePage<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}

export interface BrokerageOrderInput {
  symbol: string;
  side: BrokerageOrderSide;
  type?: BrokerageOrderType;
  timeInForce?: BrokerageTimeInForce;
  /** Give a quantity, or for a market order a cash amount (`notional`) instead. */
  quantity?: number;
  notional?: number;
  limitPrice?: number;
  stopPrice?: number;
  /** Your own id for this order: sending it again returns the first order instead of placing a second one. */
  clientOrderId?: string;
}

export interface BrokerageOrderChange {
  quantity?: number;
  limitPrice?: number;
  stopPrice?: number;
}

export interface BrokerageOrderQuery {
  /** A status, "open" or "closed". */
  status?: string;
  symbol?: string;
  /** Staff only: an account number. */
  account?: string;
  page?: number;
  pageSize?: number;
}

export interface BrokerageSettings {
  tradingEnabled: boolean;
  currency: string;
  maxOrderValue: BrokerageMoney;
  maxOpenOrders: number;
  maxSimulatedDeposits: BrokerageMoney;
  feeBasisPoints: number;
  feeMinimum: BrokerageMoney;
  mode: "simulation" | string;
  updatedAtUtc?: string | null;
  version: number;
}

export interface BrokerageSettingsInput {
  tradingEnabled?: boolean;
  maxOrderValue?: number;
  maxOpenOrders?: number;
  maxSimulatedDeposits?: number;
  feeBasisPoints?: number;
  feeMinimum?: number;
  /** The version you read; a change by someone else in between is refused (STALE_VERSION). */
  version?: number;
}

export interface BrokerageAdminAccount {
  account: BrokerageAccount;
  ownerUserId: string;
  ownerEmail?: string | null;
  cash: BrokerageMoney;
  positions: number;
  openOrders: number;
}

export interface BrokerageAdminAccountDetail {
  summary: BrokerageAdminAccount;
  portfolio: BrokeragePortfolio;
  recentOrders: BrokerageOrder[];
  activity: BrokeragePage<BrokerageActivityLine>;
}

export interface BrokerageInstrumentInput {
  symbol?: string;
  name?: string;
  kind?: string;
  exchange?: string;
  currency?: string;
  isin?: string | null;
  sector?: string | null;
  quantityDecimals?: number;
  priceTick?: number;
  status?: BrokerageInstrumentStatus;
  simulationBehaviour?: BrokerageSimulationBehaviour;
  /** Starting price of the simulated history of a new instrument. */
  startPrice?: number;
}

export interface BrokerageReconciliationBreak {
  id: string;
  runId: string;
  accountId: string;
  accountNumber: string;
  book: "cash" | "securities" | string;
  currency: string;
  symbol?: string | null;
  ledgerQuantity: number;
  brokerQuantity: number;
  ledgerCash: BrokerageMoney;
  brokerCash: BrokerageMoney;
  status: "open" | "resolved" | string;
  resolution?: string | null;
  createdAtUtc: string;
  resolvedAtUtc?: string | null;
}

export interface BrokerageReconciliationRun {
  id: string;
  adapter: string;
  accountsChecked: number;
  breaksFound: number;
  createdAtUtc: string;
}

export interface BrokerageReconciliation {
  lastRun?: BrokerageReconciliationRun | null;
  openBreaks: BrokerageReconciliationBreak[];
  runs: BrokerageReconciliationRun[];
}

export interface BrokerageOverview {
  accounts: number;
  activeAccounts: number;
  openOrders: number;
  ordersToday: number;
  executionsToday: number;
  tradedToday: BrokerageMoney;
  rejectedToday: number;
  openBreaks: number;
  tradingEnabled: boolean;
  mode: "simulation" | string;
  lastReconciliationUtc?: string | null;
}

/** What the signed-in staff member may do in the brokerage; the API checks each action again. */
export interface BrokerageAccess {
  readAccounts: boolean;
  updateAccounts: boolean;
  readOrders: boolean;
  cancelOrders: boolean;
  readInstruments: boolean;
  createInstruments: boolean;
  updateInstruments: boolean;
  readReconciliation: boolean;
  runReconciliation: boolean;
  resolveBreaks: boolean;
  requestCorrections: boolean;
  readSettings: boolean;
  manageSettings: boolean;
  any: boolean;
}

/** The input of approval operation `brokerage.correction`: a cash correction booked only after someone else approves. */
export interface BrokerageCorrectionInput {
  /** Account id. */
  account: string;
  /** Positive adds cash, negative takes it away. */
  amount: number;
  currency?: string;
  reason: string;
  /** The reconciliation break this corrects; it is resolved when the correction is booked. */
  break?: string;
}

/** A new request key for a deposit, withdrawal or order, so a retried request moves nothing twice. */
export function brokerageRequestKey(prefix = "req"): string {
  const random = typeof crypto !== "undefined" && "randomUUID" in crypto
    ? crypto.randomUUID().replace(/-/g, "")
    : `${Date.now().toString(36)}${Math.random().toString(36).slice(2, 12)}`;
  return `${prefix}-${random}`.slice(0, 64);
}

export class BrokerageApi {
  constructor(private readonly request: Requester) {}

  // ---------------------------------------------------------------- market (public)

  instruments(search?: string): Promise<BrokerageInstrument[]> {
    return this.request(`/api/v1/brokerage/instruments${query({ query: search })}`);
  }

  instrument(symbol: string, days = 130): Promise<BrokerageInstrumentDetail> {
    return this.request(`/api/v1/brokerage/instruments/${enc(symbol)}${query({ days })}`);
  }

  // ---------------------------------------------------------------- my practice account

  /** Your portfolio; the request fails with NOT_FOUND until you open a practice account. */
  portfolio(): Promise<BrokeragePortfolio> {
    return this.request("/api/v1/brokerage/me");
  }

  open(): Promise<BrokeragePortfolio> {
    return this.request("/api/v1/brokerage/me/open", json("POST"));
  }

  deposit(amount: number, idempotencyKey: string, currency?: string): Promise<BrokeragePortfolio> {
    return this.request("/api/v1/brokerage/me/deposits", json("POST", { amount, currency, idempotencyKey }));
  }

  withdraw(amount: number, idempotencyKey: string, currency?: string): Promise<BrokeragePortfolio> {
    return this.request("/api/v1/brokerage/me/withdrawals", json("POST", { amount, currency, idempotencyKey }));
  }

  activity(page = 1, pageSize = 50): Promise<BrokeragePage<BrokerageActivityLine>> {
    return this.request(`/api/v1/brokerage/me/activity${query({ page, pageSize })}`);
  }

  executions(): Promise<BrokerageExecution[]> {
    return this.request("/api/v1/brokerage/me/executions");
  }

  orders(q: BrokerageOrderQuery = {}): Promise<BrokeragePage<BrokerageOrder>> {
    return this.request(`/api/v1/brokerage/me/orders${query({ ...q })}`);
  }

  order(id: string): Promise<BrokerageOrderDetail> {
    return this.request(`/api/v1/brokerage/me/orders/${enc(id)}`);
  }

  preview(input: BrokerageOrderInput): Promise<BrokerageOrderPreview> {
    return this.request("/api/v1/brokerage/me/orders/preview", json("POST", input));
  }

  place(input: BrokerageOrderInput): Promise<BrokerageOrder> {
    return this.request("/api/v1/brokerage/me/orders", json("POST", input));
  }

  modify(id: string, change: BrokerageOrderChange): Promise<BrokerageOrder> {
    return this.request(`/api/v1/brokerage/me/orders/${enc(id)}`, json("PUT", change));
  }

  cancel(id: string): Promise<BrokerageOrder> {
    return this.request(`/api/v1/brokerage/me/orders/${enc(id)}/cancel`, json("POST"));
  }

  // ---------------------------------------------------------------- staff

  access(): Promise<BrokerageAccess> {
    return this.request("/api/v1/brokerage/admin/access");
  }

  overview(): Promise<BrokerageOverview> {
    return this.request("/api/v1/brokerage/admin/overview");
  }

  adminAccounts(q: { search?: string; status?: string; page?: number; pageSize?: number } = {}): Promise<BrokeragePage<BrokerageAdminAccount>> {
    return this.request(`/api/v1/brokerage/admin/accounts${query({ ...q })}`);
  }

  adminAccount(id: string): Promise<BrokerageAdminAccountDetail> {
    return this.request(`/api/v1/brokerage/admin/accounts/${enc(id)}`);
  }

  setAccountStatus(id: string, status: BrokerageAccountStatus, reason: string): Promise<BrokerageAdminAccount> {
    return this.request(`/api/v1/brokerage/admin/accounts/${enc(id)}/status`, json("PUT", { status, reason }));
  }

  adminOrders(q: BrokerageOrderQuery = {}): Promise<BrokeragePage<BrokerageOrder>> {
    return this.request(`/api/v1/brokerage/admin/orders${query({ ...q })}`);
  }

  adminOrder(id: string): Promise<BrokerageOrderDetail> {
    return this.request(`/api/v1/brokerage/admin/orders/${enc(id)}`);
  }

  adminCancel(id: string, reason: string): Promise<BrokerageOrder> {
    return this.request(`/api/v1/brokerage/admin/orders/${enc(id)}/cancel`, json("POST", { reason }));
  }

  adminInstruments(search?: string): Promise<BrokerageInstrument[]> {
    return this.request(`/api/v1/brokerage/admin/instruments${query({ query: search })}`);
  }

  createInstrument(input: BrokerageInstrumentInput): Promise<BrokerageInstrument> {
    return this.request("/api/v1/brokerage/admin/instruments", json("POST", input));
  }

  updateInstrument(symbol: string, input: BrokerageInstrumentInput): Promise<BrokerageInstrument> {
    return this.request(`/api/v1/brokerage/admin/instruments/${enc(symbol)}`, json("PUT", input));
  }

  /** Sets a simulated price by hand; open orders are worked at once. */
  setPrice(symbol: string, price: number): Promise<BrokerageInstrument> {
    return this.request(`/api/v1/brokerage/admin/instruments/${enc(symbol)}/price`, json("POST", { price }));
  }

  /** Moves every simulated price one step, as the market worker does. */
  stepMarket(): Promise<{ moved: number }> {
    return this.request("/api/v1/brokerage/admin/market/step", json("POST"));
  }

  settings(): Promise<BrokerageSettings> {
    return this.request("/api/v1/brokerage/admin/settings");
  }

  updateSettings(input: BrokerageSettingsInput): Promise<BrokerageSettings> {
    return this.request("/api/v1/brokerage/admin/settings", json("PUT", input));
  }

  reconciliation(): Promise<BrokerageReconciliation> {
    return this.request("/api/v1/brokerage/admin/reconciliation");
  }

  runReconciliation(): Promise<BrokerageReconciliation> {
    return this.request("/api/v1/brokerage/admin/reconciliation/runs", json("POST"));
  }

  resolveBreak(id: string, resolution: string): Promise<BrokerageReconciliationBreak> {
    return this.request(`/api/v1/brokerage/admin/reconciliation/breaks/${enc(id)}/resolve`, json("POST", { resolution }));
  }
}
