import { listExpenses } from '../../api-client/client.gen';

export async function refreshSession(): Promise<unknown> {
  return listExpenses();
}
