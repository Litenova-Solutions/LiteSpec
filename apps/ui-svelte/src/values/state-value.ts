import type { StateValue } from "../types";

type Tone = StateValue["tone"];

const tones: readonly Tone[] = ["neutral", "info", "positive", "caution", "destructive"];

function isTone(tone: unknown): tone is Tone {
  return tones.some((known) => known === tone);
}

// Returns the value as a state when it holds a translated label and a known
// tone, or null when it does not, so a cell or fact draws a StateBadge only
// for a real state and plain text otherwise.
export function stateValueOf(value: unknown): StateValue | null {
  if (typeof value !== "object" || value === null) return null;
  if (!("label" in value) || !("tone" in value)) return null;
  const { label, tone } = value;
  if (typeof label !== "string" || !isTone(tone)) return null;
  return { label, tone };
}
