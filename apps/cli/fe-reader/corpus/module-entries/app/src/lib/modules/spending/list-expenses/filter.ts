export interface ExpenseFilter {
  text: string;
}

export function formatFilter(filter: ExpenseFilter): string {
  return filter.text;
}
