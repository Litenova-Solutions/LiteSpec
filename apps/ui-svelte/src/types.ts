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

// One command a page runs in place with files the reader picks: the picker
// labels, whether it picks several files, the picked files, and the send the
// route runs with the picked files.
export type FileUpload = {
  label: Label;
  dropPrompt: Label;
  chosenLabel: Label;
  accept?: string | undefined;
  multiple?: boolean | undefined;
  error?: Label | undefined;
  disabled?: boolean | undefined;
  pending?: boolean | undefined;
  onFiles: (files: File[]) => void;
  onSend: () => void;
};

// The value a money cell holds: a decimal amount as text and its ISO 4217
// currency, drawn by Money.
export type MoneyValue = { amount: string; currency: string };

// The value a state cell holds: the translated state name and its tone,
// drawn by StateBadge.
export type StateValue = { label: Label; tone: "neutral" | "info" | "positive" | "caution" | "destructive" };

// The sort a sortable DataTable column requests: the column key and the
// direction the caller orders the rows in. The table draws the control and
// the state; the caller reads the rows and returns them ordered.
export type TableSort = { key: string; direction: "ascending" | "descending" };

// How a column or field draws its value. A date value is an ISO 8601 string
// drawn by DateTime.
export type ValueKind = "text" | "money" | "date" | "stateBadge" | "link";

// The keys of Row whose value is a T, so a column's kind matches its data.
type KeysHolding<Row, T> = { [K in keyof Row & string]: Row[K] extends T ? K : never }[keyof Row & string];

type ColumnCommon<Row> = {
  label: Label;
  align?: "start" | "end" | undefined;
  sortable?: boolean | undefined;
  cell?: import("svelte").Snippet<[Row]> | undefined;
};

export type Column<Row> = ColumnCommon<Row> &
  (
    | { key: keyof Row & string; as?: "text" | "link" | undefined }
    | { key: KeysHolding<Row, MoneyValue>; as: "money" }
    | { key: KeysHolding<Row, string>; as: "date" }
    | { key: KeysHolding<Row, StateValue>; as: "stateBadge" }
  );

// One filter of a list. A select offers its options, an option with an
// empty value clearing it. A date range is one filter over two values: from
// under key and to under toKey.
export type Filter =
  | { key: string; label: Label; kind: "search" }
  | { key: string; label: Label; kind: "select"; options: { value: string; label: Label }[] }
  | { key: string; label: Label; kind: "date" }
  | { key: string; label: Label; kind: "dateRange"; toKey: string; toLabel: Label };

export type LoadState = "loading" | "error" | "ready";

// The columns of the twelve-column field grid a field spans: a quarter, a
// third, a half, two thirds or the whole row.
export type FieldSpan = 3 | 4 | 6 | 8 | 12;

export type Field = {
  key: string;
  label: Label;
  value: unknown;
  as?: ValueKind | undefined;
  cell?: import("svelte").Snippet | undefined;
};

export type FieldGroup = {
  title: Label;
  fields: Field[];
};
