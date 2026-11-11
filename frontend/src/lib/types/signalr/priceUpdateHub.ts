// Auto-derived from Constants/SignalRMethods.cs (PriceUpdate).
// Single source of truth for PriceUpdateHub broadcast payloads.

export interface ReceivePriceUpdatePayload {
  boatId: number;
  oldPrice: number;
  newPrice: number;
  changeAmount: number;
  changePercent: number;
  currency?: string;
  source?: string;
  timestamp: string;
}

export interface ReceiveMarketTrendUpdatePayload {
  category: string;
  segment?: string;
  averagePrice?: number;
  medianPrice?: number;
  changePercent?: number;
  data?: Record<string, unknown>;
  timestamp: string;
}

export interface ReceiveMarketAlertPayload {
  alertId: string;
  category: string;
  severity: 'info' | 'warning' | 'critical';
  message: string;
  data?: Record<string, unknown>;
  timestamp: string;
}

export interface PriceUpdateHubEvents {
  ReceivePriceUpdate: ReceivePriceUpdatePayload;
  ReceiveMarketTrendUpdate: ReceiveMarketTrendUpdatePayload;
  ReceiveMarketAlert: ReceiveMarketAlertPayload;
}
