// The one money shape of the Claimwick web frontend: the wire amount stays a
// decimal string beside its three-letter code, and arithmetic runs on scaled
// integers, never Number.
export type Money = {
  amount: string;
  currency: string;
};

// Renders one amount with its code, for example EUR 125.00.
export function formatMoney(money: Money): string {
  return `${money.currency} ${money.amount}`;
}
