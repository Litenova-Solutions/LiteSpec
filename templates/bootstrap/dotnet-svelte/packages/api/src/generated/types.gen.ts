export interface PlaceOrderRequest {
  reference: string;
  subtotal: number;
  currencyCode?: string;
}

export interface PlaceOrderResponse {
  orderId: string;
  reference: string;
  vatAmount: number;
  grossTotal: number;
  state: string;
}

export interface ConfirmOrderResponse {
  orderId: string;
  state: string;
  confirmedAt: string;
}

export interface RefundOrderRequest {
  amount: number;
}

export interface RefundOrderResponse {
  orderId: string;
  state: string;
  refundedAmount: number;
  remainingRefundable: number;
  refundedAt: string;
}

export interface ListOrdersResponseItem {
  orderId: string;
  reference: string;
  subtotal: number;
  vatAmount: number;
  grossTotal: number;
  refundedAmount: number;
  currency: string;
  state: string;
  placedAt: string;
}

export interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  code?: string;
}
