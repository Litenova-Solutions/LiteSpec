import type {
  ConfirmOrderResponse,
  ListOrdersResponseItem,
  PlaceOrderRequest,
  PlaceOrderResponse,
  ProblemDetails,
  RefundOrderRequest,
  RefundOrderResponse,
} from './types.gen.js';

export type ApiResult<T> =
  | { ok: true; data: T }
  | { ok: false; problem: ProblemDetails };

async function requestJson<T>(url: string, init?: RequestInit): Promise<ApiResult<T>> {
  const response = await fetch(url, {
    headers: { 'content-type': 'application/json', ...init?.headers },
    ...init,
  });

  if (response.ok) {
    return { ok: true, data: (await response.json()) as T };
  }

  let problem: ProblemDetails = { title: response.statusText, status: response.status };
  try {
    problem = (await response.json()) as ProblemDetails;
  } catch {
    // Keep HTTP status fallback when response has no JSON body.
  }

  return { ok: false, problem };
}

export function listOrders(baseUrl = ''): Promise<ApiResult<ListOrdersResponseItem[]>> {
  return requestJson<ListOrdersResponseItem[]>(`${baseUrl}/api/ordering/orders`);
}

export function placeOrder(
  body: PlaceOrderRequest,
  baseUrl = '',
): Promise<ApiResult<PlaceOrderResponse>> {
  return requestJson<PlaceOrderResponse>(`${baseUrl}/api/ordering/orders`, {
    method: 'POST',
    body: JSON.stringify(body),
  });
}

export function confirmOrder(
  orderId: string,
  baseUrl = '',
): Promise<ApiResult<ConfirmOrderResponse>> {
  return requestJson<ConfirmOrderResponse>(`${baseUrl}/api/ordering/orders/${orderId}/confirm`, {
    method: 'POST',
  });
}

export function refundOrder(
  orderId: string,
  body: RefundOrderRequest,
  baseUrl = '',
): Promise<ApiResult<RefundOrderResponse>> {
  return requestJson<RefundOrderResponse>(`${baseUrl}/api/ordering/orders/${orderId}/refund`, {
    method: 'POST',
    body: JSON.stringify(body),
  });
}
