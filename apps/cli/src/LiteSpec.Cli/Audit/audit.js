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

  return JSON.stringify(findings);
};
