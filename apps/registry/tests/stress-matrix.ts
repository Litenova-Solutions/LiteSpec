import type { Page } from "@playwright/test";

// The stress matrix of the registry showcase: the widths, themes, densities
// and stress modes every preview is visited under. A dimension is a row of one
// of these tables or a field of StressMode, never a copied test. An item that
// cannot satisfy a dimension yet is named in that dimension's allow list with
// the phase that adds it, so its rows are skipped and no assertion is weakened.

export interface MatrixViewport {
  width: number;
  height: number;
  // Phone widths carry the 44 px target rule (plan section 8.11).
  phone: boolean;
}

// 320 px is the reflow width of 400 percent zoom (WCAG 1.4.10); 1920 px is the
// widest desktop frame.
export const MATRIX_VIEWPORTS: readonly MatrixViewport[] = [
  { width: 320, height: 640, phone: true },
  { width: 390, height: 844, phone: true },
  { width: 768, height: 1024, phone: false },
  { width: 1280, height: 900, phone: false },
  { width: 1920, height: 1080, phone: false },
];

export const MATRIX_THEMES = ["light", "dark"] as const;
export type MatrixTheme = (typeof MATRIX_THEMES)[number];

export const MATRIX_DENSITIES = ["default", "compact"] as const;
export type MatrixDensity = (typeof MATRIX_DENSITIES)[number];

export interface StressMode {
  id: string;
  // Long text: the preview's stress content (the stress=1 parameter).
  stress: boolean;
  // The preview locale. "nl" is the Dutch locale the Preview ships.
  locale: "en" | "nl";
  // Pseudo-locale: every text node gains accented letters and about 40 percent more text.
  pseudoLocale: boolean;
  // Text spacing (WCAG 1.4.12) applied to every element after load.
  textSpacing: boolean;
  forcedColors: boolean;
  reducedMotion: boolean;
  direction: "ltr" | "rtl";
}

export const NORMAL_MODE: StressMode = {
  id: "normal",
  stress: false,
  locale: "en",
  pseudoLocale: false,
  textSpacing: false,
  forcedColors: false,
  reducedMotion: false,
  direction: "ltr",
};

export const STRESS_MODES: readonly StressMode[] = [
  NORMAL_MODE,
  { ...NORMAL_MODE, id: "long-text", stress: true },
  { ...NORMAL_MODE, id: "pseudo-locale", stress: true, pseudoLocale: true },
  { ...NORMAL_MODE, id: "dutch-locale", locale: "nl" },
  { ...NORMAL_MODE, id: "text-spacing", textSpacing: true },
  { ...NORMAL_MODE, id: "forced-colors", forcedColors: true },
  { ...NORMAL_MODE, id: "reduced-motion", stress: true, reducedMotion: true },
  { ...NORMAL_MODE, id: "right-to-left", direction: "rtl" },
];

// The modes the width, theme and density grid visits. Every other mode runs at
// the stress widths below, so each mode is visited at a phone and a desktop width.
const GRID_MODE_IDS: readonly string[] = ["normal", "long-text"];
const STRESS_MODE_WIDTHS: readonly number[] = [320, 1920];

// Items that declare the density presets: a data-density attribute on an
// ancestor sets the spacing token (contracts.md, Tokens). Phase 2 adds each
// item here as it gains the presets. Every other item runs at the default
// density only.
export const DENSITY_SUPPORTED: readonly string[] = [];

// Every item is held to 44 px at phone width: the touch rule in the L0 tokens
// gives every control that size, and a toggle counts its label's hit area.
export const TARGET_MIN_PX = 24;
export const PHONE_TARGET_MIN_PX = 44;

export interface MatrixRow {
  viewport: MatrixViewport;
  theme: MatrixTheme;
  density: MatrixDensity;
  mode: StressMode;
}

function viewportAt(width: number): MatrixViewport {
  const viewport = MATRIX_VIEWPORTS.find((candidate) => candidate.width === width);
  if (viewport === undefined) throw new Error(`no matrix viewport at ${width}px`);
  return viewport;
}

function densitiesFor(slug: string): readonly MatrixDensity[] {
  return DENSITY_SUPPORTED.includes(slug) ? MATRIX_DENSITIES : ["default"];
}

// Every width, theme and density, with the normal and long-text modes.
export function gridRows(slug: string): MatrixRow[] {
  const rows: MatrixRow[] = [];
  for (const viewport of MATRIX_VIEWPORTS)
    for (const theme of MATRIX_THEMES)
      for (const density of densitiesFor(slug))
        for (const mode of STRESS_MODES)
          if (GRID_MODE_IDS.includes(mode.id)) rows.push({ viewport, theme, density, mode });
  return rows;
}

// Every stress mode that the grid does not visit, at each stress width and theme.
export function stressModeRows(): MatrixRow[] {
  const rows: MatrixRow[] = [];
  for (const mode of STRESS_MODES)
    if (!GRID_MODE_IDS.includes(mode.id))
      for (const width of STRESS_MODE_WIDTHS)
        for (const theme of MATRIX_THEMES)
          rows.push({ viewport: viewportAt(width), theme, density: "default", mode });
  return rows;
}

// Every stress mode at a phone width in both themes, for the accessibility scan.
export function accessibilityRows(): MatrixRow[] {
  const rows: MatrixRow[] = [];
  for (const mode of STRESS_MODES)
    for (const theme of MATRIX_THEMES)
      rows.push({ viewport: viewportAt(390), theme, density: "default", mode });
  return rows;
}

export function describeRow(slug: string, row: MatrixRow): string {
  return (
    `${slug} at ${row.viewport.width}px theme=${row.theme} density=${row.density} ` +
    `mode=${row.mode.id}`
  );
}

const TEXT_SPACING_CSS =
  "* { line-height: 1.5 !important; letter-spacing: 0.12em !important; " +
  "word-spacing: 0.16em !important; } " +
  "p { margin-bottom: 2em !important; }";

const ACCENTS: Readonly<Record<string, string>> = {
  a: "à",
  e: "é",
  i: "ï",
  o: "ö",
  u: "ü",
  c: "ç",
  n: "ñ",
  y: "ý",
  A: "À",
  E: "É",
  I: "Ï",
  O: "Ö",
  U: "Ü",
  C: "Ç",
  N: "Ñ",
  Y: "Ý",
};

// Accents every vowel and c, n, y, then appends about 40 percent more text, as
// short words, to each text node, so the pseudo-locale reads longer than English.
async function pseudoLocalize(page: Page): Promise<void> {
  await page.evaluate((accents: Record<string, string>) => {
    const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
    const nodes: Text[] = [];
    while (walker.nextNode()) {
      const node = walker.currentNode as Text;
      const parentTag = node.parentElement?.tagName ?? "";
      if (parentTag === "SCRIPT" || parentTag === "STYLE") continue;
      if (node.data.trim() === "") continue;
      nodes.push(node);
    }
    for (const node of nodes) {
      const accented = node.data.replace(/[aeioucnyAEIOUCNY]/g, (letter) => accents[letter] ?? letter);
      // The padding is whole short words, as a translation is, so it wraps.
      const extraLength = Math.ceil(node.data.trim().length * 0.4);
      const extra = Array.from({ length: Math.ceil(extraLength / 4) }, () => "éééé").join(" ");
      node.data = `${accented} ${extra}`;
    }
  }, ACCENTS);
}

// Applies the mode's post-load transforms and the density preset. A mode that
// changes the page before load (the locale, the media features) is set by the
// caller through the URL and emulateMedia.
export async function applyPostLoad(
  page: Page,
  mode: StressMode,
  density: MatrixDensity,
): Promise<void> {
  if (mode.pseudoLocale) await pseudoLocalize(page);
  if (mode.textSpacing) await page.addStyleTag({ content: TEXT_SPACING_CSS });
  await page.evaluate(
    ({ direction, value }: { direction: string; value: string }) => {
      document.documentElement.dir = direction;
      document.documentElement.dataset.density = value;
    },
    { direction: mode.direction, value: density },
  );
}
