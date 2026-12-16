// Written by litespec sync from the records. Edit the records, then run litespec sync.
export const castToday: string | null = null;
export const castTimeZone: string | null = null;

export interface CastFact {
  readonly term: string;
  readonly value: string;
}

export interface CastParty {
  readonly id: string;
  readonly key: string;
  readonly name: string;
  readonly uses: "product" | "appears-in-data";
  readonly description: string;
  readonly facts: readonly CastFact[];
}

export interface CastPerson {
  readonly id: string;
  readonly key: string;
  readonly name: string;
  readonly actor: string;
  readonly partyId: string | null;
  readonly email: string | null;
  readonly does: string;
}

export interface CastOccasion {
  readonly id: string;
  readonly key: string;
  readonly title: string;
  readonly occursOn: string | null;
  readonly place: string | null;
  readonly involves: readonly string[];
  readonly scene: string;
}

export interface CastFigure {
  readonly id: string;
  readonly key: string;
  readonly title: string;
  readonly term: string | null;
  readonly kind: string;
  readonly amount: string | null;
  readonly currency: string | null;
  readonly quantity: string | null;
  readonly unit: string | null;
  readonly percentage: string | null;
  readonly date: string | null;
  readonly count: number | null;
  readonly text: string | null;
}

export const castParties = [
] as const satisfies readonly CastParty[];

export const castPeople = [
  {
    id: "person/ava",
    key: "ava",
    name: "Ava",
    actor: "actor/health-visitor",
    partyId: null,
    email: "ava@example.com",
    does: "Opens the Health workspace to look over her recorded check-ins.",
  },
] as const satisfies readonly CastPerson[];

export const castOccasions = [
] as const satisfies readonly CastOccasion[];

export const castFigures = [
] as const satisfies readonly CastFigure[];

export function partyFact(party: CastParty, termId: string): string | null {
  const match = party.facts.find((fact) => fact.term === termId);
  return match ? match.value : null;
}

export function partyFacts(party: CastParty, termId: string): readonly string[] {
  return party.facts.filter((fact) => fact.term === termId).map((fact) => fact.value);
}
