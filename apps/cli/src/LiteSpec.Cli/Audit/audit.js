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

  const report = (code, selector, message, sensor) => {
    const entry = { code, selector, message };

    if (typeof sensor === 'string' && sensor.length > 0) {
      entry.sensor = sensor;
    }

    findings.push(entry);
  };

  // The UI settings the C# side passes under config.policy. Absent means every
  // sensor reads block. Header, dialog, surface and motion values are fixed by the
  // LiteSpec UI package, so the sensors read them as constants.
  const policy = config.policy && typeof config.policy === 'object' ? config.policy : null;
  const levels = policy && policy.levels && typeof policy.levels === 'object' ? policy.levels : {};
  const levelOf = (id) => (typeof levels[id] === 'string' ? levels[id] : 'block');
  // Two sensor sets: the consumer set runs by default exactly the sensors the specification
  // lists (overlap, contrast, one h1, visible focus, focus after navigation, Escape dismissal,
  // layout shift, locale, console errors, failed requests, raw identifiers, raw i18n keys,
  // duplicate status text, casing, narrow text, and axe-core), and the gallery set runs every
  // sensor against the package gallery. Checks that read no level run in both sets; each
  // sensorOn gate below runs in the gallery set and only for its members in the consumer set.
  // Every drawing check carries a gallery-only sensor, so the consumer set never runs one.
  const sensorSet = config.sensors === 'gallery' ? 'gallery' : 'consumer';
  const consumerSensors = new Set([
    'overlap',
    'buttonContrast',
    'routeStability',
    'rawIdentifierLeak',
    'navigationFocusContinuity',
    'casingConsistency',
    'textWrapsPerCharacter',
    'repeatedStatusText',
    'visibleFocus',
    'axeCore',
  ]);
  const sensorOn = (id) => levelOf(id) !== 'off' && (sensorSet === 'gallery' || consumerSensors.has(id));

  const contractPrimary = (config.primarySelector && config.primarySelector !== '[data-variant=primary]' ? config.primarySelector : null)
    || '[data-variant=primary],button[type=submit]';
  const dangerSelector = '[data-variant=danger],[data-variant=destructive],[data-tone=danger],.btn-danger';
  // A role's marker wins over its structural guess: once a page marks one element of a role,
  // the sensors read only the marked elements, so a guess never misreads a marked page.
  const markedOr = (marker, guess) => {
    try {
      return document.querySelector(marker) ? marker : marker + ',' + guess;
    } catch (error) {
      return marker + ',' + guess;
    }
  };
  const headerActionsSelector = markedOr('[data-header-actions]', 'main header [role=toolbar],main > header :is(div,nav):last-child');
  const tableFooterSelector = '[data-table-footer],tfoot';
  const surfaceSelector = markedOr('[data-surface]', '[role=region][aria-label],article,section[aria-labelledby]');
  const layerSelector = markedOr('[data-surface],[data-drawer]', 'section[aria-label],section[aria-labelledby]');
  const formContainerSelector = markedOr('[data-form-container]', 'form,[data-slot="form-container"]');

  const motionStyle = 'restrained';
  const headerPrimaryPosition = 'rightmost';
  const headerActionsOnlyRight = true;
  const headerUniformActionHeight = true;
  const headerMaxActions = 3;
  const overlayButtonOrder = 'cancel-left';
  const copyPolicy = policy && policy.copy && typeof policy.copy === 'object' ? policy.copy : {};
  const copyCasing = copyPolicy.casing || 'sentence-case';
  const copyAcronyms = Array.isArray(copyPolicy.acronyms) ? copyPolicy.acronyms : [];
  const copyProperNouns = Array.isArray(copyPolicy.properNouns) ? copyPolicy.properNouns : [];
  const copyLocales = copyPolicy.locales && typeof copyPolicy.locales === 'object' ? copyPolicy.locales : {};
  // Destructive tone is fixed by the LiteSpec UI package, so the sensor reads the base
  // verbs and the semantic fallback, never a project knob.
  const destructiveVerbs = ['delete', 'remove', 'discard', 'revoke', 'reverse', 'dispose', 'close', 'archive', 'cancel'];
  const destructiveSelector = null;
  const breadcrumbPolicy = policy && policy.breadcrumbs && typeof policy.breadcrumbs === 'object' ? policy.breadcrumbs : {};
  const breadcrumbMode = breadcrumbPolicy.mode || 'rooted-at-home';
  const breadcrumbIncludeActiveTab = breadcrumbPolicy.includeActiveTab === undefined
    ? true
    : Boolean(breadcrumbPolicy.includeActiveTab);
  const surfacesStyle = 'carded';
  const controlGapPx = policy && Number.isFinite(policy.controlGapPx) ? policy.controlGapPx : 8;
  const routeStabilityPolicy = policy && policy.routeStability && typeof policy.routeStability === 'object' ? policy.routeStability : {};
  const maxShift = Number.isFinite(routeStabilityPolicy.maxShift) && routeStabilityPolicy.maxShift >= 0 ? routeStabilityPolicy.maxShift : 0.02;
  const amountSelector = '[data-amount]';
  const statusBadgeSelector = '[data-state-badge], [data-status-badge]';

  const roleCasing = (role) => {
    const stated = copyPolicy[role];

    return stated === 'title-case' || stated === 'sentence-case' || stated === 'none' ? stated : copyCasing;
  };

  const safeMatches = (element, selector) => {
    try {
      return element.matches(selector);
    } catch (error) {
      return false;
    }
  };

  const boxesIntersect = (first, second, tolerance) => {
    const overlapX = Math.min(first.right, second.right) - Math.max(first.left, second.left);
    const overlapY = Math.min(first.bottom, second.bottom) - Math.max(first.top, second.top);

    return overlapX > tolerance && overlapY > tolerance;
  };

  const labelOf = (element) => {
    if (!(element instanceof Element)) {
      return '';
    }

    if (element.tagName === 'INPUT' && (element.type === 'submit' || element.type === 'button' || element.type === 'reset')) {
      return (element.value || '').trim().replace(/\s+/g, ' ');
    }

    const named = element.getAttribute('aria-label');

    if (named && named.trim().length > 0) {
      return named.trim().replace(/\s+/g, ' ');
    }

    return ((element.innerText || '').trim().replace(/\s+/g, ' '));
  };

  const overlayFooterOf = (overlay) => {
    try {
      return overlay.querySelector('footer,[data-dialog-footer],[data-slot="dialog-footer"]') || overlay;
    } catch (error) {
      return overlay;
    }
  };

  // Whether Cancel sits on the configured side of the primary action in one open overlay.
  const checkOverlayButtonOrder = (overlay) => {
    if (!sensorOn('overlayButtonOrder') || overlayButtonOrder === 'any') {
      return;
    }

    const footer = overlayFooterOf(overlay);
    const buttons = Array.from(footer.querySelectorAll('button,[role="button"],input[type="button"],input[type="submit"]')).filter(visible);
    const cancel = buttons.filter((button) => labelOf(button).toLowerCase() === 'cancel')[0] || null;
    let primary = null;

    try {
      primary = Array.from(footer.querySelectorAll(contractPrimary)).filter(visible)[0] || null;
    } catch (error) {
      primary = null;
    }

    if (!cancel || !primary) {
      return;
    }

    const cancelMiddle = cancel.getBoundingClientRect().left + cancel.getBoundingClientRect().width / 2;
    const primaryMiddle = primary.getBoundingClientRect().left + primary.getBoundingClientRect().width / 2;
    const cancelFirst = cancelMiddle < primaryMiddle;

    if (overlayButtonOrder === 'cancel-left' && !cancelFirst) {
      report(
        'overlay-button-order-invalid',
        selectorOf(footer),
        'A dialog footer keeps Cancel away from the left of the primary action.',
        'overlayButtonOrder');
    } else if (overlayButtonOrder === 'cancel-right' && cancelFirst) {
      report(
        'overlay-button-order-invalid',
        selectorOf(footer),
        'A dialog footer keeps Cancel away from the right of the primary action.',
        'overlayButtonOrder');
    }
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

  // The sides an element draws a border on.
  const borderedSides = (element) => {
    const style = getComputedStyle(element);

    return sides.filter(
      (side) => parseFloat(style['border' + side + 'Width']) > 0 && style['border' + side + 'Style'] !== 'none').length;
  };

  // A surface reads as a box: its own fill and a frame, rounded or padded. An outline
  // alone never qualifies, so focus rings cannot report here. A band that only draws a
  // divider on one or two sides, such as a filter row or a footer joined into a card,
  // frames nothing and is part of the card around it.
  const isBox = (element) => visible(element)
    && hasBackground(element)
    && hasBorder(element)
    && (borderedSides(element) >= 3 || radiusOf(element) > 0)
    && (radiusOf(element) > 0 || paddingOf(element) > 0);

  // Elements the nesting check never reads as a surface.
  // A link or button styled as a button, a search box or a label is a control, not a surface.
  const nestingIgnored = (element) => element.matches(
    'input,select,textarea,button,a,label,[role="button"],[role="search"],[data-variant],table,thead,tbody,tfoot,tr,td,th,script,style,noscript,template')
    // A badge, a step marker, an avatar or a chip is too small to frame content.
    || element.getBoundingClientRect().height < 32
    || element.getBoundingClientRect().width < 48
    // An inline element, such as a chip that wraps on a phone, flows with the text.
    || getComputedStyle(element).display.startsWith('inline')
    // A wrapper that draws the boundary of the field inside it is part of the control.
    || element.matches(':has(> input, > select, > textarea)')
    // A part drawn inside a control, such as an icon tile or a count pill in a link, belongs to the control.
    || (element.parentElement !== null && element.parentElement.closest('a,button,label,[role="button"]') !== null)
    // A marked badge is a label, never a layer.
    || element.matches('[data-badge],[data-slot="badge"]')
    // A frame around a picture of something, such as a document page or a photo, holds media and
    // no text of its own: it frames the picture, not interface content.
    || ((element.innerText || '').trim().length === 0
      && element.querySelector('img,picture,canvas,iframe,object,embed,video') !== null);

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

    checkOverlayButtonOrder(overlay);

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

  // The first page-level tablist: a visible tablist outside any dialog,
  // preferring one inside the main landmark.
  const firstPageTablist = () => {
    const lists = Array.from(document.querySelectorAll('[role="tablist"]')).filter((list) => {
      if (!visible(list)) {
        return false;
      }

      return !list.closest('[role="dialog"],[role="alertdialog"],dialog,[data-slot="dialog-content"],[data-slot="sheet-content"],[data-slot="drawer-content"],[data-cmdk-root]');
    });

    if (lists.length === 0) {
      return null;
    }

    const main = document.querySelector('main');
    const inMain = main ? lists.filter((list) => main.contains(list)) : [];

    return inMain.length > 0 ? inMain[0] : lists[0];
  };

  const visibleTabsOf = (list) => Array.from(list.querySelectorAll('[role="tab"]')).filter(visible);

  const headerActionTexts = () => {
    let cluster = null;

    try {
      cluster = document.querySelector(headerActionsSelector);
    } catch (error) {
      cluster = null;
    }

    if (!cluster || !visible(cluster)) {
      return [];
    }

    return Array.from(cluster.querySelectorAll('button,a,[role="button"],input[type="button"],input[type="submit"]'))
      .filter(visible)
      .map(labelOf)
      .filter((label) => label.length > 0);
  };

  const readTabBaseline = () => {
    try {
      const raw = window.sessionStorage.getItem('litespec-tab-baseline');

      return raw ? JSON.parse(raw) : null;
    } catch (error) {
      return null;
    }
  };

  const writeTabBaseline = (baseline) => {
    try {
      window.sessionStorage.setItem('litespec-tab-baseline', JSON.stringify(baseline));
    } catch (error) {
      // A page without session storage still audits; the check run reads the live tablist.
    }
  };

  if (mode === 'tab-layout') {
    const list = firstPageTablist();

    if (!list) {
      return JSON.stringify({ count: 0 });
    }

    const tabs = visibleTabsOf(list);

    if (typeof config.tabIndex === 'number') {
      const tab = tabs[config.tabIndex];

      if (!tab) {
        return JSON.stringify({ clicked: false, selector: selectorOf(list) });
      }

      if (typeof tab.focus === 'function') {
        tab.focus();
      }

      tab.click();

      return JSON.stringify({ clicked: true, selector: selectorOf(tab) });
    }

    writeTabBaseline({
      top: Math.round(list.getBoundingClientRect().top * 10) / 10,
      actions: headerActionTexts(),
    });

    return JSON.stringify({ count: tabs.length, selector: selectorOf(list) });
  }

  if (mode === 'tab-layout-check') {
    if (!sensorOn('tabLayoutJump')) {
      return JSON.stringify(findings);
    }

    const list = firstPageTablist();
    const baseline = readTabBaseline();

    if (!list || !baseline) {
      return JSON.stringify(findings);
    }

    const top = Math.round(list.getBoundingClientRect().top * 10) / 10;

    if (Math.abs(top - baseline.top) > 2) {
      report(
        'tab-position-invalid',
        selectorOf(list),
        'Switching tabs moves the tab bar by ' + Math.abs(top - baseline.top).toFixed(1) + 'px.',
        'tabLayoutJump');
    }

    const actions = headerActionTexts();

    if (actions.join('|') !== (baseline.actions || []).join('|')) {
      report(
        'tab-position-invalid',
        selectorOf(list),
        'Switching tabs changes the header actions.',
        'tabLayoutJump');
    }

    return JSON.stringify(findings);
  }

  // Navigation targets: visible primary navigation links and section sub-navigation links.
  const navLinkSelector = 'nav[aria-label="primary"] a[href],header nav a[href],[data-primary-nav] a[href]';
  const subNavSelector = 'nav[aria-label="section"] a[href],[data-sub-nav] a[href],main nav a[href]';

  // The main landmark for the navigation modes. It is read here because the
  // shared mainEl binding below is declared after these modes.
  const shiftMain = (() => {
    try {
      const main = document.querySelector('main');

      return main && visible(main) ? main : null;
    } catch (error) {
      return null;
    }
  })();

  const visibleNavLinks = (selector) => {
    try {
      return Array.from(document.querySelectorAll(selector))
        .filter(visible)
        .filter((link) => (link.getAttribute('href') || '').length > 0);
    } catch (error) {
      return [];
    }
  };

  if (mode === 'route-nav-targets') {
    const targetOf = (link) => ({ selector: selectorOf(link), href: link.href || '' });
    const primary = visibleNavLinks(navLinkSelector).map(targetOf);
    const sub = visibleNavLinks(subNavSelector).map(targetOf);

    return JSON.stringify({ primary, sub, count: primary.length + sub.length });
  }

  if (mode === 'route-nav-click') {
    const group = config.group === 'sub' ? visibleNavLinks(subNavSelector) : visibleNavLinks(navLinkSelector);
    const linkIndex = typeof config.index === 'number' ? config.index : 0;
    const link = group[linkIndex];

    if (!link) {
      return JSON.stringify({ clicked: false, selector: navLinkSelector });
    }

    const before = window.location.href;

    // The read step judges sub-navigation persistence only after a sub-navigation click.
    if (window.__litespecRouteShift) {
      window.__litespecRouteShift.group = config.group === 'sub' ? 'sub' : 'primary';
    }

    if (typeof link.focus === 'function') {
      link.focus();
    }

    link.click();

    return JSON.stringify({ clicked: true, selector: selectorOf(link), urlBefore: before, urlAfter: window.location.href });
  }

  // Route stability baseline: every layout-shift entry after the click counts.
  // Never filter on hadRecentInput: the flag stays true for 500 ms after any
  // discrete input such as a click, so skipping flagged entries would hide
  // every shift a click-triggered navigation causes.
  if (mode === 'route-shift-start') {
    const h1 = (shiftMain || document).querySelector ? (shiftMain || document).querySelector('h1') : null;
    const state = {
      url: window.location.href,
      entries: [],
      mainLeft: shiftMain ? shiftMain.getBoundingClientRect().left : null,
      h1Top: h1 && visible(h1) ? h1.getBoundingClientRect().top : null,
      h1Size: h1 && visible(h1) ? getComputedStyle(h1).fontSize : null,
      gutter: null,
      subNav: null,
      frames: [],
    };

    try {
      const scroller = document.scrollingElement || document.documentElement;
      state.gutter = getComputedStyle(scroller).scrollbarGutter || getComputedStyle(document.body).scrollbarGutter;
    } catch (error) {
      state.gutter = null;
    }

    try {
      const sub = document.querySelector('nav[aria-label="section"],[data-sub-nav]');
      state.subNav = sub && visible(sub) ? sub : null;
    } catch (error) {
      state.subNav = null;
    }

    window.__litespecRouteShift = state;

    // Buffered entries from before this start belong to the page load and to the audit's own
    // viewport changes, not to the navigation, so only entries from this moment on count.
    const shiftFrom = performance.now();

    try {
      const observer = new PerformanceObserver((list) => {
        for (const entry of list.getEntries()) {
          if (entry.entryType === 'layout-shift' && typeof entry.value === 'number' && entry.startTime >= shiftFrom) {
            state.entries.push(entry.value);
          }
        }
      });
      observer.observe({ type: 'layout-shift', buffered: true });
      state.observer = observer;
    } catch (error) {
      // A page without layout-shift support still audits the geometry below.
    }

    const started = performance.now();
    const headerNow = () => {
      try {
        const header = document.querySelector('main header,[role="banner"]');
        return header && visible(header) ? header : null;
      } catch (error) {
        return null;
      }
    };
    const sample = () => {
      const header = headerNow();
      const live = (shiftMain || document).querySelector ? (shiftMain || document).querySelector('h1') : null;
      state.frames.push({
        url: window.location.href,
        header: header !== null,
        busy: document.querySelector('[aria-busy="true"],[data-loading]') !== null,
        h1Size: live && visible(live) ? getComputedStyle(live).fontSize : null,
      });

      if (performance.now() - started < 1200) {
        requestAnimationFrame(sample);
      }
    };
    requestAnimationFrame(sample);

    if (document.fonts && document.fonts.ready) {
      document.fonts.ready.then(() => {
        const settled = (shiftMain || document).querySelector ? (shiftMain || document).querySelector('h1') : null;
        state.fontsH1Top = settled && visible(settled) ? settled.getBoundingClientRect().top : null;
      }).catch(() => {});
    }

    return JSON.stringify({ started: true });
  }

  if (mode === 'route-shift-read') {
    if (!sensorOn('routeStability')) {
      return JSON.stringify(findings);
    }

    const state = window.__litespecRouteShift;

    if (!state) {
      return JSON.stringify(findings);
    }

    try {
      if (state.observer) {
        state.observer.disconnect();
      }
    } catch (error) {
      // A stopped observer still leaves the entries it buffered.
    }

    const total = state.entries.reduce((sum, value) => sum + value, 0);
    const scope = selectorOf(shiftMain || document.body);

    if (total > maxShift) {
      report(
        'route-shift-failed',
        scope,
        'Navigating shifts layout by ' + total.toFixed(3) + '; keep it within ' + maxShift + '.',
        'routeStability');
    }

    if (shiftMain && typeof state.mainLeft === 'number') {
      const drift = Math.abs(shiftMain.getBoundingClientRect().left - state.mainLeft);

      if (drift > 1) {
        report(
          'route-shift-failed',
          scope,
          'Navigating moves the main column edge by ' + drift.toFixed(1) + 'px; keep it within 1px.',
          'routeStability');
      }
    }

    if (typeof state.gutter === 'string' && state.gutter.length > 0 && state.gutter.indexOf('stable') < 0) {
      report(
        'route-shift-failed',
        scope,
        'The scroll container misses a stable scrollbar gutter.',
        'routeStability');
    }

    const liveH1 = (shiftMain || document).querySelector ? (shiftMain || document).querySelector('h1') : null;
    const settledTop = typeof state.fontsH1Top === 'number' ? state.fontsH1Top : state.h1Top;

    if (liveH1 && visible(liveH1) && typeof settledTop === 'number') {
      const moved = Math.abs(liveH1.getBoundingClientRect().top - settledTop);

      if (moved > 1) {
        report(
          'route-shift-failed',
          selectorOf(liveH1),
          'The heading moves by ' + moved.toFixed(1) + 'px across the font load; keep it within 1px.',
          'routeStability');
      }
    }

    if (state.subNav) {
      let current = null;

      try {
        current = document.querySelector('nav[aria-label="section"],[data-sub-nav]');
      } catch (error) {
        current = null;
      }

      // A primary navigation click may leave the section, and a sub-navigation link may lead
      // out of it; only a section that still shows its navigation must keep the same element.
      if (state.group === 'sub' && current !== null && current !== state.subNav) {
        report(
          'route-shift-failed',
          selectorOf(current),
          'A sub-navigation click replaces the sub-navigation element.',
          'routeStability');
      }
    }

    return JSON.stringify(findings);
  }

  if (mode === 'loading-frame-read') {
    if (!sensorOn('loadingFrameStability')) {
      return JSON.stringify(findings);
    }

    const state = window.__litespecRouteShift;

    if (!state || !state.frames) {
      return JSON.stringify(findings);
    }

    for (const frame of state.frames) {
      if (frame.url === state.url) {
        continue;
      }

      if (!frame.header) {
        report(
          'loading-frame-collapsed',
          selectorOf(shiftMain || document.body),
          frame.busy
            ? 'A loading frame shows a busy status with no header after the address changes.'
            : 'A loading frame shows no header after the address changes.',
          'loadingFrameStability');
        break;
      }

      if (state.h1Size && frame.h1Size && frame.h1Size !== state.h1Size) {
        report(
          'loading-frame-collapsed',
          selectorOf(shiftMain || document.body),
          'A loading frame renders the heading at ' + frame.h1Size + ' instead of ' + state.h1Size + '.',
          'loadingFrameStability');
        break;
      }
    }

    return JSON.stringify(findings);
  }

  if (mode === 'navigation-focus-read') {
    if (!sensorOn('navigationFocusContinuity')) {
      return JSON.stringify(findings);
    }

    const scope = selectorOf(shiftMain || document.body);
    const active = document.activeElement;
    const h1 = (shiftMain || document).querySelector ? (shiftMain || document).querySelector('h1') : null;
    const onHeading = h1 !== null && (active === h1 || h1.contains(active));
    const onMain = shiftMain !== null && active === shiftMain;

    if (!onHeading && !onMain) {
      report(
        'navigation-focus-lost',
        scope,
        'After navigating, focus sits outside the heading and the main region.',
        'navigationFocusContinuity');
    }

    if (window.scrollX > 1 || window.scrollY > 1) {
      report(
        'navigation-focus-lost',
        scope,
        'After navigating, the page is scrolled away from the top.',
        'navigationFocusContinuity');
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
  if (sensorOn('surfaceNesting')) {
    for (const element of document.querySelectorAll('*')) {
      if (!isBox(element) || nestingIgnored(element)) {
        continue;
      }

      let ancestor = element.parentElement;

      while (ancestor && ancestor.tagName !== 'BODY' && ancestor.tagName !== 'HTML') {
        if (isBox(ancestor) && !nestingIgnored(ancestor)) {
          report('surface-nesting-invalid', selectorOf(element), 'A surface inside another surface draws its own border.', 'surfaceNesting');
          break;
        }

        ancestor = ancestor.parentElement;
      }
    }
  }

  // A header, a marked surface, or a padded rounded box that shares its fill with the
  // surface behind it while drawing no border of its own.
  if (sensorOn('surfaceContrast')) {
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
        report('surface-contrast-failed', selectorOf(element), 'A surface shares its fill with the surface behind it.', 'surfaceContrast');
      }
    }
  }

  // A field whose nearest filled ancestor is the page itself.
  if (sensorOn('fieldSurface')) {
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
        report('field-surface-missing', selectorOf(field), 'A field sits on the page background.', 'fieldSurface');
      }
    }
  }

  // A short-valued field that spans the form: a code or short entry, a date, or a number.
  if (sensorOn('fieldWidth')) {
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
        report('field-width-invalid', selectorOf(field), 'A short field spans the form.', 'fieldWidth');
      }
    }
  }

  // Sibling buttons in one flex row: one size, and never one action alone on the last line.
  const buttonSelector = 'button,input[type="button"],input[type="submit"],input[type="reset"],[role="button"]';
  const controlSelector = 'button,input:not([type="hidden"]):not([type="checkbox"]):not([type="radio"]),select,[role="button"],a[data-variant]';
  const buttonHeightReported = new Set();

  if (sensorOn('actionGroup')) {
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
        report('action-group-invalid', selectorOf(group), 'Actions in one group have different sizes.', 'actionGroup');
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
            report('action-group-invalid', selectorOf(group), 'An action group strands one action on its own row.', 'actionGroup');
          }
        }
      }
    }
  }

  // Sensor 2: Control uniformity (buttons, inputs, selects inside ActionBar, FieldRow, or control rows).
  const controlGroupSeen = new Set();
  const controlContainers = document.querySelectorAll('[data-action-bar],[data-field-row],[data-slot="action-bar"],[data-slot="field-row"],.action-bar,.field-row,form [class*="flex"],form [class*="grid"]');

  if (sensorOn('controlUniformity')) {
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

      // Group controls on the same visual row (vertical projection overlaps). A field drawn by a
      // wrapper around it, such as an amount with its currency beside it, is measured by the wrapper
      // that draws its boundary, the box a person sees.
      const rows = [];
      const drawnBox = (control) => {
        const parent = control.parentElement;

        return parent && !hasBorder(control) && hasBorder(parent) && parent.matches(':has(> input, > select, > textarea)')
          ? parent
          : control;
      };

      for (const control of controls) {
        const rect = drawnBox(control).getBoundingClientRect();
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
            'Controls in one row differ in height by ' + Math.round(heightDiff) + 'px.',
            'controlUniformity');
          break;
        }

        if (centerDiff > 1) {
          report(
            'control-uniformity-invalid',
            selectorOf(group),
            'Controls in one row misalign vertically by ' + centerDiff.toFixed(1) + 'px.',
            'controlUniformity');
          break;
        }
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

  if (sensorOn('primaryAction') && primaries.length > 1) {
    report('primary-action-duplicate', selectorOf(scope), 'The view shows ' + primaries.length + ' primary actions.', 'primaryAction');
  }

  // A column whose body cells mostly parse as numbers or money but aligns to the start.
  // Currency signs stay as escapes so this file holds ASCII only.
  const money = /^\s*(?:[A-Z]{3}\s?|[$\u20AC\u00A3\u00A5\u20B9]\s?)?[-+\u2212]?[0-9][0-9.,\s\u00A0\u202F]*\s*(?:[A-Z]{3}|[%])?\s*$/;
  // An amount or a measured number carries a currency, a decimal part or a percent sign.
  // A bare run of digits is an identifier (an account code, a year) and reads from the start.
  const measured = (text) => money.test(text) && /[A-Z]{3}|[$\u20AC\u00A3\u00A5\u20B9%]|[.,][0-9]/.test(text);

  if (sensorOn('columnAlignment')) {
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
              'A numeric column aligns to the start.',
              'columnAlignment');
          }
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
    // An element marked data-allow-identifier shows a reference on purpose, such as an event
    // id a person quotes to support; a message key or a null stays a defect even there.
    const allowedIdentifier = text.parentElement.closest('[data-allow-identifier]') !== null;

    if ((!allowedIdentifier && (guid.test(shown) || (!literal && kebabCode.test(shown))))
      || messageKey.test(shown)
      || shown === 'null' || shown === 'undefined' || shown === '(null)' || shown.includes('(null)')) {
      report('text-code-invalid', selectorOf(text.parentElement), "The page shows the code '" + excerpt + "'.");
    }

    if (text.parentElement && !literal) {
      textParents.add(text.parentElement);
    }

    text = walker.nextNode();
  }

  // A tab label that wraps, or a tab list that wraps to two rows.
  if (sensorOn('tabLabels')) {
    for (const list of document.querySelectorAll('[role="tablist"]')) {
      if (!visible(list)) {
        continue;
      }

      const tabs = Array.from(list.querySelectorAll('[role="tab"]')).filter(visible);

      if (new Set(tabs.map((tab) => tab.offsetTop)).size > 1) {
        report('tab-label-invalid', selectorOf(list), 'A tab list wraps to two rows.', 'tabLabels');
      }

      for (const tab of tabs) {
        if (tab.scrollHeight > tab.clientHeight + 1) {
          report('tab-label-invalid', selectorOf(tab), 'A tab label wraps.', 'tabLabels');
        }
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

  // Determine declared or DOM page type and main container width for geometry sensors and drift.
  const pageTypeHost = document.querySelector('[data-page-type]');
  const detectedPageType = config.pageType
    || (pageTypeHost ? pageTypeHost.getAttribute('data-page-type') : null)
    || null;

  const mainEl = document.querySelector('main');
  let mainWidth = null;
  let mainLeft = 0;
  let headingLeft = 0;
  let topbarWidth = 0;

  if (mainEl && visible(mainEl)) {
    const mainRect = mainEl.getBoundingClientRect();
    const visibleChildren = Array.from(mainEl.children).filter(visible);
    const singleChild = visibleChildren.length === 1 ? visibleChildren[0] : null;

    if (singleChild && singleChild.getBoundingClientRect().width < mainRect.width - 1) {
      mainWidth = Math.round(singleChild.getBoundingClientRect().width);
    } else {
      mainWidth = Math.round(mainRect.width);
    }

    mainLeft = Math.round(mainRect.left);
    const geomH1 = mainEl.querySelector('h1');
    headingLeft = geomH1 && visible(geomH1) ? Math.round(geomH1.getBoundingClientRect().left) : 0;
    const geomHeader = mainEl.querySelector('header,[role="banner"]') || document.querySelector('header,[role="banner"]');
    topbarWidth = geomHeader && visible(geomHeader) ? Math.round(geomHeader.getBoundingClientRect().width) : 0;
  }

  // Sensor 1: Column edge alignment (top-level sections stacked in a column share left and right edges within 1px).
  if (sensorOn('columnEdges') && mainEl && visible(mainEl)) {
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
            'Top-level section misaligns on its ' + edge + ' edge by ' + diff + 'px.',
            'columnEdges');
        }
      }
    }
  }

  // Sensor 3: Grid symmetry (desktop >= 1024px multi-column MetricGrid or card grids without orphan trailing cell).
  if (sensorOn('gridSymmetry') && window.innerWidth >= 1024) {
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
            'A multi-column grid leaves an orphan trailing cell on its last row.',
            'gridSymmetry');
        }
      }
    }
  }

  // Sensor 4: Form width cap (main form containers on FormPage and SettingsPage stay within 720px).
  // The cap is a rule of the focused form page types; a WorkPage editor whose line table needs
  // the full width, or a list filter, is not a focused form.
  const isFormPageType = detectedPageType === 'FormPage' || detectedPageType === 'SettingsPage';

  if (sensorOn('formWidth') && window.innerWidth >= 768 && isFormPageType) {
    const formScope = mainEl || document.body;

    if (formScope) {
      for (const form of formScope.querySelectorAll(formContainerSelector)) {
        if (!visible(form) || form.closest('header,nav,[role="search"],[data-filter-bar]')) {
          continue;
        }

        const fields = Array.from(form.querySelectorAll('input:not([type="hidden"]),select,textarea')).filter(visible);

        if (!isFormPageType && fields.length < 2) {
          continue;
        }

        const formWidth = form.getBoundingClientRect().width;

        if (formWidth > 720) {
          report(
            'form-width-exceeded',
            selectorOf(form),
            'Main form container is ' + Math.round(formWidth) + 'px wide; keep it within 720px.',
            'formWidth');
        }
      }
    }
  }

  // Sensor 5: Vertical bloat / whitespace ratio (non-list, non-report screens within 2.2x viewport height).
  const hasLargeTable = mainEl
    ? Array.from(mainEl.querySelectorAll('table')).some((table) => visible(table) && table.querySelectorAll('tr').length >= 5)
    : false;
  const isListOrReport = detectedPageType === 'ListPage'
    || detectedPageType === 'ReportPage'
    || (!detectedPageType && hasLargeTable);

  if (sensorOn('verticalBloat') && window.innerWidth >= 1280 && !isListOrReport) {
    const scrollHeight = document.documentElement.scrollHeight;
    const maxAllowed = window.innerHeight * 2.2;

    if (scrollHeight > maxAllowed) {
      report(
        'vertical-bloat-exceeded',
        selectorOf(mainEl || document.body),
        'Page height is ' + Math.round(scrollHeight) + 'px; keep non-list screens within 2.2x viewport height.',
        'verticalBloat');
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
            'Main region whitespace ratio is ' + Math.round(whitespaceRatio * 100) + '%; keep tall screens dense and focused.',
            'verticalBloat');
        }
      }
    }
  }

  // Sensor 6: Surface count per viewport/region (<= 3 on standard page types, <= 5 on HomePage and ReportPage).
  if (sensorOn('surfaceCount') && scope) {
    const surfaceNodes = [];

    for (const el of scope.querySelectorAll('*')) {
      if (!visible(el) || el === scope) {
        continue;
      }

      const qualifies = (isBox(el) && !nestingIgnored(el))
        || el.matches(layerSelector);

      if (!qualifies) {
        continue;
      }

      let hasSurfaceAncestor = false;
      let parent = el.parentElement;

      while (parent && parent !== scope) {
        if ((isBox(parent) && !nestingIgnored(parent))
          || parent.matches(layerSelector)) {
          hasSurfaceAncestor = true;
          break;
        }

        parent = parent.parentElement;
      }

      if (!hasSurfaceAncestor) {
        surfaceNodes.push(el);
      }
    }

    const maxSurfaces = detectedPageType === 'HomePage' || detectedPageType === 'ReportPage' ? 5 : 3;

    if (surfaceNodes.length > maxSurfaces) {
      report(
        'surface-count-exceeded',
        selectorOf(scope),
        'The view renders ' + surfaceNodes.length + ' top-level surfaces; keep at most ' + maxSurfaces + '.',
        'surfaceCount');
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
  const isStandaloneScreen = detectedPageType === 'AuthPage'
    || detectedPageType === 'OutcomePage'
    || document.querySelector('[data-page-type="AuthPage"],[data-page-type="OutcomePage"],[data-empty-state],[data-auth-page]') !== null;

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

  // Sensor overlap: a header title and its controls, or two header controls, intersect by more than 1px.
  if (sensorOn('overlap')) {
    for (const header of document.querySelectorAll('header,[role="banner"]')) {
      if (!visible(header)) {
        continue;
      }

      const titles = Array.from(header.querySelectorAll('h1,h2,[data-header-title]')).filter(visible);
      const controls = Array.from(header.querySelectorAll('button,a[href],[role="button"],input,select,textarea')).filter(visible);
      const pairs = [];

      for (const title of titles) {
        for (const control of controls) {
          if (!title.contains(control) && !control.contains(title)) {
            pairs.push([title, control]);
          }
        }
      }

      for (let i = 0; i < controls.length; i++) {
        for (let j = i + 1; j < controls.length; j++) {
          if (!controls[i].contains(controls[j]) && !controls[j].contains(controls[i])) {
            pairs.push([controls[i], controls[j]]);
          }
        }
      }

      for (const pair of pairs) {
        if (boxesIntersect(pair[0].getBoundingClientRect(), pair[1].getBoundingClientRect(), 1)) {
          report('element-overlap-shown', selectorOf(pair[1]), 'Two header elements overlap by more than 1px.', 'overlap');
        }
      }
    }
  }

  // Sensor svgLabelCollision: two visible SVG text boxes in one svg intersect.
  if (sensorOn('svgLabelCollision')) {
    for (const svg of document.querySelectorAll('svg')) {
      if (!visible(svg)) {
        continue;
      }

      const boxes = Array.from(svg.querySelectorAll('text')).filter(visible).map((el) => ({ el, rect: el.getBoundingClientRect() }));

      for (let i = 0; i < boxes.length; i++) {
        for (let j = i + 1; j < boxes.length; j++) {
          if (boxesIntersect(boxes[i].rect, boxes[j].rect, 0.5)) {
            report('chart-label-overlap-shown', selectorOf(boxes[j].el), 'Two chart labels overlap.', 'svgLabelCollision');
            break;
          }
        }
      }
    }
  }

  // Sensor minControlGap: a control sits closer than the profile gap to a table head or rule it overlaps horizontally.
  if (sensorOn('minControlGap')) {
    const gapControls = Array.from(
      document.querySelectorAll('button,input:not([type="hidden"]):not([type="checkbox"]):not([type="radio"]),select,textarea,[role="button"]'))
      .filter(visible);
    const gapRefs = Array.from(document.querySelectorAll('thead,hr')).filter(visible);
    // A control inside a fixed layer, such as a floating dock, floats over the page: its distance to
    // a table head depends on the scroll position, not on the layout.
    const floating = (element) => {
      for (let node = element; node; node = node.parentElement) {
        if (getComputedStyle(node).position === 'fixed') {
          return true;
        }
      }

      return false;
    };

    for (const control of gapControls) {
      if (floating(control)) {
        continue;
      }

      const box = control.getBoundingClientRect();
      const controlTable = control.closest('table');

      for (const ref of gapRefs) {
        if (ref === control || ref.contains(control) || control.contains(ref)) {
          continue;
        }

        if (controlTable && controlTable === ref.closest('table')) {
          continue;
        }

        const refBox = ref.getBoundingClientRect();

        if (Math.min(box.right, refBox.right) - Math.max(box.left, refBox.left) <= 0) {
          continue;
        }

        if (Math.min(box.bottom, refBox.bottom) - Math.max(box.top, refBox.top) > 0) {
          continue;
        }

        const gap = Math.min(Math.abs(box.top - refBox.bottom), Math.abs(refBox.top - box.bottom));

        if (gap < controlGapPx) {
          report(
            'control-gap-failed',
            selectorOf(control),
            'A control sits ' + gap.toFixed(1) + 'px from a table head or rule; keep at least ' + controlGapPx + 'px.',
            'minControlGap');
          break;
        }
      }
    }
  }

  // Sensor radiusConsistency: top-level framed surfaces use more than one corner radius.
  if (sensorOn('radiusConsistency')) {
    let surfaceNodes = [];

    try {
      surfaceNodes = Array.from(document.querySelectorAll(surfaceSelector)).filter(visible);
    } catch (error) {
      surfaceNodes = [];
    }

    const framed = [];

    for (const candidate of surfaceNodes) {
      const style = getComputedStyle(candidate);
      const bordered = ['Top', 'Right', 'Bottom', 'Left'].every(
        (side) => parseFloat(style['border' + side + 'Width']) > 0 && style['border' + side + 'Style'] !== 'none');

      if (!bordered) {
        continue;
      }

      const rect = candidate.getBoundingClientRect();

      if (radiusOf(candidate) < 6 || rect.width < 200 || rect.height < 60) {
        continue;
      }

      let nested = false;
      let ancestor = candidate.parentElement;

      while (ancestor && ancestor.tagName !== 'BODY' && ancestor.tagName !== 'HTML') {
        if (ancestor instanceof Element && safeMatches(ancestor, surfaceSelector)) {
          nested = true;
          break;
        }

        ancestor = ancestor.parentElement;
      }

      if (!nested) {
        framed.push(candidate);
      }
    }

    const radii = framed.map((el) => Math.round(radiusOf(el)));

    framed.forEach((el, index) => {
      if (index > 0 && radii[index] !== radii[0]) {
        report('surface-radius-invalid', selectorOf(el), 'Top-level surfaces use more than one corner radius.', 'radiusConsistency');
      }
    });
  }

  // Sensor buttonContrast: a filled button too close to its background, or an unframed button in a header.
  if (sensorOn('buttonContrast')) {
    const contrastRatio = (first, second) => {
      const high = Math.max(luminance(first), luminance(second));
      const low = Math.min(luminance(first), luminance(second));

      return (high + 0.05) / (low + 0.05);
    };

    for (const button of document.querySelectorAll('button,[role="button"],input[type="button"],input[type="submit"]')) {
      if (!visible(button) || button.hasAttribute('disabled') || button.getAttribute('aria-disabled') === 'true') {
        continue;
      }

      if (!labelOf(button)) {
        continue;
      }

      const style = getComputedStyle(button);
      const fill = parseRgb(style.backgroundColor);

      if (fill && fill.a >= 0.99) {
        let behind = null;
        let node = button.parentElement;

        while (node) {
          const candidate = parseRgb(getComputedStyle(node).backgroundColor);

          if (candidate && candidate.a >= 0.99) {
            behind = candidate;
            break;
          }

          node = node.parentElement;
        }

        if (!behind) {
          continue;
        }

        const border = parseRgb(style.borderTopColor);
        const borderContrast = border && border.a >= 0.99 ? contrastRatio(border, behind) : 0;
        const fillContrast = contrastRatio(fill, behind);

        // Every non-ghost, non-link button must achieve >= 3.0:1 contrast via either its fill
        // or its border against the rendered background (WCAG 2.2 SC 1.4.11).
        const variant = (button.getAttribute('data-variant') || '').toLowerCase();
        const isGhostOrLink = variant === 'ghost' || variant === 'link';

        if (fillContrast < 1.02) {
          if (!hasBorder(button)) {
            if (!isGhostOrLink && button.closest('header,[role="banner"],[role="toolbar"]')) {
              report('button-contrast-failed', selectorOf(button), 'An unframed button sits in a header or toolbar.', 'buttonContrast');
            }
          } else if (!isGhostOrLink && borderContrast < 3.0) {
            report('button-contrast-failed', selectorOf(button), 'A button border reaches below 3.0:1 against its background.', 'buttonContrast');
          }
        } else if (!isGhostOrLink && fillContrast < 3.0 && borderContrast < 3.0) {
          report('button-contrast-failed', selectorOf(button), 'A button fill and border both sit below 3.0:1 against its background.', 'buttonContrast');
        }
      } else if (!hasBorder(button) && button.closest('header,[role="banner"],[role="toolbar"]')) {
        report('button-contrast-failed', selectorOf(button), 'An unframed button sits in a header or toolbar.', 'buttonContrast');
      }
    }
  }

  // Sensor cursorPointer: an enabled button or tab without the pointer cursor.
  if (sensorOn('cursorPointer')) {
    for (const control of document.querySelectorAll('button,[role="tab"]')) {
      if (!visible(control) || control.hasAttribute('disabled') || control.getAttribute('aria-disabled') === 'true') {
        continue;
      }

      if (getComputedStyle(control).cursor !== 'pointer') {
        report('control-cursor-missing', selectorOf(control), 'An enabled control misses the pointer cursor.', 'cursorPointer');
      }
    }
  }

  // Sensor noDoubleBorders: a tab list with an inset shadow inside a parent with a bottom border.
  if (sensorOn('noDoubleBorders')) {
    for (const list of document.querySelectorAll('[role="tablist"]')) {
      if (!visible(list)) {
        continue;
      }

      const shadow = getComputedStyle(list).boxShadow;

      if (!shadow || shadow === 'none' || shadow.indexOf('inset') < 0) {
        continue;
      }

      const parent = list.parentElement;

      if (!parent) {
        continue;
      }

      const parentStyle = getComputedStyle(parent);

      if (parseFloat(parentStyle.borderBottomWidth) > 0 && parentStyle.borderBottomStyle !== 'none') {
        report(
          'tab-border-duplicate',
          selectorOf(list),
          'A tab list with an inset shadow sits in a parent with a bottom border.',
          'noDoubleBorders');
      }
    }
  }

  // Sensor noTableBottomGap: a table in a surface with no footer leaves more than 6px below it.
  if (sensorOn('noTableBottomGap')) {
    for (const table of document.querySelectorAll('table')) {
      if (!visible(table)) {
        continue;
      }

      let surface = null;

      try {
        surface = table.closest(surfaceSelector);
      } catch (error) {
        surface = null;
      }

      if (!surface || !visible(surface)) {
        continue;
      }

      let footer = null;

      try {
        footer = surface.querySelector(tableFooterSelector);
      } catch (error) {
        footer = null;
      }

      if (footer && visible(footer)) {
        continue;
      }

      const tableBox = table.getBoundingClientRect();

      if (surface.getBoundingClientRect().bottom - tableBox.bottom <= 6) {
        continue;
      }

      const followers = Array.from(surface.querySelectorAll('*')).filter((el) => {
        if (!(el instanceof Element) || !visible(el) || el === surface) {
          return false;
        }

        if (el.contains(table) || table.contains(el)) {
          return false;
        }

        return el.getBoundingClientRect().top >= tableBox.bottom - 1;
      });

      if (followers.length === 0) {
        report(
          'table-footer-gap-invalid',
          selectorOf(table),
          'A table inside a surface leaves more than 6px below it with no footer.',
          'noTableBottomGap');
      }
    }
  }

  // Sensor overlayButtonOrder in the default pass: every overlay already open on page load.
  if (sensorOn('overlayButtonOrder') && overlayButtonOrder !== 'any') {
    for (const overlay of document.querySelectorAll(overlaySelector)) {
      if (visible(overlay)) {
        checkOverlayButtonOrder(overlay);
      }
    }
  }

  // Sensor formGridParity: same-row inputs share a height, rows leave no wide gap, submit stays narrow.
  if (sensorOn('formGridParity')) {
    for (const form of document.querySelectorAll('form')) {
      if (!visible(form)) {
        continue;
      }

      const formWidth = form.getBoundingClientRect().width;
      const fields = Array.from(form.querySelectorAll('input:not([type="hidden"]),select,textarea')).filter(visible);
      const rows = [];

      for (const field of fields) {
        const rect = field.getBoundingClientRect();
        let placed = false;

        for (const row of rows) {
          const ref = row[0].rect;

          if (Math.min(rect.bottom, ref.bottom) > Math.max(rect.top, ref.top)) {
            row.push({ el: field, rect });
            placed = true;
            break;
          }
        }

        if (!placed) {
          rows.push([{ el: field, rect }]);
        }
      }

      for (const row of rows) {
        if (row.length < 2) {
          continue;
        }

        const heights = row.map((item) => item.rect.height);

        if (Math.max.apply(null, heights) - Math.min.apply(null, heights) > 2) {
          report('form-row-invalid', selectorOf(row[0].el), 'Inputs in one row differ in height by more than 2px.', 'formGridParity');
        }

        const ordered = row.slice().sort((a, b) => a.rect.left - b.rect.left);

        for (let i = 0; i + 1 < ordered.length; i++) {
          const gap = ordered[i + 1].rect.left - ordered[i].rect.right;

          if (formWidth > 0 && gap > 0.25 * formWidth) {
            report(
              'form-row-invalid',
              selectorOf(form),
              'A form row leaves an unexplained gap wider than a quarter of the form.',
              'formGridParity');
            break;
          }
        }
      }

      // From a tablet width up a submit button stays a compact control; on a phone a full-width
      // submit is the expected reachable target, so only its staying inside the form is judged.
      for (const submit of Array.from(form.querySelectorAll('button[type="submit"],input[type="submit"]')).filter(visible)) {
        if (window.innerWidth >= 640 && submit.getBoundingClientRect().width > 320) {
          report('form-row-invalid', selectorOf(submit), 'A submit button is wider than 320px.', 'formGridParity');
        }
      }
    }
  }

  // Sensor breadcrumbContract: the trail links home and names the active tab.
  if (sensorOn('breadcrumbContract') && breadcrumbMode !== 'off') {
    let trail = null;

    try {
      trail = document.querySelector('nav[aria-label="breadcrumb"],nav[aria-label="breadcrumbs"],[data-breadcrumbs],nav.breadcrumb');
    } catch (error) {
      trail = null;
    }

    if (trail && visible(trail)) {
      const links = Array.from(trail.querySelectorAll('a[href]')).filter(visible);
      const home = links.some((link) => {
        const href = link.getAttribute('href') || '';
        const text = (link.textContent || '').trim().toLowerCase();

        return href === '/' || /(^|\/)home\/?$/i.test(href) || text === 'home';
      });

      if (!home) {
        report('breadcrumb-invalid', selectorOf(trail), 'A breadcrumb trail holds no link home.', 'breadcrumbContract');
      }

      if (breadcrumbIncludeActiveTab) {
        const active = document.querySelector('[role="tab"][aria-selected="true"]');
        const tabLabel = active ? labelOf(active).toLowerCase() : '';
        const trailText = (trail.textContent || '').toLowerCase();

        if (tabLabel && trailText.indexOf(tabLabel) < 0) {
          report('breadcrumb-invalid', selectorOf(trail), 'A breadcrumb trail misses the active tab.', 'breadcrumbContract');
        }
      }
    }
  }

  // Sensor noUncardedContent: a record section on the page canvas outside a surface.
  if (sensorOn('noUncardedContent') && surfacesStyle === 'carded') {
    for (const section of document.querySelectorAll('dl,section[aria-labelledby],section[data-record-section]')) {
      if (!visible(section) || section.closest('[role="dialog"],[role="alertdialog"],dialog')) {
        continue;
      }

      let surface = null;

      try {
        surface = section.closest(surfaceSelector);
      } catch (error) {
        surface = null;
      }

      if (!surface) {
        report(
          'section-surface-missing',
          selectorOf(section),
          'A record section sits on the page canvas outside a surface.',
          'noUncardedContent');
      }
    }
  }

  // Sensor textWrapsPerCharacter: visible text that wraps to narrow lines.
  if (sensorOn('textWrapsPerCharacter')) {
    try {
      const wrapCandidates = document.querySelectorAll('p,li,dd,dt,td,th,span,div,label');
      for (const element of wrapCandidates) {
        try {
          if (!visible(element)) {
            continue;
          }
          if (element.getAttribute && element.getAttribute('aria-hidden') === 'true') {
            continue;
          }
          if (element.closest('svg,code,pre')) {
            continue;
          }
          let vertical = false;
          let cursor = element;
          while (cursor && cursor instanceof Element) {
            try {
              const mode = getComputedStyle(cursor).writingMode || '';
              if (mode.indexOf('vertical') >= 0) {
                vertical = true;
                break;
              }
            } catch (error) {
              break;
            }
            cursor = cursor.parentElement;
          }
          if (vertical) {
            continue;
          }
          let ownText = '';
          for (const child of element.childNodes) {
            if (child.nodeType === 3) {
              ownText += child.nodeValue || '';
            }
          }
          ownText = ownText.trim();
          if (ownText.length < 12 || /[\n\r]/.test(ownText)) {
            continue;
          }
          const textNodes = Array.from(element.childNodes).filter(
            (child) => child.nodeType === 3 && ((child.nodeValue || '').trim().length > 0));
          if (textNodes.length === 0) {
            continue;
          }
          let lineRects = [];
          try {
            const range = document.createRange();
            for (const textNode of textNodes) {
              try {
                range.selectNodeContents(textNode);
                const parts = Array.from(range.getClientRects());
                for (const part of parts) {
                  lineRects.push(part);
                }
              } catch (error) {
                continue;
              }
            }
          } catch (error) {
            continue;
          }
          if (lineRects.length === 0) {
            continue;
          }
          const lineTops = {};
          for (const rect of lineRects) {
            lineTops[String(Math.round(rect.top))] = true;
          }
          const lineCount = Object.keys(lineTops).length;
          if (lineCount < 3) {
            continue;
          }
          const perLine = ownText.length / lineCount;
          if (perLine < 6) {
            report(
              'text-wrap-invalid',
              selectorOf(element),
              'Text renders on ' + lineCount + ' lines at ' + perLine.toFixed(1) + ' characters per line.',
              'textWrapsPerCharacter');
          }
        } catch (error) {
          continue;
        }
      }
    } catch (error) {
      // A custom selector or Range failure never breaks the audit.
    }
  }

  // Sensor repeatedStatusText: the status badge text repeats in a heading or the lead paragraph.
  if (sensorOn('repeatedStatusText')) {
    try {
      const pageTitle = document.querySelector('h1');
      let pageHeader = null;
      if (pageTitle && pageTitle instanceof Element) {
        try {
          pageHeader = pageTitle.closest('header,[role="banner"]') || pageTitle.parentElement;
        } catch (error) {
          pageHeader = pageTitle.parentElement;
        }
      }
      if (!pageHeader) {
        pageHeader = (mainEl && visible(mainEl)) ? mainEl.querySelector('header,[role="banner"]') : null;
      }
      let badge = null;
      if (pageHeader && pageHeader instanceof Element) {
        try {
          const badges = Array.from(pageHeader.querySelectorAll(statusBadgeSelector)).filter(visible);
          badge = badges.length > 0 ? badges[0] : null;
        } catch (error) {
          badge = null;
        }
      }
      if (badge) {
        const badgeText = ((badge.innerText || badge.textContent || '').trim().replace(/\s+/g, ' '));
        if (badgeText.length >= 3) {
          const wanted = badgeText.toLowerCase();
          const escapePattern = (value) => value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
          let repeated = null;
          for (const heading of document.querySelectorAll('h2,h3')) {
            if (!visible(heading)) {
              continue;
            }
            const headingText = ((heading.innerText || heading.textContent || '').trim().replace(/\s+/g, ' '));
            if (headingText.length > 0 && headingText.toLowerCase() === wanted) {
              repeated = heading;
              break;
            }
          }
          if (!repeated && pageHeader && pageTitle) {
            try {
              const paragraphs = Array.from(pageHeader.querySelectorAll('p')).filter(visible);
              let firstAfter = null;
              for (const paragraph of paragraphs) {
                if (pageTitle.compareDocumentPosition(paragraph) & Node.DOCUMENT_POSITION_FOLLOWING) {
                  firstAfter = paragraph;
                  break;
                }
              }
              if (firstAfter) {
                const leadText = ((firstAfter.innerText || firstAfter.textContent || '').trim().replace(/\s+/g, ' '));
                if (leadText.length > 0) {
                  const leadLower = leadText.toLowerCase();
                  if (wanted.indexOf(' ') >= 0 ? leadLower.indexOf(wanted) >= 0
                    : new RegExp('\\b' + escapePattern(wanted) + '\\b').test(leadLower)) {
                    repeated = firstAfter;
                  }
                }
              }
            } catch (error) {
              repeated = null;
            }
          }
          if (repeated) {
            report(
              'status-text-duplicate',
              selectorOf(repeated),
              "The status '" + badgeText + "' repeats outside its badge.",
              'repeatedStatusText');
          }
        }
      }
    } catch (error) {
      // A page without a header or badge audits clean.
    }
  }

  // Sensor sideBySideTopEdge: two side-by-side surfaces start at different tops.
  if (sensorOn('sideBySideTopEdge') && window.innerWidth >= 1024) {
    try {
      const surfaceScope = mainEl || document.body;
      let candidates = [];
      try {
        candidates = Array.from(surfaceScope.querySelectorAll(surfaceSelector)).filter(visible);
      } catch (error) {
        candidates = [];
      }
      const topLevel = [];
      for (const candidate of candidates) {
        if (candidate === surfaceScope) {
          continue;
        }
        let nested = false;
        let ancestor = candidate.parentElement;
        while (ancestor && ancestor !== surfaceScope) {
          try {
            if (ancestor.matches && ancestor.matches(surfaceSelector)) {
              nested = true;
              break;
            }
          } catch (error) {
            break;
          }
          ancestor = ancestor.parentElement;
        }
        if (!nested) {
          topLevel.push(candidate);
        }
      }
      const groups = new Map();
      for (const surface of topLevel) {
        const parent = surface.parentElement;
        if (!parent) {
          continue;
        }
        let display = '';
        let direction = '';
        try {
          const parentStyle = getComputedStyle(parent);
          display = parentStyle.display || '';
          direction = parentStyle.flexDirection || '';
        } catch (error) {
          continue;
        }
        const isGrid = display.indexOf('grid') >= 0;
        const isFlexRow = display.indexOf('flex') >= 0 && direction !== 'column' && direction !== 'column-reverse';
        if (!isGrid && !isFlexRow) {
          continue;
        }
        if (!groups.has(parent)) {
          groups.set(parent, []);
        }
        groups.get(parent).push(surface);
      }
      const reported = new Set();
      for (const list of groups.values()) {
        for (let first = 0; first < list.length; first++) {
          for (let second = first + 1; second < list.length; second++) {
            const firstRect = list[first].getBoundingClientRect();
            const secondRect = list[second].getBoundingClientRect();
            const horizontalOverlap = Math.min(firstRect.right, secondRect.right) - Math.max(firstRect.left, secondRect.left);
            if (horizontalOverlap > 0) {
              continue;
            }
            const verticalOverlap = Math.min(firstRect.bottom, secondRect.bottom) - Math.max(firstRect.top, secondRect.top);
            if (verticalOverlap <= 0) {
              continue;
            }
            if (Math.abs(firstRect.top - secondRect.top) > 1 && !reported.has(list[second])) {
              reported.add(list[second]);
              report(
                'section-top-invalid',
                selectorOf(list[second]),
                'Two side-by-side surfaces start at different tops.',
                'sideBySideTopEdge');
            }
          }
        }
      }
    } catch (error) {
      // A page without a grid or flex row of surfaces audits clean.
    }
  }

  // Sensor destructiveActionTone: a destructive action misses the danger tone.
  if (sensorOn('destructiveActionTone')) {
    const verbs = destructiveVerbs.map((verb) => String(verb).toLowerCase());
    const effectiveDanger = destructiveSelector || dangerSelector;

    for (const button of document.querySelectorAll('button,[role="button"],input[type="button"],input[type="submit"]')) {
      if (!visible(button)) {
        continue;
      }

      const label = labelOf(button).toLowerCase();

      if (!label) {
        continue;
      }

      // A destructive action names its verb and the thing it acts on ("Cancel Subscription").
      // A bare verb ("Cancel", "Close") dismisses an overlay and is not destructive.
      const words = label.split(/[\s:,\-]+/).filter((word) => word.length > 0);
      const firstWord = (words[0] || '').replace(/[^a-z0-9]+$/g, '');

      if (words.length < 2 || verbs.indexOf(firstWord) < 0 || safeMatches(button, effectiveDanger)) {
        continue;
      }

      report(
        'destructive-action-tone-invalid',
        selectorOf(button),
        'A destructive action misses the danger tone.',
        'destructiveActionTone');
    }
  }

  // Sensor headerAnatomy: the header actions cluster holds only actions, one height, primary placed, capped count.
  if (sensorOn('headerAnatomy')) {
    let clusters = [];

    try {
      clusters = Array.from(document.querySelectorAll(headerActionsSelector)).filter(visible);
    } catch (error) {
      clusters = [];
    }

    for (const cluster of clusters) {
      const labelled = Array.from(cluster.querySelectorAll('button,a[href],[role="button"],input[type="button"],input[type="submit"]'))
        .filter((el) => visible(el) && labelOf(el).length > 0);

      if (headerActionsOnlyRight) {
        const intruders = Array.from(
          cluster.querySelectorAll('[data-badge],[data-slot="badge"],.badge,[role="status"],[role="radiogroup"],[aria-haspopup="dialog"]'))
          .filter(visible);

        if (intruders.length > 0) {
          report(
            'header-anatomy-invalid',
            selectorOf(cluster),
            'A header actions cluster holds a badge, status or picker.',
            'headerAnatomy');
        }
      }

      if (headerUniformActionHeight && labelled.length > 1) {
        const heights = labelled.map((el) => el.getBoundingClientRect().height);

        if (Math.max.apply(null, heights) - Math.min.apply(null, heights) > 2) {
          report(
            'header-anatomy-invalid',
            selectorOf(cluster),
            'Header actions differ in height by more than 2px.',
            'headerAnatomy');
        }
      }

      let primaryInHeader = null;

      try {
        primaryInHeader = Array.from(cluster.querySelectorAll(contractPrimary)).filter(visible)[0] || null;
      } catch (error) {
        primaryInHeader = null;
      }

      if (primaryInHeader && headerPrimaryPosition !== 'any' && labelled.length > 0) {
        if (headerPrimaryPosition === 'rightmost' && primaryInHeader !== labelled[labelled.length - 1]) {
          report(
            'header-anatomy-invalid',
            selectorOf(cluster),
            'The primary action is not the rightmost header action.',
            'headerAnatomy');
        } else if (headerPrimaryPosition === 'leftmost' && primaryInHeader !== labelled[0]) {
          report(
            'header-anatomy-invalid',
            selectorOf(cluster),
            'The primary action is not the leftmost header action.',
            'headerAnatomy');
        }
      }

      if (labelled.length > headerMaxActions) {
        report(
          'header-anatomy-invalid',
          selectorOf(cluster),
          'A header holds ' + labelled.length + ' actions; keep at most ' + headerMaxActions + '.',
          'headerAnatomy');
      }
    }
  }

  // Sensor casingConsistency: buttons, tabs, headings and breadcrumb labels keep their role casing.
  if (sensorOn('casingConsistency')) {
    const lang = (document.documentElement.getAttribute('lang') || 'en').trim().toLowerCase();
    const primaryLang = lang.split(/[-_]/)[0];
    const sentenceCaseOnlyLocales = ['nl', 'fr', 'es', 'it', 'pt', 'sv', 'da', 'nb'];
    const isSentenceCaseOnly = sentenceCaseOnlyLocales.indexOf(primaryLang) >= 0;
    const isGerman = primaryLang === 'de';
    const localeEntry = copyLocales[lang] || copyLocales[primaryLang];
    const localeOverride = localeEntry && (localeEntry.casing === 'title-case' || localeEntry.casing === 'sentence-case' || localeEntry.casing === 'none')
      ? localeEntry.casing
      : null;
    const minorWords = primaryLang === 'nl'
      ? ['de', 'het', 'een', 'en', 'of', 'van', 'voor', 'op', 'in', 'met', 'aan', 'bij', 'uit', 'tot', 'te', 'per', 'naar', 'over', 'om']
      : primaryLang === 'de'
        ? ['der', 'die', 'das', 'ein', 'eine', 'und', 'oder', 'von', 'zu', 'mit', 'fur', 'auf', 'in', 'im', 'am']
        : primaryLang === 'fr'
          ? ['le', 'la', 'les', 'un', 'une', 'et', 'ou', 'de', 'du', 'des', 'en', 'a', 'au', 'aux', 'pour', 'par', 'sur']
          : ['a', 'an', 'and', 'as', 'at', 'by', 'for', 'from', 'in', 'into', 'of', 'on', 'or', 'per', 'the', 'to', 'with', 'via'];
    const rawProperNouns = copyProperNouns
      .map((entry) => String(entry).trim())
      .filter((entry) => entry.length > 0);
    const singleProperNouns = [];
    const phraseProperNouns = [];

    for (const entry of rawProperNouns) {
      if (/\s/.test(entry)) {
        const tokens = entry
          .split(/\s+/)
          .map((token) => token.replace(/^[^A-Za-z0-9]+|[^A-Za-z0-9]+$/g, '').toLowerCase())
          .filter((token) => token.length > 0);

        if (tokens.length > 1) {
          phraseProperNouns.push(tokens);
        } else if (tokens.length === 1) {
          singleProperNouns.push(tokens[0]);
        }
      } else {
        singleProperNouns.push(entry.toLowerCase());
      }
    }

    phraseProperNouns.sort((a, b) => b.length - a.length || b.join(' ').length - a.join(' ').length);

    const keptWords = copyAcronyms.map((word) => String(word).toLowerCase()).concat(singleProperNouns);
    const phraseSkippedIndexes = (words) => {
      const skipped = new Array(words.length).fill(false);

      for (let i = 0; i < words.length; i++) {
        if (skipped[i]) {
          continue;
        }

        for (const phrase of phraseProperNouns) {
          if (i + phrase.length > words.length) {
            continue;
          }

          let matched = true;

          for (let k = 0; k < phrase.length; k++) {
            const tokenCore = words[i + k].replace(/^[^A-Za-z0-9]+|[^A-Za-z0-9]+$/g, '').toLowerCase();

            if (tokenCore !== phrase[k]) {
              matched = false;
              break;
            }
          }

          if (matched) {
            for (let k = 0; k < phrase.length; k++) {
              skipped[i + k] = true;
            }

            break;
          }
        }
      }

      return skipped;
    };
    const tokenSkipped = (token) => {
      if (!/[A-Za-z]/.test(token) || /[^\x00-\x7F]/.test(token) || /[0-9]/.test(token)) {
        return true;
      }

      if (/[$\u20AC\u00A3\u00A5]/.test(token) || /\.[A-Za-z0-9]{2,4}$/.test(token)) {
        return true;
      }

      return keptWords.indexOf(token.toLowerCase()) >= 0;
    };
    const titleCaseInvalid = (label) => {
      const words = label.split(/\s+/).filter((word) => word.length > 0);
      const phraseSkipped = phraseSkippedIndexes(words);

      for (let i = 0; i < words.length; i++) {
        const core = words[i].replace(/^[^A-Za-z]+|[^A-Za-z]+$/g, '');

        // A word opening with a hyphen finishes a compound shared with the word before it,
        // such as the second half of "Ein- und Ausgaben", and keeps that compound's case.
        if (!core || phraseSkipped[i] || tokenSkipped(core) || words[i].startsWith('-')) {
          continue;
        }

        if ((i === 0 || i === words.length - 1) && !/^[A-Z]/.test(core)) {
          return true;
        }

        if (i > 0 && i < words.length - 1 && minorWords.indexOf(core.toLowerCase()) < 0 && !/^[A-Z]/.test(core)) {
          return true;
        }

        const stripped = core.replace(/[^A-Za-z0-9]/g, '');

        if (stripped.length > 1 && /^[A-Z0-9]+$/.test(stripped) && keptWords.indexOf(stripped.toLowerCase()) < 0) {
          return true;
        }
      }

      return false;
    };
    const sentenceCaseInvalid = (label) => {
      const words = label.split(/\s+/).filter((word) => word.length > 0);

      if (words.length === 0) {
        return false;
      }

      const phraseSkipped = phraseSkippedIndexes(words);
      const firstCore = words[0].replace(/^[^A-Za-z]+/, '');

      if (firstCore && !phraseSkipped[0] && !tokenSkipped(firstCore) && !/^[A-Z]/.test(firstCore)) {
        return true;
      }

      if (isGerman) {
        return false;
      }

      for (let i = 1; i < words.length; i++) {
        const core = words[i].replace(/^[^A-Za-z]+|[^A-Za-z]+$/g, '');

        if (!core || phraseSkipped[i] || tokenSkipped(core)) {
          continue;
        }

        if (/^[A-Z]/.test(core)) {
          return true;
        }
      }

      return false;
    };
    const casingTargets = [];

    for (const button of document.querySelectorAll('button,[role="button"],input[type="button"],input[type="submit"]')) {
      if (visible(button)) {
        casingTargets.push({ el: button, role: 'buttons' });
      }
    }

    for (const tab of document.querySelectorAll('[role="tab"]')) {
      if (visible(tab)) {
        casingTargets.push({ el: tab, role: 'tabs' });
      }
    }

    for (const heading of document.querySelectorAll('h1,h2')) {
      if (visible(heading)) {
        casingTargets.push({ el: heading, role: 'headings' });
      }
    }

    try {
      const trail = document.querySelector('nav[aria-label="breadcrumb"],nav[aria-label="breadcrumbs"],[data-breadcrumbs],nav.breadcrumb');

      if (trail && visible(trail)) {
        for (const link of trail.querySelectorAll('a')) {
          if (visible(link)) {
            casingTargets.push({ el: link, role: 'breadcrumbs' });
          }
        }
      }
    } catch (error) {
      // A custom breadcrumb selector never breaks the audit.
    }

    for (const target of casingTargets) {
      let wanted = localeOverride || roleCasing(target.role);

      if (wanted === 'none') {
        continue;
      }

      if (isSentenceCaseOnly && wanted === 'title-case') {
        wanted = 'sentence-case';
      }

      // Casing judges the words a person reads. An accessible name the page never shows, such as
      // the aria-label of an icon button, is not shown copy, and a label whose case a style sets
      // (text-transform) has its casing decided by the style, not by the written words.
      let shownTransform = 'none';

      try {
        shownTransform = getComputedStyle(target.el).textTransform || 'none';
      } catch (error) {
        shownTransform = 'none';
      }

      if (shownTransform !== 'none') {
        continue;
      }

      // A record's own name (data-name) is data written by its owner, not interface copy, so a
      // label that is one is skipped. Inside a label, the words of a date in a time element, of a
      // name, and of decoration hidden from assistive technology are dropped.
      if (target.el.closest('[data-name]')) {
        continue;
      }

      let shown = target.el.tagName === 'INPUT' ? labelOf(target.el) : (target.el.innerText || '');

      // A control's description (aria-describedby) is supporting text read after its label, such
      // as a subtitle or a state badge, so its words are not judged as the label either.
      const dropped = Array.from(target.el.querySelectorAll('time,[data-name],[aria-hidden="true"]'));

      for (const id of (target.el.getAttribute('aria-describedby') || '').split(/\s+/)) {
        const described = id ? document.getElementById(id) : null;

        if (described && target.el.contains(described)) {
          dropped.push(described);
        }
      }

      for (const time of dropped) {
        const dated = (time.innerText || '').trim();

        if (dated.length > 0) {
          shown = shown.split(dated).join(' ');
        }
      }

      // A date written out (a day, a month name, a year) keeps its locale's month casing, so it
      // stands in as one number that holds its place among the words. A label with a comma
      // followed by a space reads as a phrase, which the static copy check skips as well.
      const label = shown
        .replace(/\b\d{1,2}\.?\s+[A-Za-z]{3,10}\.?\s+\d{4}\b/g, ' 0 ')
        .trim()
        .replace(/\s+/g, ' ');

      if (!label || label.length > 50 || /[.?!]$/.test(label) || label.includes(', ')) {
        continue;
      }

      const invalid = wanted === 'sentence-case' ? sentenceCaseInvalid(label) : titleCaseInvalid(label);

      if (invalid) {
        const excerpt = label.length > 40 ? label.slice(0, 37) + '...' : label;

        report(
          'copy-casing-invalid',
          selectorOf(target.el),
          'A ' + target.role.slice(0, -1) + ' label breaks ' + wanted + ' casing: "' + excerpt + '".',
          'casingConsistency');
      }
    }
  }

  // Sensor visibleFocus: every keyboard-focusable element shows an outline, ring or
  // shadow change while focused.
  if (sensorOn('visibleFocus')) {
    const focusables = Array.from(
      document.querySelectorAll('a[href],button,input,select,textarea,[tabindex]'))
      .filter((el) => visible(el)
        && !el.hasAttribute('disabled')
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
        target.focus({ preventScroll: true });
      } catch (error) {
        try {
          target.focus();
        } catch (ignored) {
          continue;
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

  // Sensor rawIdentifierLeak: a visible identifier in main or an open dialog.
  if (sensorOn('rawIdentifierLeak')) {
    const uuidText = /[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}/;
    const leakScopes = [];

    if (mainEl && visible(mainEl)) {
      leakScopes.push(mainEl);
    }

    for (const overlay of document.querySelectorAll(overlaySelector)) {
      if (visible(overlay)) {
        leakScopes.push(overlay);
      }
    }

    for (const scopeEl of leakScopes) {
      const walk = document.createTreeWalker(scopeEl, NodeFilter.SHOW_TEXT, {
        acceptNode(node) {
          const parent = node.parentElement;

          if (!parent || !visible(parent)) {
            return NodeFilter.FILTER_REJECT;
          }

          if (parent.closest('code,pre,kbd,samp,input,textarea,select,script,style,noscript,template,[data-allow-identifier]')) {
            return NodeFilter.FILTER_REJECT;
          }

          if (parent.closest('details:not([open])')) {
            return NodeFilter.FILTER_REJECT;
          }

          return (node.nodeValue || '').trim().length === 0 ? NodeFilter.FILTER_REJECT : NodeFilter.FILTER_ACCEPT;
        },
      });

      let node = walk.nextNode();

      while (node) {
        const shown = (node.nodeValue || '').trim();

        if (uuidText.test(shown)) {
          const excerpt = shown.length > 60 ? shown.slice(0, 57) + '...' : shown;
          report('raw-identifier-shown', selectorOf(node.parentElement), "The page shows the identifier '" + excerpt + "'.", 'rawIdentifierLeak');
          break;
        }

        node = walk.nextNode();
      }
    }
  }

  // Sensor amountTypographyConsistency: marked amounts share one font family with tabular numerals.
  if (sensorOn('amountTypographyConsistency')) {
    let amounts = [];

    try {
      amounts = Array.from(document.querySelectorAll(amountSelector)).filter(visible);
    } catch (error) {
      amounts = [];
    }

    if (amounts.length > 0) {
      const families = new Set(amounts.map((el) => getComputedStyle(el).fontFamily));

      if (families.size > 1) {
        report(
          'amount-typography-inconsistent',
          selectorOf(mainEl || document.body),
          'Amounts use ' + families.size + ' font families; keep one.',
          'amountTypographyConsistency');
      } else {
        for (const amount of amounts) {
          const numeric = getComputedStyle(amount).fontVariantNumeric || '';

          if (numeric.indexOf('tabular-nums') < 0) {
            report(
              'amount-typography-inconsistent',
              selectorOf(amount),
              'An amount misses tabular numerals.',
              'amountTypographyConsistency');
            break;
          }
        }
      }
    }
  }

  // Sensor duplicateMetricOrAction: one non-zero amount in two top-level surfaces,
  // or a header action that repeats the selected tab or an empty-state button.
  if (sensorOn('duplicateMetricOrAction')) {
    const amountValue = (text) => {
      const digits = (text || '').replace(/[^0-9.\-]/g, '');

      if (digits.length === 0 || /^(-?[0.]*)?$/.test(digits)) {
        return null;
      }

      const value = Number(digits);

      return Number.isFinite(value) ? value : null;
    };

    const topSurfaces = [];
    const surfaceScope = mainEl || document.body;

    for (const candidate of surfaceScope.querySelectorAll(layerSelector)) {
      if (!visible(candidate) || candidate === surfaceScope || candidate.closest('[data-allow-repeat]')) {
        continue;
      }

      let nested = false;
      let ancestor = candidate.parentElement;

      while (ancestor && ancestor !== surfaceScope) {
        if (ancestor instanceof Element && ancestor.matches(layerSelector)) {
          nested = true;
          break;
        }

        ancestor = ancestor.parentElement;
      }

      if (!nested) {
        topSurfaces.push(candidate);
      }
    }

    const seen = new Map();

    for (const surface of topSurfaces) {
      let amounts = [];

      try {
        amounts = Array.from(surface.querySelectorAll(amountSelector)).filter(visible);
      } catch (error) {
        amounts = [];
      }

      for (const amount of amounts) {
        if (amount.closest('[data-allow-repeat]')) {
          continue;
        }

        const key = (amount.innerText || '').trim().replace(/\s+/g, ' ');
        const value = amountValue(key);

        if (key.length === 0 || value === null || value === 0) {
          continue;
        }

        if (seen.has(key) && seen.get(key) !== surface) {
          report(
            'duplicate-metric-or-action',
            selectorOf(amount),
            "The amount '" + key + "' appears on two surfaces of one screen.",
            'duplicateMetricOrAction');
          break;
        }

        seen.set(key, surface);
      }
    }

    const actions = headerActionTexts().map((label) => label.toLowerCase());
    const activeTab = document.querySelector('[role="tab"][aria-selected="true"]');
    const selectedTab = activeTab ? labelOf(activeTab).toLowerCase() : '';
    const emptyButtons = [];

    for (const empty of document.querySelectorAll('[data-empty-state]')) {
      if (!visible(empty)) {
        continue;
      }

      for (const button of empty.querySelectorAll('button,a,[role="button"]')) {
        if (visible(button)) {
          emptyButtons.push(labelOf(button).toLowerCase());
        }
      }
    }

    for (const label of actions) {
      if (label.length === 0) {
        continue;
      }

      if ((selectedTab && label === selectedTab) || emptyButtons.indexOf(label) >= 0) {
        report(
          'duplicate-metric-or-action',
          selectorOf(mainEl || document.body),
          "A header action repeats '" + label + "' from the selected tab or an empty state.",
          'duplicateMetricOrAction');
        break;
      }
    }
  }

  // Sensor cardEdgeClearance: a control inside a card keeps at least 10px from the card edge.
  if (sensorOn('cardEdgeClearance')) {
    const edgeCards = Array.from(document.querySelectorAll('[data-surface]')).filter(visible);

    for (const card of edgeCards) {
      if (card.closest('[role="dialog"],[role="alertdialog"],dialog,[role="menu"]')) {
        continue;
      }

      const cardRect = card.getBoundingClientRect();
      const edgeControls = Array.from(card.querySelectorAll('button,input,select,textarea')).filter(visible);

      for (const edgeControl of edgeControls) {
        if (edgeControl.closest('[role="dialog"],[role="alertdialog"],dialog,[role="menu"]')) {
          continue;
        }

        const edgeRect = edgeControl.getBoundingClientRect();
        const clearance = Math.min(
          edgeRect.left - cardRect.left,
          cardRect.right - edgeRect.right,
          edgeRect.top - cardRect.top,
          cardRect.bottom - edgeRect.bottom);

        if (clearance < 10) {
          report(
            'card-edge-clearance-invalid',
            selectorOf(edgeControl),
            'A control sits ' + clearance.toFixed(1) + 'px from the card edge; keep at least 10px.',
            'cardEdgeClearance');
        }
      }
    }
  }

  // Sensor inlineGap: a badge keeps at least 3.5px from the text that follows it on the same line.
  if (sensorOn('inlineGap')) {
    const inlineBadges = Array.from(
      document.querySelectorAll('.badge,[data-state-badge],[data-status-badge],[data-area-chip]')).filter(visible);

    for (const badge of inlineBadges) {
      const next = badge.nextSibling;

      if (!next || next.nodeType !== 3) {
        continue;
      }

      if ((next.nodeValue || '').trim().length === 0) {
        continue;
      }

      let textRect = null;

      try {
        const textRange = document.createRange();
        textRange.selectNodeContents(next);
        textRect = textRange.getBoundingClientRect();
      } catch (error) {
        continue;
      }

      if (!textRect) {
        continue;
      }

      const badgeRect = badge.getBoundingClientRect();

      if (Math.abs(textRect.top - badgeRect.top) >= 20) {
        continue;
      }

      const inlineGap = textRect.left - badgeRect.right;

      if (inlineGap < 3.5 && inlineGap >= -2) {
        report(
          'inline-gap-invalid',
          selectorOf(badge),
          'A badge sits ' + inlineGap.toFixed(1) + 'px from its inline text; keep at least 3.5px.',
          'inlineGap');
      }
    }
  }

  // Sensor controlUniformity on toolbars: peer controls on one toolbar row share one height.
  if (sensorOn('controlUniformity')) {
    const toolbarBars = Array.from(
      document.querySelectorAll('header,[role="search"],[data-header-actions]')).filter(visible);

    for (const bar of toolbarBars) {
      const barControls = Array.from(
        bar.querySelectorAll('button,input:not([type="hidden"]),select')).filter(visible);

      if (barControls.length < 2) {
        continue;
      }

      const barRows = [];

      for (const barControl of barControls) {
        const barRect = barControl.getBoundingClientRect();
        let barPlaced = false;

        for (const barRow of barRows) {
          if (Math.abs(barRect.top - barRow[0].rect.top) < 8) {
            barRow.push({ el: barControl, rect: barRect });
            barPlaced = true;
            break;
          }
        }

        if (!barPlaced) {
          barRows.push([{ el: barControl, rect: barRect }]);
        }
      }

      for (const barRow of barRows) {
        if (barRow.length < 2) {
          continue;
        }

        const barHeights = barRow.map((item) => item.rect.height);

        if (Math.max.apply(null, barHeights) - Math.min.apply(null, barHeights) > 2) {
          report(
            'control-uniformity-invalid',
            selectorOf(bar),
            'Controls in one toolbar differ in height by more than 2px.',
            'controlUniformity');
          break;
        }
      }
    }
  }

  // Header geometry the cross-route check reads: the header height, the h1 top
  // relative to main, and the header variant of title or lead, plus tabs.
  let headerHeight = null;
  let h1Top = null;
  let headerVariant = null;

  try {
    const pageHeader = mainEl
      ? mainEl.querySelector('header,[role="banner"]')
      : document.querySelector('header,[role="banner"]');

    if (pageHeader && visible(pageHeader) && mainEl && visible(mainEl)) {
      const headRect = pageHeader.getBoundingClientRect();
      const mainRect = mainEl.getBoundingClientRect();
      headerHeight = Math.round(headRect.height * 10) / 10;

      const pageH1 = mainEl.querySelector('h1');

      if (pageH1 && visible(pageH1)) {
        h1Top = Math.round((pageH1.getBoundingClientRect().top - mainRect.top) * 10) / 10;
      }

      const lead = pageHeader.querySelector('p,[data-lead],[data-slot="lead"],.lead');
      const hasLead = lead !== null && visible(lead) && (lead.innerText || '').trim().length > 0;
      const inHeaderTabs = pageHeader.querySelector('[role="tablist"]');
      const nextTabs = pageHeader.nextElementSibling
        && pageHeader.nextElementSibling.matches
        && pageHeader.nextElementSibling.matches('[role="tablist"]')
        ? pageHeader.nextElementSibling
        : null;
      const hasTabs = (inHeaderTabs !== null && visible(inHeaderTabs)) || nextTabs !== null;
      headerVariant = (hasLead ? 'lead' : 'title') + (hasTabs ? '+tabs' : '');
    }
  } catch (error) {
    headerHeight = null;
    h1Top = null;
    headerVariant = null;
  }

  if (config.includeMetrics) {
    return JSON.stringify({
      findings,
      mainWidth,
      mainLeft,
      headingLeft,
      topbarWidth,
      pageType: detectedPageType,
      headerHeight,
      h1Top,
      headerVariant,
    });
  }

  return JSON.stringify(findings);
};
