// The one definition of the status tone. Blocks and helpers import the type
// from here; this file imports nothing, so no cycle runs through it.

export type StatusTone = 'neutral' | 'positive' | 'caution' | 'destructive' | 'info';
