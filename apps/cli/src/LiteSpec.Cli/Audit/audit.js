// One audit pass over the rendered page. The browser evaluates this function with either
// the primary selector string or an audit configuration object and reads back a JSON string.
// Each detector below names one audit code; the C# side attaches the route, width, state and
// scheme and merges identical findings across widths.
(input) => {
  const config = typeof input === 'string'
    ? { primarySelector: input }
    : (input && typeof input === 'object' ? input : {});

  const primarySelector = config.primarySelector || '[data-variant=primary]';
  const expectedLang = typeof config.expectedLang === 'string' && config.expectedLang.trim().length > 0
    ? config.expectedLang.trim()
    : null;
  const isAnonymous = Boolean(config.isAnonymous);
  const mode = config.mode || 'audit';

  const findings = [];

  const report = (code, selector, message) => {
    findings.push({ code, selector, message });
  };

  const transparent = (color) => color === 'rgba(0, 0, 0, 0)' || color === 'transparent';

  const visible = (element) => {
    if (!(element instanceof Element)) {
      return false;
    }

    const rect = element.getBoundingClientRect();

    if (rect.width === 0 || rect.height === 0) {
      return false;
    }

    const style = getComputedStyle(element);

    return style.display !== 'none' && style.visibility !== 'hidden' && style.visibility !== 'collapse';
  };

  const backgroundOf = (element) => getComputedStyle(element).backgroundColor;

  const hasBackground = (element) => !transparent(backgroundOf(element));

  const sideMax = (element, names, read) => {
    const style = getComputedStyle(element);
    let max = 0;

    for (const name of names) {
      max = Math.max(max, read(style, name));
    }

    return max;
  };

  const sides = ['Top', 'Right', 'Bottom', 'Left'];

  const hasBorder = (element) => {
    const style = getComputedStyle(element);

    return sides.some(
      (side) => parseFloat(style['border' + side + 'Width']) > 0 && style['border' + side + 'Style'] !== 'none');
  };

  const radiusOf = (element) => sideMax(
    element,
    ['borderTopLeftRadius', 'borderTopRightRadius', 'borderBottomRightRadius', 'borderBottomLeftRadius'],
    (style, name) => parseFloat(style[name]));

  const paddingOf = (element) => sideMax(
    element,
    ['paddingTop', 'paddingRight', 'paddingBottom', 'paddingLeft'],
    (style, name) => parseFloat(style[name]));

  // A surface reads as a box: its own fill and border, rounded or padded. An outline
  // alone never qualifies, so focus rings cannot report here.
  const isBox = (element) => visible(element)
    && hasBackground(element)
    && hasBorder(element)
    && (radiusOf(element) > 0 || paddingOf(element) > 0);

  // Elements the nesting check never reads as a surface.
  // A link or button styled as a button, a search box or a label is a control, not a surface.
  const nestingIgnored = (element) => element.matches(
    'input,select,textarea,button,a,label,[role="button"],[role="search"],[data-variant],table,thead,tbody,tfoot,tr,td,th,script,style,noscript,template')
    // A badge, a step marker or a chip is too small to frame content.
    || element.getBoundingClientRect().height < 32
    // An inline element, such as a chip that wraps on a phone, flows with the text.
    || getComputedStyle(element).display.startsWith('inline')
    // A wrapper that draws the boundary of the field inside it is part of the control.
    || element.matches(':has(> input, > select, > textarea)');

  const selectorOf = (element) => {
    if (!(element instanceof Element)) {
      return 'page';
    }

    if (element.id) {
      return '#' + (window.CSS && window.CSS.escape ? window.CSS.escape(element.id) : element.id);
    }

    const parts = [];
    let node = element;

    while (node && node.nodeType === 1 && parts.length < 4 && node.tagName !== 'BODY' && node.tagName !== 'HTML') {
      let part = node.tagName.toLowerCase();
      const parent = node.parentElement;

      if (parent) {
        const siblings = Array.from(parent.children).filter((child) => child.tagName === node.tagName);

        if (siblings.length > 1) {
          part += ':nth-of-type(' + (siblings.indexOf(node) + 1) + ')';
        }
      }

      parts.unshift(part);
      node = parent;
    }

    return parts.join(' > ') || element.tagName.toLowerCase();
  };

  const overlaySelector = '[role="dialog"],[role="alertdialog"],dialog[open],[data-dialog-content][data-state="open"],[data-slot="dialog-content"],[data-slot="sheet-content"],[data-slot="drawer-content"],[data-cmdk-root],[data-command-palette]';

  if (mode === 'overlay-count') {
    const triggers = Array.from(document.querySelectorAll('[data-dialog-trigger]')).filter(visible);
    return JSON.stringify({ count: triggers.length });
  }

  if (mode === 'overlay-click') {
    for (const previous of document.querySelectorAll('[data-litespec-audit-trigger]')) {
      previous.removeAttribute('data-litespec-audit-trigger');
    }

    const triggers = Array.from(document.querySelectorAll('[data-dialog-trigger]')).filter(visible);
    const index = typeof config.triggerIndex === 'number' ? config.triggerIndex : 0;
    const trigger = triggers[index];

    if (!trigger) {
      return JSON.stringify({ clicked: false, selector: '[data-dialog-trigger]' });
    }

    trigger.setAttribute('data-litespec-audit-trigger', 'active');
    if (typeof trigger.focus === 'function') {
      trigger.focus();
    }
    trigger.click();

    return JSON.stringify({ clicked: true, selector: selectorOf(trigger) });
  }

  if (mode === 'overlay-open-check') {
    const overlays = Array.from(document.querySelectorAll(overlaySelector)).filter(visible);
    const triggerSelector = config.triggerSelector || '[data-dialog-trigger]';

    if (overlays.length === 0) {
      report('overlay-open-failed', triggerSelector, 'Activating a dialog trigger opened no visible overlay.');
      return JSON.stringify(findings);
    }

    const overlay = overlays[overlays.length - 1];
    const rect = overlay.getBoundingClientRect();
    const sel = selectorOf(overlay);
    const vw = window.innerWidth;
    const vh = window.innerHeight;

    if (rect.left < -1 || rect.top < -1 || rect.right > vw + 1 || rect.bottom > vh + 1) {
      report('overlay-position-invalid', sel, 'An open overlay overflows the viewport bounds.');
    }

    const isEdgeDrawer = overlay.matches('[data-side],[data-slot="sheet-content"],[data-slot="drawer-content"]');
    const isFullScreen = rect.width >= vw - 2 && rect.height >= vh - 2;

    if (!isEdgeDrawer && !isFullScreen) {
      if (rect.left <= 1 && rect.top <= 1) {
        report('overlay-position-invalid', sel, 'An open overlay sits at (0,0) instead of centered in the viewport.');
      } else {
        const centerDiff = Math.abs((rect.left + rect.width / 2) - vw / 2);
        const tolerance = Math.max(24, vw * 0.05);

        if (centerDiff > tolerance) {
          report('overlay-position-invalid', sel, 'An open overlay is not horizontally centered in the viewport.');
        }
      }
    }

    return JSON.stringify(findings);
  }

  if (mode === 'overlay-close-check') {
    const remaining = Array.from(document.querySelectorAll(overlaySelector)).filter(visible);

    for (const overlay of remaining) {
      report('overlay-escape-failed', selectorOf(overlay), 'Pressing Escape did not close the open overlay.');
    }

    if (remaining.length === 0) {
      const bodyOverflow = document.body ? document.body.style.overflow : '';
      const rootOverflow = document.documentElement ? document.documentElement.style.overflow : '';

      if (bodyOverflow === 'hidden' || rootOverflow === 'hidden') {
        report('overlay-scroll-locked', 'body', 'Page scroll remained locked after closing the overlay with Escape.');
      }
    }

    const trigger = document.querySelector('[data-litespec-audit-trigger="active"]');

    if (trigger) {
      const active = document.activeElement;
      const returned = active && (active === trigger || trigger.contains(active));

      if (!returned && visible(trigger) && (!active || active === document.body || active === document.documentElement)) {
        report('overlay-focus-lost', selectorOf(trigger), 'Focus did not return to the trigger after closing the overlay.');
      }

      trigger.removeAttribute('data-litespec-audit-trigger');
    }

    return JSON.stringify(findings);
  }

  const nearestBackground = (element) => {
    let node = element.parentElement;

    while (node) {
      if (hasBackground(node)) {
        return backgroundOf(node);
      }

      node = node.parentElement;
    }

    return null;
  };

  // A box inside an ancestor box: the inner surface draws its own border.
  for (const element of document.querySelectorAll('*')) {
    if (!isBox(element) || nestingIgnored(element)) {
      continue;
    }

    let ancestor = element.parentElement;

    while (ancestor && ancestor.tagName !== 'BODY' && ancestor.tagName !== 'HTML') {
      if (isBox(ancestor) && !nestingIgnored(ancestor)) {
        report('surface-nesting-invalid', selectorOf(element), 'A surface inside another surface draws its own border.');
        break;
      }

      ancestor = ancestor.parentElement;
    }
  }

  // A header, a marked surface, or a padded rounded box that shares its fill with the
  // surface behind it while drawing no border of its own.
  const contrastCandidates = new Set(document.querySelectorAll('thead,[data-surface]'));

  for (const element of document.querySelectorAll('*')) {
    if (visible(element) && paddingOf(element) > 0 && radiusOf(element) > 0) {
      contrastCandidates.add(element);
    }
  }

  for (const element of contrastCandidates) {
    if (!visible(element)) {
      continue;
    }

    const behind = nearestBackground(element);

    if (behind === null) {
      continue;
    }

    // A header reads its fill from itself, its first row or its first cell; any other
    // candidate without a fill of its own draws no surface and is skipped.
    const filled = element.tagName === 'THEAD'
      ? [element, element.querySelector('tr'), element.querySelector('th,td')].find((node) => node && hasBackground(node))
      : (hasBackground(element) ? element : null);

    if (!filled || element.matches('a,button,[role="button"],[data-variant]')) {
      continue;
    }

    const own = backgroundOf(filled);

    if (own === behind && !hasBorder(element)) {
      report('surface-contrast-failed', selectorOf(element), 'A surface shares its fill with the surface behind it.');
    }
  }

  // A field whose nearest filled ancestor is the page itself.
  for (const field of document.querySelectorAll('input,select,textarea')) {
    if ((field.tagName === 'INPUT' && field.type === 'hidden') || !visible(field)) {
      continue;
    }

    let filled = field.parentElement;

    while (filled && !hasBackground(filled)) {
      filled = filled.parentElement;
    }

    // A control in the page header (a period switcher, a search box) belongs to the header.
    if (field.closest('header,[role="search"],[role="toolbar"]')) {
      continue;
    }

    if (filled && (filled.tagName === 'BODY' || filled.tagName === 'HTML' || filled.tagName === 'MAIN')) {
      report('field-surface-missing', selectorOf(field), 'A field sits on the page background.');
    }
  }

  // A short-valued field that spans the form: a code or short entry, a date, or a number.
  for (const field of document.querySelectorAll('input')) {
    if (!visible(field) || field.type === 'hidden') {
      continue;
    }

    const limit = parseInt(field.getAttribute('maxlength') || '', 10);
    const short = (Number.isFinite(limit) && limit <= 10)
      || field.type === 'date'
      || field.type === 'number'
      || field.getAttribute('inputmode') === 'decimal'
      || field.getAttribute('inputmode') === 'numeric';

    if (!short) {
      continue;
    }

    const form = field.closest('form');

    if (!form) {
      continue;
    }

    const width = field.getBoundingClientRect().width;
    const formWidth = form.getBoundingClientRect().width;

    if (width > 320 && formWidth > 0 && width > 0.6 * formWidth) {
      report('field-width-invalid', selectorOf(field), 'A short field spans the form.');
    }
  }

  // Sibling buttons in one flex row: one size, and never one action alone on the last line.
  const buttonSelector = 'button,input[type="button"],input[type="submit"],input[type="reset"],[role="button"]';
  const controlSelector = 'button,input:not([type="hidden"]):not([type="checkbox"]):not([type="radio"]),select,[role="button"],a[data-variant]';
  const buttonHeightReported = new Set();

  for (const group of document.querySelectorAll('*')) {
    if (!(group instanceof Element)) {
      continue;
    }

    const style = getComputedStyle(group);

    if ((style.display !== 'flex' && style.display !== 'inline-flex') || style.flexDirection !== 'row') {
      continue;
    }

    const buttons = Array.from(group.children)
      .filter((child) => child instanceof Element && child.matches(buttonSelector) && visible(child));

    if (buttons.length < 2) {
      continue;
    }

    if (new Set(buttons.map((button) => button.offsetHeight)).size > 1) {
      buttonHeightReported.add(group);
      report('action-group-invalid', selectorOf(group), 'Actions in one group have different sizes.');
    }

    if (style.flexWrap !== 'nowrap') {
      const rows = new Map();

      for (const button of buttons) {
        const row = rows.get(button.offsetTop) || [];
        row.push(button);
        rows.set(button.offsetTop, row);
      }

      if (rows.size > 1) {
        const tops = Array.from(rows.keys()).sort((left, right) => left - right);
        const last = rows.get(tops[tops.length - 1]) || [];

        if (last.length === 1 && tops.slice(0, -1).some((top) => (rows.get(top) || []).length >= 2)) {
          report('action-group-invalid', selectorOf(group), 'An action group strands one action on its own row.');
        }
      }
    }
  }

  // Sensor 2: Control uniformity (buttons, inputs, selects inside ActionBar, FieldRow, or control rows).
  const controlGroupSeen = new Set();
  const controlContainers = document.querySelectorAll('[data-action-bar],[data-field-row],[data-slot="action-bar"],[data-slot="field-row"],.action-bar,.field-row,form [class*="flex"],form [class*="grid"]');

  for (const group of controlContainers) {
    if (!(group instanceof Element) || !visible(group) || controlGroupSeen.has(group) || group.closest('table,nav')) {
      continue;
    }

    controlGroupSeen.add(group);
    const controls = [];

    for (const child of Array.from(group.children)) {
      if (!(child instanceof Element) || !visible(child)) {
        continue;
      }

      if (child.matches(controlSelector)) {
        controls.push(child);
      } else {
        const nested = Array.from(child.querySelectorAll(controlSelector)).filter(visible);

        if (nested.length === 1) {
          controls.push(nested[0]);
        }
      }
    }

    if (controls.length < 2) {
      continue;
    }

    // Group controls on the same visual row (vertical projection overlaps).
    const rows = [];

    for (const control of controls) {
      const rect = control.getBoundingClientRect();
      let placed = false;

      for (const row of rows) {
        const ref = row[0].rect;

        if (Math.min(rect.bottom, ref.bottom) > Math.max(rect.top, ref.top)) {
          row.push({ el: control, rect });
          placed = true;
          break;
        }
      }

      if (!placed) {
        rows.push([{ el: control, rect }]);
      }
    }

    for (const row of rows) {
      if (row.length < 2) {
        continue;
      }

      const heights = row.map((item) => item.rect.height);
      const centers = row.map((item) => item.rect.top + item.rect.height / 2);
      const heightDiff = Math.max.apply(null, heights) - Math.min.apply(null, heights);
      const centerDiff = Math.max.apply(null, centers) - Math.min.apply(null, centers);
      const allDirectButtons = row.every((item) => item.el.parentElement === group && item.el.matches(buttonSelector));

      if (heightDiff > 0.5 && !(allDirectButtons && buttonHeightReported.has(group))) {
        report(
          'control-uniformity-invalid',
          selectorOf(group),
          'Controls in one row differ in height by ' + Math.round(heightDiff) + 'px.');
        break;
      }

      if (centerDiff > 1) {
        report(
          'control-uniformity-invalid',
          selectorOf(group),
          'Controls in one row misalign vertically by ' + centerDiff.toFixed(1) + 'px.');
        break;
      }
    }
  }

  // More than one primary action inside the main landmark.
  const scope = document.querySelector('main') || document.body;
  let primaries = [];

  try {
    primaries = Array.from(scope.querySelectorAll(primarySelector)).filter(visible);
  } catch (error) {
    throw new Error("The primary selector '" + primarySelector + "' is not valid CSS: " + error.message);
  }

  if (primaries.length > 1) {
    report('primary-action-duplicate', selectorOf(scope), 'The view shows ' + primaries.length + ' primary actions.');
  }

  // A column whose body cells mostly parse as numbers or money but aligns to the start.
  // Currency signs stay as escapes so this file holds ASCII only.
  const money = /^\s*(?:[A-Z]{3}\s?|[$\u20AC\u00A3\u00A5\u20B9]\s?)?[-+\u2212]?[0-9][0-9.,\s\u00A0\u202F]*\s*(?:[A-Z]{3}|[%])?\s*$/;
  // An amount or a measured number carries a currency, a decimal part or a percent sign.
  // A bare run of digits is an identifier (an account code, a year) and reads from the start.
  const measured = (text) => money.test(text) && /[A-Z]{3}|[$\u20AC\u00A3\u00A5\u20B9%]|[.,][0-9]/.test(text);

  for (const table of document.querySelectorAll('table')) {
    if (!visible(table)) {
      continue;
    }

    const rows = Array.from(table.querySelectorAll('tr'))
      .filter((row) => !row.closest('thead') && !row.closest('tfoot'));

    const widths = rows.map(
      (row) => Array.from(row.cells).filter((cell) => cell.tagName === 'TD').length);
    const columns = widths.length === 0 ? 0 : Math.max.apply(null, widths);

    for (let column = 0; column < columns; column++) {
      const cells = [];

      for (const row of rows) {
        const data = Array.from(row.cells).filter((cell) => cell.tagName === 'TD');

        if (data[column]) {
          cells.push(data[column]);
        }
      }

      if (cells.length === 0) {
        continue;
      }

      const numeric = cells.filter((cell) => measured((cell.innerText || '').trim()));

      if (numeric.length > cells.length / 2) {
        const align = getComputedStyle(numeric[0]).textAlign;

        if (align === 'start' || align === 'left') {
          report(
            'column-alignment-invalid',
            selectorOf(table) + ' td:nth-child(' + (column + 1) + ')',
            'A numeric column aligns to the start.');
        }
      }
    }
  }

  // Visible text that is a raw code: a GUID, a dotted message key, null, undefined, or (null).
  const guid = /^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$/;
  const messageKey = /^[a-z]+(\.[a-zA-Z]+)+$/;
  // A kebab-case code such as an enum value or a role name; text inside code, kbd, samp
  // and pre elements is meant to show as typed.
  const kebabCode = /^[a-z]+(-[a-z0-9]+)+$/;
  const literalParent = 'CODE,KBD,SAMP,PRE';
  const hiddenParent = 'SCRIPT,STYLE,NOSCRIPT,TEMPLATE';

  const walker = document.createTreeWalker(document.body || document, NodeFilter.SHOW_TEXT, {
    acceptNode(node) {
      const parent = node.parentElement;

      if (!parent || hiddenParent.split(',').includes(parent.tagName) || !visible(parent)) {
        return NodeFilter.FILTER_REJECT;
      }

      return (node.nodeValue || '').trim().length === 0 ? NodeFilter.FILTER_REJECT : NodeFilter.FILTER_ACCEPT;
    },
  });

  let text = walker.nextNode();
  const textParents = new Set();

  while (text) {
    const shown = (text.nodeValue || '').trim();
    const excerpt = shown.length > 60 ? shown.slice(0, 57) + '...' : shown;

    const literal = literalParent.split(',').includes(text.parentElement.tagName);

    if (guid.test(shown) || messageKey.test(shown) || (!literal && kebabCode.test(shown))
      || shown === 'null' || shown === 'undefined' || shown === '(null)' || shown.includes('(null)')) {
      report('text-code-invalid', selectorOf(text.parentElement), "The page shows the code '" + excerpt + "'.");
    }

    if (text.parentElement && !literal) {
      textParents.add(text.parentElement);
    }

    text = walker.nextNode();
  }

  // A tab label that wraps, or a tab list that wraps to two rows.
  for (const list of document.querySelectorAll('[role="tablist"]')) {
    if (!visible(list)) {
      continue;
    }

    const tabs = Array.from(list.querySelectorAll('[role="tab"]')).filter(visible);

    if (new Set(tabs.map((tab) => tab.offsetTop)).size > 1) {
      report('tab-label-invalid', selectorOf(list), 'A tab list wraps to two rows.');
    }

    for (const tab of tabs) {
      if (tab.scrollHeight > tab.clientHeight + 1) {
        report('tab-label-invalid', selectorOf(tab), 'A tab label wraps.');
      }
    }
  }

  // Below 600 pixels, a table wider than its container with no scrolling ancestor up to main.
  if (window.innerWidth < 600) {
    const main = document.querySelector('main');
    const top = main || document.body;

    for (const table of document.querySelectorAll('table')) {
      if (!visible(table) || !table.parentElement) {
        continue;
      }

      if (table.getBoundingClientRect().width <= table.parentElement.clientWidth + 1) {
        continue;
      }

      let scrolls = false;
      let ancestor = table.parentElement;

      while (ancestor && ancestor !== top.parentElement) {
        const overflow = getComputedStyle(ancestor).overflowX;

        if (overflow === 'auto' || overflow === 'scroll') {
          scrolls = true;
          break;
        }

        if (ancestor === top) {
          break;
        }

        ancestor = ancestor.parentElement;
      }

      if (!scrolls) {
        report('table-clip-invalid', selectorOf(table), 'A table is wider than its container and no ancestor scrolls.');
      }
    }
  }

  // A visible alert that holds text: the page settled into an error state.
  for (const alert of document.querySelectorAll('[role="alert"]')) {
    if (!visible(alert)) {
      continue;
    }

    const shown = (alert.innerText || '').trim().replace(/\s+/g, ' ');

    if (shown.length === 0) {
      continue;
    }

    const excerpt = shown.length > 120 ? shown.slice(0, 117) + '...' : shown;
    report('page-error-shown', selectorOf(alert), "The page shows an error: '" + excerpt + "'.");
  }

  // Determine declared or DOM archetype and main container width for geometry sensors and drift.
  const archetypeHost = document.querySelector('[data-archetype]');
  const detectedArchetype = config.archetype
    || (archetypeHost ? archetypeHost.getAttribute('data-archetype') : null)
    || null;

  const mainEl = document.querySelector('main');
  let mainWidth = null;

  if (mainEl && visible(mainEl)) {
    const mainRect = mainEl.getBoundingClientRect();
    const visibleChildren = Array.from(mainEl.children).filter(visible);
    const singleChild = visibleChildren.length === 1 ? visibleChildren[0] : null;

    if (singleChild && singleChild.getBoundingClientRect().width < mainRect.width - 1) {
      mainWidth = Math.round(singleChild.getBoundingClientRect().width);
    } else {
      mainWidth = Math.round(mainRect.width);
    }
  }

  // Sensor 1: Column edge alignment (top-level sections stacked in a column share left and right edges within 1px).
  if (mainEl && visible(mainEl)) {
    let sectionParent = mainEl;

    for (let depth = 0; depth < 2; depth++) {
      const visibleChildren = Array.from(sectionParent.children).filter((child) => {
        if (!visible(child)) {
          return false;
        }

        const pos = getComputedStyle(child).position;

        return pos !== 'fixed' && pos !== 'absolute';
      });

      if (visibleChildren.length === 1
        && visibleChildren[0].tagName === 'DIV'
        && !visibleChildren[0].matches('[data-surface],[role="dialog"],form,table')) {
        sectionParent = visibleChildren[0];
      } else {
        break;
      }
    }

    const sections = Array.from(sectionParent.children)
      .filter((child) => {
        if (!visible(child)) {
          return false;
        }

        const style = getComputedStyle(child);

        if (style.position === 'fixed' || style.position === 'absolute') {
          return false;
        }

        return !child.matches('nav,[role="navigation"],[role="dialog"],[role="alertdialog"]');
      })
      .map((el) => ({ el, rect: el.getBoundingClientRect() }));

    const reportedColumnMisalignment = new Set();

    for (let i = 0; i < sections.length; i++) {
      for (let j = i + 1; j < sections.length; j++) {
        const a = sections[i];
        const b = sections[j];

        if (reportedColumnMisalignment.has(b.el)) {
          continue;
        }

        const verticallyStacked = b.rect.top >= a.rect.bottom - 2 || a.rect.top >= b.rect.bottom - 2;
        const xOverlap = Math.min(a.rect.right, b.rect.right) - Math.max(a.rect.left, b.rect.left);
        const minW = Math.min(a.rect.width, b.rect.width);

        if (!verticallyStacked || minW <= 0 || xOverlap <= 0.5 * minW) {
          continue;
        }

        const leftDiff = Math.abs(a.rect.left - b.rect.left);
        const rightDiff = Math.abs(a.rect.right - b.rect.right);

        if (leftDiff > 1 || rightDiff > 1) {
          reportedColumnMisalignment.add(b.el);
          const edge = leftDiff >= rightDiff ? 'left' : 'right';
          const diff = Math.max(leftDiff, rightDiff).toFixed(1);
          report(
            'column-edge-misaligned',
            selectorOf(b.el),
            'Top-level section misaligns on its ' + edge + ' edge by ' + diff + 'px.');
        }
      }
    }
  }

  // Sensor 3: Grid symmetry (desktop >= 1024px multi-column MetricGrid or card grids without orphan trailing cell).
  if (window.innerWidth >= 1024) {
    const gridCandidates = new Set(document.querySelectorAll('[data-metric-grid],[data-card-grid],[data-slot="metric-grid"]'));

    for (const el of document.querySelectorAll('*')) {
      if (!(el instanceof Element) || !visible(el) || el.closest('form,[data-field-grid],nav,header,table')) {
        continue;
      }

      const display = getComputedStyle(el).display;

      if (display === 'grid' || display === 'inline-grid') {
        gridCandidates.add(el);
      }
    }

    for (const grid of gridCandidates) {
      if (!visible(grid)) {
        continue;
      }

      const items = Array.from(grid.children)
        .filter((child) => {
          if (!visible(child)) {
            return false;
          }

          const rect = child.getBoundingClientRect();

          return rect.height >= 40 && rect.width >= 60;
        })
        .map((el) => ({ el, rect: el.getBoundingClientRect() }));

      if (items.length < 3) {
        continue;
      }

      const rows = [];

      for (const item of items) {
        let matched = null;

        for (const row of rows) {
          if (Math.abs(item.rect.top - row[0].rect.top) <= 4) {
            matched = row;
            break;
          }
        }

        if (matched) {
          matched.push(item);
        } else {
          rows.push([item]);
        }
      }

      if (rows.length >= 2 && rows[0].length >= 2 && rows[rows.length - 1].length === 1) {
        const gridRect = grid.getBoundingClientRect();
        const orphan = rows[rows.length - 1][0].rect;
        const firstCell = rows[0][0].rect;

        if (orphan.width < gridRect.width * 0.6 && orphan.width <= firstCell.width * 1.4) {
          report(
            'grid-symmetry-invalid',
            selectorOf(grid),
            'A multi-column grid leaves an orphan trailing cell on its last row.');
        }
      }
    }
  }

  // Sensor 4: Form width cap (main form containers on FormPage and SettingsPage stay within 720px).
  if (window.innerWidth >= 768) {
    const isFormArchetype = detectedArchetype === 'FormPage' || detectedArchetype === 'SettingsPage';
    const formScope = mainEl || document.body;

    if (formScope) {
      for (const form of formScope.querySelectorAll('form,[data-form-container],[data-slot="form-container"]')) {
        if (!visible(form) || form.closest('header,nav,[role="search"],[data-filter-bar]')) {
          continue;
        }

        const fields = Array.from(form.querySelectorAll('input:not([type="hidden"]),select,textarea')).filter(visible);

        if (!isFormArchetype && fields.length < 2) {
          continue;
        }

        const formWidth = form.getBoundingClientRect().width;

        if (formWidth > 720) {
          report(
            'form-width-exceeded',
            selectorOf(form),
            'Main form container is ' + Math.round(formWidth) + 'px wide; keep it within 720px.');
        }
      }
    }
  }

  // Sensor 5: Vertical bloat / whitespace ratio (non-list, non-report screens within 2.2x viewport height).
  const hasLargeTable = mainEl
    ? Array.from(mainEl.querySelectorAll('table')).some((table) => visible(table) && table.querySelectorAll('tr').length >= 5)
    : false;
  const isListOrReport = detectedArchetype === 'ListPage'
    || detectedArchetype === 'ReportPage'
    || (!detectedArchetype && hasLargeTable);

  if (window.innerWidth >= 1280 && !isListOrReport) {
    const scrollHeight = document.documentElement.scrollHeight;
    const maxAllowed = window.innerHeight * 2.2;

    if (scrollHeight > maxAllowed) {
      report(
        'vertical-bloat-exceeded',
        selectorOf(mainEl || document.body),
        'Page height is ' + Math.round(scrollHeight) + 'px; keep non-list screens within 2.2x viewport height.');
    }

    if (mainEl && visible(mainEl)) {
      const mainRect = mainEl.getBoundingClientRect();

      if (mainRect.height > window.innerHeight * 1.2) {
        const intervals = [];

        for (const leaf of mainEl.querySelectorAll('h1,h2,h3,h4,p,li,td,th,label,input,select,textarea,button,a,img,svg,canvas,hr')) {
          if (!visible(leaf)) {
            continue;
          }

          const rect = leaf.getBoundingClientRect();

          if (rect.height > 0 && rect.bottom >= mainRect.top && rect.top <= mainRect.bottom) {
            intervals.push([Math.max(rect.top, mainRect.top), Math.min(rect.bottom, mainRect.bottom)]);
          }
        }

        intervals.sort((a, b) => a[0] - b[0]);
        let covered = 0;
        let curStart = null;
        let curEnd = null;

        for (const span of intervals) {
          if (curStart === null) {
            curStart = span[0];
            curEnd = span[1];
          } else if (span[0] <= curEnd) {
            curEnd = Math.max(curEnd, span[1]);
          } else {
            covered += curEnd - curStart;
            curStart = span[0];
            curEnd = span[1];
          }
        }

        if (curStart !== null) {
          covered += curEnd - curStart;
        }

        const whitespaceRatio = 1 - covered / mainRect.height;

        if (whitespaceRatio > 0.75) {
          report(
            'vertical-bloat-exceeded',
            selectorOf(mainEl),
            'Main region whitespace ratio is ' + Math.round(whitespaceRatio * 100) + '%; keep tall screens dense and focused.');
        }
      }
    }
  }

  // Sensor 6: Surface count per viewport/region (<= 3 on standard archetypes, <= 5 on HomePage and ReportPage).
  if (scope) {
    const surfaceNodes = [];

    for (const el of scope.querySelectorAll('*')) {
      if (!visible(el) || el === scope) {
        continue;
      }

      const qualifies = (isBox(el) && !nestingIgnored(el))
        || el.matches('[data-surface],[data-drawer],section[aria-label],section[aria-labelledby]');

      if (!qualifies) {
        continue;
      }

      let hasSurfaceAncestor = false;
      let parent = el.parentElement;

      while (parent && parent !== scope) {
        if ((isBox(parent) && !nestingIgnored(parent))
          || parent.matches('[data-surface],[data-drawer],section[aria-label],section[aria-labelledby]')) {
          hasSurfaceAncestor = true;
          break;
        }

        parent = parent.parentElement;
      }

      if (!hasSurfaceAncestor) {
        surfaceNodes.push(el);
      }
    }

    const maxSurfaces = detectedArchetype === 'HomePage' || detectedArchetype === 'ReportPage' ? 5 : 3;

    if (surfaceNodes.length > maxSurfaces) {
      report(
        'surface-count-exceeded',
        selectorOf(scope),
        'The view renders ' + surfaceNodes.length + ' top-level surfaces; keep at most ' + maxSurfaces + '.');
    }
  }

  // Sensor 7: Baseline health (horizontal overflow, single h1, and opaque text contrast).
  if (document.documentElement.scrollWidth > window.innerWidth + 1) {
    report(
      'horizontal-overflow',
      'html',
      'The page overflows the viewport horizontally (' + document.documentElement.scrollWidth + 'px > ' + window.innerWidth + 'px).');
  }

  const visibleH1s = Array.from(document.querySelectorAll('h1')).filter(visible);

  if (visibleH1s.length === 0) {
    report('heading-missing', selectorOf(mainEl || document.body), 'The page renders no visible h1 heading.');
  } else if (visibleH1s.length > 1) {
    report('heading-duplicate', selectorOf(mainEl || document.body), 'The page renders ' + visibleH1s.length + ' visible h1 headings.');
  }

  const parseRgb = (cssColor) => {
    const match = /^rgba?\(\s*([0-9.]+)\s*,\s*([0-9.]+)\s*,\s*([0-9.]+)(?:\s*,\s*([0-9.]+))?\s*\)$/.exec(cssColor || '');

    if (!match) {
      return null;
    }

    return {
      r: parseFloat(match[1]),
      g: parseFloat(match[2]),
      b: parseFloat(match[3]),
      a: match[4] === undefined ? 1 : parseFloat(match[4]),
    };
  };

  const luminance = (rgb) => {
    const channel = (value) => {
      const s = value / 255;

      return s <= 0.03928 ? s / 12.92 : Math.pow((s + 0.055) / 1.055, 2.4);
    };

    return 0.2126 * channel(rgb.r) + 0.7152 * channel(rgb.g) + 0.0722 * channel(rgb.b);
  };

  for (const el of textParents) {
    if (!visible(el)) {
      continue;
    }

    const style = getComputedStyle(el);
    const fg = parseRgb(style.color);

    if (!fg || fg.a < 0.99) {
      continue;
    }

    let bgNode = el;
    let bg = null;

    while (bgNode) {
      const candidate = parseRgb(getComputedStyle(bgNode).backgroundColor);

      if (candidate && candidate.a >= 0.99) {
        bg = candidate;
        break;
      }

      bgNode = bgNode.parentElement;
    }

    if (!bg) {
      continue;
    }

    const l1 = luminance(fg);
    const l2 = luminance(bg);
    const ratio = (Math.max(l1, l2) + 0.05) / (Math.min(l1, l2) + 0.05);
    const fontSize = parseFloat(style.fontSize) || 16;
    const weight = parseInt(style.fontWeight, 10) || 400;
    const isLarge = fontSize >= 24 || (fontSize >= 18.66 && weight >= 700);
    const required = isLarge ? 3.0 : 4.5;

    if (ratio < required) {
      report(
        'contrast-insufficient',
        selectorOf(el),
        'Text contrast ratio is ' + ratio.toFixed(2) + ':1, below the ' + required.toFixed(1) + ':1 threshold.');
    }
  }

  // Outer viewport padding check on standalone EmptyState / Auth / Outcome screens.
  const isStandaloneScreen = detectedArchetype === 'AuthPage'
    || detectedArchetype === 'OutcomePage'
    || document.querySelector('[data-archetype="AuthPage"],[data-archetype="OutcomePage"],[data-empty-state],[data-auth-page]') !== null;

  if (isStandaloneScreen) {
    const panels = Array.from(document.querySelectorAll('[data-empty-state],[data-auth-page],main > [data-surface],main > section,main > form'))
      .filter(visible);

    for (const panel of panels) {
      const rect = panel.getBoundingClientRect();

      if (rect.left <= 1 && rect.top <= 1 && rect.width < window.innerWidth - 8) {
        report(
          'viewport-padding-missing',
          selectorOf(panel),
          'Standalone panel is stuck at (0,0) with no outer viewport padding.');
      } else if (window.innerWidth >= 640 && (rect.left < 12 || window.innerWidth - rect.right < 12)) {
        report(
          'viewport-padding-missing',
          selectorOf(panel),
          'Standalone panel reaches the viewport edge with insufficient outer padding.');
      }
    }
  }

  // Default locale mismatch check on fresh anonymous load.
  if (isAnonymous && expectedLang) {
    const actualLang = (document.documentElement.getAttribute('lang') || '').trim();

    if (actualLang.toLowerCase() !== expectedLang.toLowerCase()) {
      const msg = actualLang.length > 0
        ? "Document lang '" + actualLang + "' does not match default entry-point language '" + expectedLang + "'."
        : "Document element has no lang attribute; expected '" + expectedLang + "'.";
      report('default-locale-mismatch', 'html', msg);
    }
  }

  if (config.includeMetrics) {
    return JSON.stringify({
      findings,
      mainWidth,
      archetype: detectedArchetype,
    });
  }

  return JSON.stringify(findings);
};
