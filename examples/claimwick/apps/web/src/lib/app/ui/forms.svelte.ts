// The one form creator of the Claimwick web frontend: every form validates
// its fields against a Zod schema extended with app rules, and shows one
// refusal sentence per field. Runes state lives here so each form keeps its
// values and errors without syncing blocks in the component.
import { z } from "zod";

export type FieldErrors = Record<string, string | undefined>;

export type SharedForm<T extends z.ZodTypeAny> = {
  values: z.infer<T>;
  errors: FieldErrors;
  set: <K extends keyof z.infer<T>>(field: K, value: z.infer<T>[K]) => void;
  validate: () => boolean;
};

export function createSharedForm<T extends z.ZodTypeAny>(schema: T, initial: z.infer<T>): SharedForm<T> {
  let values = $state<z.infer<T>>(initial);
  let errors = $state<FieldErrors>({});

  function set<K extends keyof z.infer<T>>(field: K, value: z.infer<T>[K]): void {
    values[field] = value;
    errors[String(field)] = undefined;
  }

  function validate(): boolean {
    const result = schema.safeParse(values);
    if (result.success) {
      errors = {};
      return true;
    }
    const fieldErrors: Record<string, string[] | undefined> = result.error.flatten().fieldErrors;
    const next: FieldErrors = {};
    for (const key of Object.keys(fieldErrors)) {
      const first = fieldErrors[key]?.[0];
      if (first !== undefined) {
        next[key] = first;
      }
    }
    errors = next;
    return false;
  }

  return { values, errors, set, validate };
}
