// The shared prop shapes of @litespec/ui-svelte: the labels, addresses,
// commands, columns, filters, load states and field groups every page type
// and composite reads. A route passes data and labels; it never passes layout.
export type Label = string; // already translated text
export type Href = string;

export type Command = {
  label: Label;
  href?: Href | undefined;
  onSelect?: (() => void) | undefined;
  tone?: "primary" | "secondary" | "danger" | undefined;
  disabled?: boolean | undefined;
};

export type Column<Row> = {
  key: keyof Row & string;
  label: Label;
  as?: "text" | "money" | "date" | "stateBadge" | "link" | undefined;
  align?: "start" | "end" | undefined;
  cell?: import("svelte").Snippet<[Row]> | undefined;
};

export type Filter = {
  key: string;
  label: Label;
  options?: { value: string; label: Label }[] | undefined;
  kind: "select" | "search" | "date";
};

export type LoadState = "loading" | "error" | "ready";

export type Field = {
  key: string;
  label: Label;
  value: unknown;
  as?: Column<never>["as"] | undefined;
};

export type FieldGroup = {
  title: Label;
  fields: Field[];
};
