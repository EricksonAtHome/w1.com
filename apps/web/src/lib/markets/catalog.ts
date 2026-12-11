/** The stocks the market pages follow. Names and sectors only: prices always come from the data provider. */
export interface CatalogStock {
  symbol: string;
  name: string;
  sector: string;
}

export const STOCK_CATALOG: CatalogStock[] = [
  { symbol: 'AAPL', name: 'Apple Inc.', sector: 'Technology' },
  { symbol: 'MSFT', name: 'Microsoft Corporation', sector: 'Technology' },
  { symbol: 'NVDA', name: 'NVIDIA Corporation', sector: 'Technology' },
  { symbol: 'GOOGL', name: 'Alphabet Inc.', sector: 'Communication' },
  { symbol: 'AMZN', name: 'Amazon.com, Inc.', sector: 'Consumer' },
  { symbol: 'META', name: 'Meta Platforms, Inc.', sector: 'Communication' },
  { symbol: 'TSLA', name: 'Tesla, Inc.', sector: 'Consumer' },
  { symbol: 'AMD', name: 'Advanced Micro Devices, Inc.', sector: 'Technology' },
  { symbol: 'NFLX', name: 'Netflix, Inc.', sector: 'Communication' },
  { symbol: 'AVGO', name: 'Broadcom Inc.', sector: 'Technology' },
  { symbol: 'JPM', name: 'JPMorgan Chase & Co.', sector: 'Financials' },
  { symbol: 'V', name: 'Visa Inc.', sector: 'Financials' },
  { symbol: 'MA', name: 'Mastercard Incorporated', sector: 'Financials' },
  { symbol: 'BRK.B', name: 'Berkshire Hathaway Inc.', sector: 'Financials' },
  { symbol: 'LLY', name: 'Eli Lilly and Company', sector: 'Health care' },
  { symbol: 'JNJ', name: 'Johnson & Johnson', sector: 'Health care' },
  { symbol: 'XOM', name: 'Exxon Mobil Corporation', sector: 'Energy' },
  { symbol: 'KO', name: 'The Coca-Cola Company', sector: 'Consumer' },
  { symbol: 'MCD', name: "McDonald's Corporation", sector: 'Consumer' },
  { symbol: 'WMT', name: 'Walmart Inc.', sector: 'Consumer' }
];

/** Exchange-traded funds that track the big US indices, shown as the market overview. */
export const INDEX_FUNDS: CatalogStock[] = [
  { symbol: 'SPY', name: 'S&P 500', sector: 'SPDR S&P 500 ETF' },
  { symbol: 'QQQ', name: 'Nasdaq 100', sector: 'Invesco QQQ ETF' },
  { symbol: 'DIA', name: 'Dow Jones', sector: 'SPDR Dow Jones ETF' },
  { symbol: 'IWM', name: 'Russell 2000', sector: 'iShares Russell 2000 ETF' }
];

export const SECTORS = [...new Set(STOCK_CATALOG.map((s) => s.sector))];

export function catalogEntry(symbol: string): CatalogStock | undefined {
  return [...STOCK_CATALOG, ...INDEX_FUNDS].find((s) => s.symbol === symbol);
}
