// The query behind the fixture loan record: one key the record loader
// prefetches and the record page reads back.
import { readLoan } from "@fixture/api";

export const readLoanQueryKey = ["lending", "read-loan"] as const;

export type ReadLoanQueryInput = {
  loan: string;
};

export function readLoanQueryOptions(input: ReadLoanQueryInput) {
  return {
    queryKey: [...readLoanQueryKey, input.loan] as const,
    queryFn: () => loadLoan(input.loan),
  };
}

export async function loadLoan(loan: string) {
  return readLoan({ path: { loanId: loan } });
}
