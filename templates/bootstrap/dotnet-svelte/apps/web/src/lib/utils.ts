// The class-name join of the __PROJECT__ web app: the cn() helper the inline
// primitives and the registry blocks use to merge conditional classes.
export function cn(...inputs: (string | false | null | undefined)[]): string {
  return inputs.filter((input) => typeof input === "string" && input !== "").join(" ");
}
