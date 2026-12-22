import { readReceipt } from '../../../../api-client/client.gen';

export const receiptQueryKey = ['spending', 'receipts'] as const;

export async function loadReceipt(): Promise<unknown> {
  return readReceipt();
}
