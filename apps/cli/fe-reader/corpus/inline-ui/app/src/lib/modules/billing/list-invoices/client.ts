import { listInvoices } from "../../../../api-client/sdk.gen";

export async function loadInvoices(): Promise<unknown> {
  return listInvoices();
}
