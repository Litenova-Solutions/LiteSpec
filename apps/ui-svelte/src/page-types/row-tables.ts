// The tables a page type shows side by side, each over its own row type: the
// home work lists and the settings column groups. A page holds several of them
// at once, so the page itself names no row type; the route builds each table
// with `workList` or `columnsGroup`, which check the table against its own rows
// before the page receives it.
import type { RowData } from "@tanstack/table-core";
import type { Column, Command, Href, Label, LoadState } from "../types";

/** One waiting work queue of the home page, over its own rows. */
export type WorkList<Row> = {
  key: string;
  title: Label;
  description?: Label | undefined;
  columns: Column<Row>[];
  rows: Row[];
  rowKey: (row: Row) => string;
  rowHref: (row: Row) => Href;
  state: LoadState;
  empty: Label;
  errorText: Label;
  onRetry?: (() => void) | undefined;
};

/** One settings group that shows rows in columns, over its own rows. */
export type ColumnsGroup<Row> = {
  kind: "columns";
  key: string;
  title: Label;
  description?: Label | undefined;
  columns: Column<Row>[];
  rows: Row[];
  rowKey: (row: Row) => string;
  rowHref?: ((row: Row) => Href) | undefined;
  command?: Command | undefined;
  state: LoadState;
  errorText: Label;
  onRetry?: (() => void) | undefined;
};

/** A work list checked against its own rows, as the home page receives it. */
export type CheckedWorkList = WorkList<RowData>;

/** A columns group checked against its own rows, as the settings page receives it. */
export type CheckedColumnsGroup = ColumnsGroup<RowData>;

/**
 * Checks one work list against its own rows and hands it to the home page.
 * Its columns, key and link only ever receive the rows of the same list, so
 * widening the row type the page never reads keeps every call sound.
 */
export function workList<Row extends RowData>(list: WorkList<Row>): CheckedWorkList {
  return list as unknown as CheckedWorkList;
}

/**
 * Checks one columns group against its own rows and hands it to the settings
 * page. Its columns, key and link only ever receive the rows of the same
 * group, so widening the row type the page never reads keeps every call sound.
 */
export function columnsGroup<Row extends RowData>(group: ColumnsGroup<Row>): CheckedColumnsGroup {
  return group as unknown as CheckedColumnsGroup;
}
