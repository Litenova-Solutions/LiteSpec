import { submitExpense } from '../../../../api-client/client.gen';

export async function submitExpenseCommand(): Promise<unknown> {
  return submitExpense();
}
