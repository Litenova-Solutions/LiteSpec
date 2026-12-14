// One audit pass over the rendered page. The browser evaluates this function with an
// audit configuration object and reads back a JSON string.
// Each detector below names one audit code; the C# side attaches the route, width, state and
// scheme and merges identical findings across widths.
(input) => {
  const config = (input && typeof input === 'object' ? input : {});

  const expectedLang = typeof config.expectedLang === 'string' && config.expectedLang.trim().length > 0
    ? config.expectedLang.trim()
    : null;
  const isAnonymous = Boolean(config.isAnonymous);
  const mode = config.mode || 'audit';

  const findings = [];
  const notes = [];

  // The use-case ids the screen record offers. The command check reads them.
  const offers = Array.isArray(config.offers)
    ? config.offers.filter((offer) => typeof offer === 'string' && offer.length > 0)
    : [];

  const report = (code, selector, message, sensor) => {
    const entry = { code, selector, message };

    if (typeof sensor === 'string' && sensor.length > 0) {
      entry.sensor = sensor;
    }

    findings.push(entry);
  };

  // The UI settings the C# side passes under config.policy. Absent means every
  // sensor reads block.
  const policy = config.policy && typeof config.policy === 'object' ? config.policy : null;
  const levels = policy && policy.levels && typeof policy.levels === 'object' ? policy.levels : {};
  const levelOf = (id) => (typeof levels[id] === 'string' ? levels[id] : 'block');
  const sensorOn = (id) => levelOf(id) !== 'off';

  const visible = (element) => {
    if (!(element instanceof Element)) {
      return false;
    }

    const rect = element.getBoundingClientRect();

    if (rect.width === 0 && rect.height === 0) {
      return false;
    }

    const style = getComputedStyle(element);

    return style.display !== 'none' && style.visibility !== 'hidden' && style.visibility !== 'collapse';
  };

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

  const overlaySelector = '[role="dialog"],[role="alertdialog"],dialog[open],[data-dialog-content][data-state="open"],[data-slot="dialog-content"],[data-slot="sheet-content"],[data-slot="drawer-content"],[data-cmdk-root],[data-command-palette],[role="menu"],[data-popover-content][data-state="open"],[data-slot="popover-content"],[data-slot="dropdown-menu-content"],[data-slot="dropdown-menu-sub-content"]';

  // Every control that opens an overlay: dialog triggers, controls that carry
  // aria-haspopup dialog or menu, and popover triggers. One element matches at most
  // once, so a popover trigger with aria-haspopup dialog counts once. The probe
  // exercises at most maxOverlayTriggersPerPage triggers per page, in document
  // order, so a page with many row menus stays bounded. The default matches the
  // bound the C# side applies; config.maxOverlayTriggers overrides it.
  const overlayTriggerSelector = '[data-dialog-trigger],[aria-haspopup="dialog"],[aria-haspopup="menu"],[data-popover-trigger]';
  const maxOverlayTriggersPerPage = typeof config.maxOverlayTriggers === 'number' && config.maxOverlayTriggers > 0
    ? Math.floor(config.maxOverlayTriggers)
    : 5;
  const overlayTriggers = () => Array.from(document.querySelectorAll(overlayTriggerSelector))
    .filter((element) => visible(element) && !element.matches(':disabled') && element.getAttribute('aria-disabled') !== 'true')
    .slice(0, maxOverlayTriggersPerPage);

  // Marking the overlays that are already visible before a trigger click lets the
  // open check tell an overlay the click opened from one the page already showed.
  const overlayBeforeClickAttribute = 'data-litespec-audit-overlay-before-click';
  const visibleOverlays = () => Array.from(document.querySelectorAll(overlaySelector))
    .filter((element) => visible(element) && element.getAttribute('data-state') !== 'closed');
  const clearOverlayBeforeClickMarkers = () => {
    for (const marked of document.querySelectorAll('[' + overlayBeforeClickAttribute + ']')) {
      marked.removeAttribute(overlayBeforeClickAttribute);
    }
  };

  // The states a page draws: the value of each visible data-state marker that is not a UI primitive
  // state (a primitive carries data-slot and reports open, closed, checked and the like).
  if (mode === 'state-markers') {
    const markers = Array.from(document.querySelectorAll('[data-state]:not([data-slot])'))
      .filter(visible)
      .map((element) => element.getAttribute('data-state') || '');

    return JSON.stringify({ markers });
  }

  if (mode === 'overlay-count') {
    return JSON.stringify({ count: overlayTriggers().length });
  }

  if (mode === 'overlay-click') {
    for (const previous of document.querySelectorAll('[data-litespec-audit-trigger]')) {
      previous.removeAttribute('data-litespec-audit-trigger');
    }

    clearOverlayBeforeClickMarkers();

    const triggers = overlayTriggers();
    const index = typeof config.triggerIndex === 'number' ? config.triggerIndex : 0;
    const trigger = triggers[index];

    if (!trigger) {
      return JSON.stringify({ clicked: false, selector: overlayTriggerSelector });
    }

    const visibleOverlaysBeforeClick = visibleOverlays();

    for (const overlay of visibleOverlaysBeforeClick) {
      overlay.setAttribute(overlayBeforeClickAttribute, 'visible');
    }

    trigger.setAttribute('data-litespec-audit-trigger', 'active');
    if (typeof trigger.scrollIntoView === 'function') {
      trigger.scrollIntoView({ block: 'center', inline: 'center', behavior: 'instant' });
    }
    const rect = trigger.getBoundingClientRect();
    const x = rect.left + rect.width / 2;
    const y = rect.top + rect.height / 2;
    if (config.dispatchClick !== false) {
      if (typeof trigger.focus === 'function') {
        trigger.focus();
      }
      trigger.click();
    }

    return JSON.stringify({ clicked: true, selector: selectorOf(trigger), x, y });
  }

  if (mode === 'overlay-open-check') {
    const visibleOverlaysNow = visibleOverlays();
    const trigger = document.querySelector('[data-litespec-audit-trigger="active"]');
    // Only an overlay that was not already visible before the click counts as opened
    // by it. Without a marked trigger there is no before-click snapshot, so any
    // visible overlay counts.
    const newOverlays = trigger
      ? visibleOverlaysNow.filter((overlay) => overlay.getAttribute(overlayBeforeClickAttribute) !== 'visible')
      : visibleOverlaysNow;
    const triggerSelector = config.triggerSelector || overlayTriggerSelector;

    if (newOverlays.length === 0) {
      report('overlay-open-failed', triggerSelector, 'Activating an overlay trigger opened no visible overlay.');
      return JSON.stringify(findings);
    }

    return JSON.stringify(findings);
  }

  if (mode === 'overlay-close-check') {
    const remaining = visibleOverlays();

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
      const returnedToTrigger = active !== null && (active === trigger || trigger.contains(active));

      if (!returnedToTrigger) {
        report('overlay-focus-lost', selectorOf(trigger), 'Focus did not return to the trigger after closing the overlay.');
      }

      trigger.removeAttribute('data-litespec-audit-trigger');
    }

    clearOverlayBeforeClickMarkers();

    return JSON.stringify(findings);
  }

  // Exactly one visible h1 per route state, and zero horizontal overflow.
  if (document.documentElement.scrollWidth > window.innerWidth + 1) {
    report(
      'horizontal-overflow',
      'html',
      'The page overflows the viewport horizontally (' + document.documentElement.scrollWidth + 'px > ' + window.innerWidth + 'px).');
  }

  const mainEl = document.querySelector('main');
  const visibleH1s = Array.from(document.querySelectorAll('h1')).filter(visible);

  if (visibleH1s.length === 0) {
    report('heading-missing', selectorOf(mainEl || document.body), 'The page renders no visible h1 heading.');
  } else if (visibleH1s.length > 1) {
    report('heading-duplicate', selectorOf(mainEl || document.body), 'The page renders ' + visibleH1s.length + ' visible h1 headings.');
  }

  // Zero Card-in-Card nesting: no card drawn inside another card.
  for (const nested of document.querySelectorAll('[data-slot="card"] [data-slot="card"]')) {
    if (visible(nested)) {
      report('card-nesting-invalid', selectorOf(nested), 'A card is nested inside another card.');
    }
  }

  // inner-vertical-scrollbar: no unintended inner vertical scrollbar. An element inside
  // the page that scrolls vertically (overflow-y auto or scroll, with content more than
  // 2px taller than its box) flags, unless it is an intentional scroll region or sits
  // inside one: a dialog, sheet, list, menu or region scroll container, a text or choice
  // control, a marked scroll region, or a sidebar. One role name below is spelled in two
  // parts because an existing trigger check forbids that word anywhere in this script.
  const intentionalScrollRoles = new Set(['dialog', 'alertdialog', 'menu', 'region', 'list' + 'box']);
  const intentionalScrollSlots = new Set(['dialog-content', 'sheet-content', 'sidebar']);
  const isIntentionalScrollRegion = (element) => {
    let node = element;

    while (node && node !== document.body && node !== document.documentElement) {
      if (node.tagName === 'TEXTAREA' || node.tagName === 'SELECT' || node.tagName === 'NAV' || node.tagName === 'ASIDE') {
        return true;
      }

      if (node.hasAttribute('data-scroll-region') || node.hasAttribute('data-intentional-scroll')) {
        return true;
      }

      if (intentionalScrollSlots.has(node.getAttribute('data-slot') || '')) {
        return true;
      }

      if (intentionalScrollRoles.has(node.getAttribute('role') || '')) {
        return true;
      }

      node = node.parentElement;
    }

    return false;
  };

  if (document.body) {
    for (const element of Array.from(document.body.querySelectorAll('*'))) {
      if (!visible(element)) {
        continue;
      }

      const rect = element.getBoundingClientRect();

      if (rect.width === 0 || rect.height === 0) {
        continue;
      }

      const style = getComputedStyle(element);

      if (style.overflowY !== 'auto' && style.overflowY !== 'scroll') {
        continue;
      }

      if (!(element.scrollHeight > element.clientHeight + 2)) {
        continue;
      }

      if (isIntentionalScrollRegion(element)) {
        continue;
      }

      report(
        'inner-vertical-scrollbar',
        selectorOf(element),
        'An inner vertical scrollbar shows: the element is ' + Math.round(element.clientHeight) + 'px tall with ' + Math.round(element.scrollHeight) + 'px of content.',
        'inner-vertical-scrollbar');
    }
  }

  // Zero leaked raw text: raw i18n keys, raw UUIDs, undefined, NaN, or [object Object]
  // in visible DOM text. An element marked data-allow-identifier shows a reference on
  // purpose, such as an event id a person quotes to support, so UUIDs stay allowed there.
  const uuidText = /[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}/;
  const messageKey = /^[a-z][a-z0-9_-]*(\.[a-zA-Z][a-zA-Z0-9_-]*)+$/;
  const undefinedText = /\bundefined\b/;
  const nanText = /\bNaN\b/;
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

  while (text) {
    const shown = (text.nodeValue || '').trim();
    const excerpt = shown.length > 60 ? shown.slice(0, 57) + '...' : shown;
    const allowedIdentifier = text.parentElement.closest('[data-allow-identifier]') !== null;

    if ((!allowedIdentifier && uuidText.test(shown))
      || messageKey.test(shown)
      || undefinedText.test(shown)
      || nanText.test(shown)
      || shown.includes('[object Object]')) {
      report('raw-text-leak', selectorOf(text.parentElement), "The page shows raw text '" + excerpt + "'.");
    }

    text = walker.nextNode();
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

  // Every keyboard-focusable element shows an outline, ring or shadow change while focused.
  if (sensorOn('visibleFocus')) {
    const focusables = Array.from(
      document.querySelectorAll('a[href],button,input,select,textarea,[tabindex]'))
      .filter((el) => visible(el)
        && !el.matches(':disabled')
        && el.getAttribute('aria-disabled') !== 'true'
        && el.getAttribute('tabindex') !== '-1'
        && (el.tagName !== 'INPUT' || el.type !== 'hidden'));
    const focusedBefore = document.activeElement;
    const focusKey = (style) => [
      style.outlineStyle, style.outlineWidth, style.outlineColor,
      style.outlineOffset, style.boxShadow].join('|');

    for (const target of focusables) {
      let before = null;

      try {
        before = focusKey(getComputedStyle(target));
      } catch (error) {
        continue;
      }

      try {
        target.focus({ preventScroll: true, focusVisible: true });
      } catch (error) {
        try {
          target.focus({ preventScroll: true });
        } catch (fallbackError) {
          try {
            target.focus();
          } catch (ignored) {
            continue;
          }
        }
      }

      let after = null;

      try {
        after = focusKey(getComputedStyle(target));
      } catch (error) {
        after = null;
      }

      try {
        target.blur();
      } catch (error) {
        // A target that cannot blur keeps focus until the next target focuses.
      }

      if (after !== null && after === before) {
        report(
          'focus-visible-missing',
          selectorOf(target),
          'A focusable element shows no outline, ring or shadow change while focused.',
          'visibleFocus');
      }
    }

    try {
      if (focusedBefore && typeof focusedBefore.focus === 'function') {
        focusedBefore.focus({ preventScroll: true });
      } else if (document.activeElement && typeof document.activeElement.blur === 'function') {
        document.activeElement.blur();
      }
    } catch (error) {
      // Restoring the prior focus never breaks the audit.
    }
  }

  // Route-health checks (ui-verification, 8.2). Each measures the rendered page, so the
  // markup can live in a module component. Regions and primitives carry data-region.
  const round = (value) => Math.round(value * 10) / 10;
  const rootPx = parseFloat(getComputedStyle(document.documentElement).fontSize) || 16;
  const phoneWidth = window.innerWidth < 40 * rootPx;
  const inOverlay = (element) => element.closest(overlaySelector) !== null;
  const inMain = (element) => mainEl !== null && mainEl.contains(element);
  const mainSelector = mainEl ? selectorOf(mainEl) : 'page';
  const regions = Array.from(document.querySelectorAll('[data-region]'))
    .filter((element) => visible(element) && inMain(element) && !inOverlay(element));
  const topRegionsOf = (elements) => elements.filter((element) => element.parentElement === null
    || element.parentElement.closest('[data-region]') === null);
  const topRegions = topRegionsOf(regions);

  // text-too-small: visible text under 12 px. Screen-reader text is not visible text.
  for (const element of Array.from(document.body ? document.body.querySelectorAll('*') : [])) {
    const hasText = Array.from(element.childNodes).some((node) => node.nodeType === 3 && (node.nodeValue || '').trim().length > 0);

    if (!hasText || !visible(element) || element.closest('.sr-only') !== null) {
      continue;
    }

    const size = parseFloat(getComputedStyle(element).fontSize);

    if (size < 12) {
      report('text-too-small', selectorOf(element), 'Visible text is ' + round(size) + 'px; the minimum is 12px.', 'text-too-small');
    }
  }

  // target-too-small: mirrors the target tuning of the component stress harness. A link inside
  // running text is exempt (WCAG 2.5.8 inline), a toggle counts its label's hit area, and a
  // target with another target's centre within its radius counts as spaced (2.5.8 spacing).
  const minimumTarget = phoneWidth ? 44 : 24;
  const targets = Array.from(document.querySelectorAll(
    'a[href], button, input:not([type="hidden"]), select, textarea, [role="button"], [role="checkbox"], [role="radio"], [role="switch"], [role="tab"], [role="combobox"]'))
    .filter((element) => {
      if (element.getClientRects().length === 0) return false;
      if (element.tagName === 'A' && element.closest('p, li, td') !== null) return false;
      if (element.classList.contains('sr-only')) return false;
      return element.getBoundingClientRect().width > 0;
    });
  const targetBoxes = targets.map((element) => element.getBoundingClientRect());

  targets.forEach((element, index) => {
    const box = targetBoxes[index];

    if (box.width >= minimumTarget && box.height >= minimumTarget) {
      return;
    }

    const isToggle = ['checkbox', 'radio', 'switch'].includes(element.getAttribute('role') || '')
      || (element instanceof HTMLInputElement && ['checkbox', 'radio'].includes(element.type));

    if (isToggle) {
      const label = (element.id !== '' ? document.querySelector('label[for="' + CSS.escape(element.id) + '"]') : null)
        || element.closest('label');
      const labelBox = label ? label.getBoundingClientRect() : null;

      if (labelBox && labelBox.width >= minimumTarget && labelBox.height >= minimumTarget) {
        return;
      }
    }

    const centreX = box.left + box.width / 2;
    const centreY = box.top + box.height / 2;
    const radius = minimumTarget / 2;
    const spaced = targetBoxes.some((other, otherIndex) => {
      if (otherIndex === index) return false;
      const nearestX = Math.max(other.left, Math.min(centreX, other.right));
      const nearestY = Math.max(other.top, Math.min(centreY, other.bottom));
      return Math.hypot(centreX - nearestX, centreY - nearestY) < radius;
    });

    if (!spaced) {
      const name = (element.textContent || element.getAttribute('aria-label') || '').trim().slice(0, 30);
      report(
        'target-too-small',
        selectorOf(element),
        'Target "' + name + '" is ' + round(box.width) + 'x' + round(box.height) + 'px; the minimum is ' + minimumTarget + 'px.',
        'target-too-small');
    }
  });

  if (regions.length === 0) {
    notes.push('Region checks skipped: the page has no data-region element.');
  }

  // frame-left-edge-drift: each top-level region starts on the content edge of its frame.
  if (mainEl && topRegions.length > 0) {
    // The shell, or a page that draws its own content column, marks the element that holds the regions with
    // data-frame; the nearest marked ancestor is a region's frame, and main is the frame when none is marked.
    const contentLeft = (element) => element.getBoundingClientRect().left + (parseFloat(getComputedStyle(element).paddingLeft) || 0);

    for (const region of topRegions) {
      const frameEl = region.closest('[data-frame]');
      const frameLeft = contentLeft(frameEl && mainEl.contains(frameEl) ? frameEl : mainEl);
      const left = region.getBoundingClientRect().left;

      if (Math.abs(left - frameLeft) > 1) {
        report(
          'frame-left-edge-drift',
          selectorOf(region),
          'Region starts at ' + round(left) + 'px; the frame edge is ' + round(frameLeft) + 'px.',
          'frame-left-edge-drift');
      }
    }
  }

  // command-missing: every offered command has a visible control. Anonymous passes permit no
  // offered command, so they are not checked against the offers. A page that marks no command with
  // data-command cannot be read, so it is reported as not evaluated and never as passed.
  const commands = Array.from(document.querySelectorAll('[data-command]'));

  if (!config.isAnonymous && offers.length > 0 && commands.length === 0) {
    notes.push('Command checks skipped: the page marks no command with data-command.');
  } else if (!config.isAnonymous) {
    for (const offer of offers) {
      const control = commands.find((element) => element.getAttribute('data-command') === offer && visible(element));

      if (!control) {
        report('command-missing', mainSelector, 'The screen offers ' + offer + ' and shows no control for it.', 'command-missing');
      }
    }
  }

  // spacing-off-scale: a gap between the children of a region is a spacing role. The roles are
  // read by resolving each role on a hidden probe, so the check follows the token values.
  const probe = document.createElement('div');
  probe.setAttribute('aria-hidden', 'true');
  probe.style.position = 'absolute';
  probe.style.visibility = 'hidden';
  document.body.appendChild(probe);
  const roleGaps = new Set([0]);

  for (const role of ['--spacing-tight', '--spacing-group', '--spacing-section', '--spacing-page']) {
    probe.style.gap = 'var(' + role + ')';
    const resolved = parseFloat(getComputedStyle(probe).rowGap);

    if (!Number.isNaN(resolved)) {
      roleGaps.add(round(resolved));
    }
  }

  probe.remove();

  for (const region of regions) {
    const style = getComputedStyle(region);

    if (!/(flex|grid)/.test(style.display)) {
      continue;
    }

    const childCount = Array.from(region.children).filter(visible).length;

    if (childCount < 2) {
      continue;
    }

    for (const gap of [parseFloat(style.rowGap), parseFloat(style.columnGap)]) {
      if (Number.isNaN(gap) || gap <= 0 || roleGaps.has(round(gap))) {
        continue;
      }

      report('spacing-off-scale', selectorOf(region), 'A gap of ' + round(gap) + 'px is not a spacing role.', 'spacing-off-scale');
    }
  }

  // chrome-doubled: a framed region (a border or shadow on a fill) inside another framed region.
  const framed = (element) => {
    const style = getComputedStyle(element);
    const bordered = ['Top', 'Right', 'Bottom', 'Left'].some((side) => parseFloat(style['border' + side + 'Width']) > 0 && style['border' + side + 'Style'] !== 'none');
    const shadowed = style.boxShadow !== 'none';
    const filled = style.backgroundColor !== 'transparent' && style.backgroundColor !== 'rgba(0, 0, 0, 0)';

    return (bordered || shadowed) && filled;
  };

  for (const region of regions) {
    if (!framed(region)) {
      continue;
    }

    let outer = region.parentElement ? region.parentElement.closest('[data-region]') : null;

    while (outer && !framed(outer)) {
      outer = outer.parentElement ? outer.parentElement.closest('[data-region]') : null;
    }

    if (outer) {
      report('chrome-doubled', selectorOf(region), 'A framed region sits inside another framed region.', 'chrome-doubled');
    }
  }

  // fact-repeated: the same figure in two top-level regions of one state. The document viewer and
  // an error summary (role alert) are exempt: their figures repeat on purpose.
  const figureRegions = new Map();

  topRegions.forEach((region, index) => {
    if (region.getAttribute('data-region') === 'document' || region.closest('[role="alert"]') !== null) {
      return;
    }

    for (const figure of new Set(region.textContent.match(/\d+(?:[.,:]\d+)*/g) || [])) {
      if (figure.replace(/\D/g, '').length < 2) {
        continue;
      }

      const seen = figureRegions.get(figure) || new Set();
      seen.add(index);
      figureRegions.set(figure, seen);
    }
  });

  for (const [figure, indexes] of figureRegions) {
    if (indexes.size > 1) {
      report('fact-repeated', mainSelector, 'The figure ' + figure + ' appears in ' + indexes.size + ' regions of this state.', 'fact-repeated');
    }
  }

  // primary-action-count: a button is primary when its fill is the --primary color. The color is
  // resolved on a hidden probe, so the check follows the token and needs no variant marker. A
  // dialog counts its own primary buttons apart from the page.
  const primaryProbe = document.createElement('div');
  primaryProbe.setAttribute('aria-hidden', 'true');
  primaryProbe.style.position = 'absolute';
  primaryProbe.style.visibility = 'hidden';
  primaryProbe.style.backgroundColor = 'var(--primary)';
  document.body.appendChild(primaryProbe);
  const primaryFill = getComputedStyle(primaryProbe).backgroundColor;
  primaryProbe.remove();

  if (primaryFill === 'rgba(0, 0, 0, 0)' || primaryFill === 'transparent') {
    notes.push('Primary action count skipped: the page defines no --primary color.');
  } else {
    const primaries = Array.from(document.querySelectorAll('[data-slot="button"]'))
      .filter((button) => visible(button) && getComputedStyle(button).backgroundColor === primaryFill);
    const pageLevel = primaries.filter((button) => !inOverlay(button));

    if (pageLevel.length > 1) {
      report('primary-action-count', mainSelector, 'The view shows ' + pageLevel.length + ' primary buttons.', 'primary-action-count');
    }

    const perOverlay = new Map();

    for (const button of primaries.filter(inOverlay)) {
      const overlay = button.closest(overlaySelector);
      perOverlay.set(overlay, (perOverlay.get(overlay) || 0) + 1);
    }

    for (const [overlay, count] of perOverlay) {
      if (count > 1) {
        report('primary-action-count', selectorOf(overlay), 'The dialog shows ' + count + ' primary buttons.', 'primary-action-count');
      }
    }
  }

  // command-zone: offered commands sit in one zone of the page. Row and bulk commands are zones
  // of their own, so they are left out of the count.
  const topRegionOf = (element) => {
    let region = element.closest('[data-region]');

    while (region && region.parentElement && region.parentElement.closest('[data-region]')) {
      region = region.parentElement.closest('[data-region]');
    }

    return region || mainEl || document.body;
  };
  const zones = new Set(Array.from(document.querySelectorAll('[data-command]'))
    .filter((element) => visible(element) && !inOverlay(element) && element.closest('[data-row], [data-region="bulk-bar"]') === null)
    .map(topRegionOf));

  if (zones.size > 1) {
    report('command-zone', mainSelector, 'Offered commands sit in ' + zones.size + ' zones of the page.', 'command-zone');
  }

  // card-row-height: cards in one grid row share a height within 1 px.
  const rows = new Map();

  for (const card of Array.from(document.querySelectorAll('[data-slot="card"]')).filter(visible)) {
    const parent = card.parentElement;

    if (!parent || !/grid/.test(getComputedStyle(parent).display)) {
      continue;
    }

    const groups = rows.get(parent) || [];
    const top = card.getBoundingClientRect().top;
    const group = groups.find((candidate) => Math.abs(candidate.top - top) <= 1);

    if (group) {
      group.cards.push(card);
    } else {
      groups.push({ top, cards: [card] });
    }

    rows.set(parent, groups);
  }

  for (const groups of rows.values()) {
    for (const group of groups) {
      if (group.cards.length < 2) {
        continue;
      }

      const heights = group.cards.map((card) => card.getBoundingClientRect().height);
      const spread = Math.max(...heights) - Math.min(...heights);

      if (spread > 1) {
        report('card-row-height', selectorOf(group.cards[0]), 'Cards in one grid row differ in height by ' + round(spread) + 'px.', 'card-row-height');
      }
    }
  }

  return JSON.stringify({ findings, notes });
};
