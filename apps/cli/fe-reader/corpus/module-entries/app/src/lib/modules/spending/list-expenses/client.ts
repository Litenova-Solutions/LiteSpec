import { listExpenses } from '../../../../api-client/client.gen';

export async function loadExpenses(): Promise<unknown> {
  return listExpenses();
}

export const expensesQueryKey = ['spending', 'list-expenses'] as const;
