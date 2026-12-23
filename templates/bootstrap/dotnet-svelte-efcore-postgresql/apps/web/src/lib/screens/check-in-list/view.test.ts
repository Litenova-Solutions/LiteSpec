// The unit tests of the check-in list view: the state wording rule the
// list screen draws its rows by, with the token kept when no word exists.
import { describe, expect, it } from "vitest";
import { toListRowsWithStateLabels } from "./view.ts";

describe("toListRowsWithStateLabels", () => {
  it("words a known state token and keeps the other row facts", () => {
    const rows = toListRowsWithStateLabels(
      [{ checkInId: "c1", recordedAt: "2026-01-15T10:30:00Z", note: "Morning", state: "recorded" }],
      { recorded: "Recorded" },
    );
    expect(rows).toEqual([
      { checkInId: "c1", recordedAt: "2026-01-15T10:30:00Z", note: "Morning", state: "Recorded" },
    ]);
  });

  it("keeps the stored token when the dictionary has no word for it", () => {
    const rows = toListRowsWithStateLabels(
      [{ checkInId: "c2", recordedAt: "2026-01-16T10:30:00Z", note: "-", state: "archived" }],
      { recorded: "Recorded" },
    );
    expect(rows[0]?.state).toBe("archived");
  });

  it("draws no rows for an empty list", () => {
    expect(toListRowsWithStateLabels([], { recorded: "Recorded" })).toEqual([]);
  });
});
