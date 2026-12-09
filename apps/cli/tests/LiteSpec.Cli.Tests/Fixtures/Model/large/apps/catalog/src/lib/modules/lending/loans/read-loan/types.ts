// The record behind the fixture loan record page: the read loan shaped for
// the record page.
export type ReadLoanRecord = {
  loan: string;
  copy: string;
  reader: string;
  dueDate: string;
};

export function toReadLoanRecord(loan: ReadLoanRecord | null): ReadLoanRecord | null {
  if (loan === null) {
    return null;
  }
  return {
    loan: loan.loan,
    copy: loan.copy,
    reader: loan.reader,
    dueDate: loan.dueDate,
  };
}
