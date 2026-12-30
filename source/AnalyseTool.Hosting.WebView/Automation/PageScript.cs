namespace AnalyseTool.Hosting.WebView.Automation;

/// <summary>The JavaScript <see cref="PageDriver" /> runs in the page: what is on it, and where an element is.</summary>
internal static class PageScript
{
    /// <summary>Runs before the scripts of the page: keeps its errors, so the client that reads the page learns of them.</summary>
    public const string Errors = """
        (function () {
          if (window.__atErrors) return;
          var errors = window.__atErrors = [];
          function add(text) { if (errors.length < 20) errors.push(String(text).slice(0, 500)); }
          window.addEventListener('error', function (e) { add(e.message ? e.message + (e.filename ? ' (' + e.filename.split('/').pop() + ':' + e.lineno + ')' : '') : 'Could not load ' + ((e.target && (e.target.src || e.target.href)) || 'a file')); }, true);
          window.addEventListener('unhandledrejection', function (e) { add('Unhandled: ' + ((e.reason && e.reason.message) || e.reason)); });
          var log = console.error;
          console.error = function () { add(Array.prototype.map.call(arguments, function (a) { return (a && a.message) || a; }).join(' ')); log.apply(console, arguments); };
        })();
        """;

    /// <summary>
    ///     Defines <c>window.__atPage</c> once per document. The numbers of the elements go on from <c>first</c>: a number of a
    ///     document that is gone never means an element of the next one.
    /// </summary>
    public const string Library = """
        (function (first) {
          if (window.__atPage) return;
          var numbers = new WeakMap(), elements = new Map(), next = first;
          var roles = /^(button|link|checkbox|radio|switch|tab|menuitem|menuitemcheckbox|menuitemradio|option|combobox|textbox|searchbox|spinbutton|slider|treeitem)$/;
          var blocks = /^(block|flex|grid|list-item|table|table-row|table-caption|flow-root)$/;
          var textual = /^(text|search|email|url|tel|password|number)$/;

          function clean(text) { return (text || '').replace(/\s+/g, ' ').trim(); }
          function cut(text, length) { return text.length > length ? text.slice(0, length) + '…' : text; }
          function number(el) {
            var n = numbers.get(el);
            if (!n) { n = next++; numbers.set(el, n); elements.set(n, el); }
            return n;
          }
          function visible(el, style) { return style.display !== 'none' && style.visibility !== 'hidden' && (style.display === 'contents' || el.getClientRects().length > 0); }
          function interactive(el, style) {
            var tag = el.tagName;
            if (tag === 'BUTTON' || tag === 'SELECT' || tag === 'TEXTAREA' || tag === 'SUMMARY' || (tag === 'INPUT' && el.type !== 'hidden') || (tag === 'A' && el.hasAttribute('href'))) return true;
            if (roles.test(el.getAttribute('role') || '') || el.onclick || (el.isContentEditable && !(el.parentElement && el.parentElement.isContentEditable))) return true;
            if (tag === 'LABEL' || tag === 'BODY' || tag === 'HTML') return false;
            return style.cursor === 'pointer' && !(el.parentElement && getComputedStyle(el.parentElement).cursor === 'pointer');
          }
          function kind(el) {
            var role = el.getAttribute('role'), tag = el.tagName;
            if (role) return role;
            if (tag === 'A') return 'link';
            if (tag === 'SELECT') return 'select';
            if (tag === 'TEXTAREA' || el.isContentEditable) return 'textbox';
            if (tag === 'INPUT') return textual.test(el.type) ? 'textbox' : /^(submit|reset|image)$/.test(el.type) ? 'button' : el.type;
            return 'button';
          }
          function name(el) {
            var by = (el.getAttribute('aria-labelledby') || '').split(/\s+/).filter(Boolean).map(function (id) { var e = document.getElementById(id); return e ? e.innerText : ''; }).join(' ');
            var label = el.labels && el.labels.length ? Array.prototype.map.call(el.labels, function (l) { var c = l.cloneNode(true); c.querySelectorAll('select,textarea,input').forEach(function (x) { x.remove(); }); return c.textContent; }).join(' ') : '';
            var field = /^(INPUT|SELECT|TEXTAREA)$/.test(el.tagName);
            var image = el.querySelector && el.querySelector('img[alt]');
            return cut(clean(el.getAttribute('aria-label')) || clean(by) || clean(label) || (field ? '' : clean(el.innerText)) || (/^(button|submit|reset)$/.test(el.type) && field ? clean(el.value) : '')
              || clean(el.title) || clean(el.placeholder) || clean(image && image.alt) || clean(el.name) || clean(el.id), 100);
          }
          function describe(el) {
            var text = '[' + number(el) + '] ' + kind(el) + ' "' + name(el) + '"';
            if (el.tagName === 'SELECT') {
              var options = Array.prototype.map.call(el.options, function (o) { return clean(o.text); });
              text += ' = "' + Array.prototype.map.call(el.selectedOptions, function (o) { return clean(o.text); }).join(', ') + '" options: ' + options.slice(0, 30).join(' | ') + (options.length > 30 ? ' | … ' + (options.length - 30) + ' more' : '');
            } else if (el.type === 'checkbox' || el.type === 'radio') {
              text += el.checked ? ' checked' : ' unchecked';
            } else if ((el.tagName === 'INPUT' && !/^(button|submit|reset|image|file)$/.test(el.type)) || el.tagName === 'TEXTAREA') {
              text += ' = "' + (el.type === 'password' ? (el.value ? '•••' : '') : cut(el.value, 200)) + '"';
            } else if (el.isContentEditable) {
              text += ' = "' + cut(clean(el.innerText), 200) + '"';
            }
            var checked = el.getAttribute('aria-checked'), selected = el.getAttribute('aria-selected'), expanded = el.getAttribute('aria-expanded');
            if (checked) text += checked === 'true' ? ' checked' : ' unchecked';
            if (selected === 'true') text += ' selected';
            if (expanded) text += expanded === 'true' ? ' open' : ' closed';
            if (off(el)) text += ' disabled';
            else if (el.readOnly) text += ' read-only';
            return text;
          }
          function off(el) { return (el.matches && el.matches(':disabled')) || el.getAttribute('aria-disabled') === 'true'; }

          function read(max) {
            var lines = [], line = '', size = 0, truncated = false;
            function flush() {
              var text = clean(line).replace(/^(\| )+/, '');
              line = '';
              if (text && text !== '|') push(text);
            }
            function push(text) {
              if (size + text.length > max) { truncated = true; return; }
              size += text.length + 1;
              lines.push(text);
            }
            function walk(node) {
              if (truncated) return;
              if (node.nodeType === 3) { line += node.nodeValue; return; }
              if (node.nodeType !== 1 || /^(SCRIPT|STYLE|TEMPLATE|NOSCRIPT|HEAD|OPTION)$/.test(node.tagName)) return;
              if (node.tagName === 'BR') { flush(); return; }
              var style = getComputedStyle(node);
              if (!visible(node, style)) return;
              if (interactive(node, style)) {
                flush();
                push(describe(node));
                // A row or a card one can click, with buttons of its own
                Array.prototype.forEach.call(node.querySelectorAll('*'), function (child) {
                  if (/^(BUTTON|INPUT|SELECT|TEXTAREA|A)$/.test(child.tagName)) { var s = getComputedStyle(child); if (visible(child, s) && interactive(child, s)) push(describe(child)); }
                });
                return;
              }
              if (/^H[1-6]$/.test(node.tagName)) { flush(); line = '#'.repeat(+node.tagName[1]) + ' '; children(node); flush(); return; }
              if (node.tagName === 'TD' || node.tagName === 'TH') { line += ' | '; children(node); return; }
              if (node.tagName === 'CANVAS' || node.tagName === 'IFRAME') { flush(); push('(' + node.tagName.toLowerCase() + ': only a picture shows it)'); return; }
              if (node.tagName === 'IMG') { line += node.alt ? ' (image: ' + node.alt + ') ' : ''; return; }
              var block = blocks.test(style.display);
              if (block) flush();
              children(node);
              if (block) flush();
            }
            function children(node) {
              if (node.tagName === 'SLOT') { node.assignedNodes().forEach(walk); return; }
              Array.prototype.forEach.call((node.shadowRoot || node).childNodes, walk);
            }
            if (document.body) walk(document.body);
            flush();
            return { title: document.title, content: lines.join('\n'), truncated: truncated, errors: (window.__atErrors || []).slice(), next: next };
          }

          function get(n) {
            var el = elements.get(n);
            return el && el.isConnected ? el : null;
          }
          function gone(n) { return { error: 'There is no element ' + n + ' on the page now. Read the page again: its numbers may have changed.' }; }

          function locate(n) {
            var el = get(n);
            if (!el) return gone(n);
            if (off(el)) return { error: 'The element ' + n + ' is disabled.' };
            if (el.tagName === 'SELECT') return { error: 'The element ' + n + ' is a list of the browser: use the action choose with the text of an option.' };
            if (el.type === 'file') return { error: 'The element ' + n + ' asks for a file of the user: only the user can choose one.' };
            var target = el;
            // A styled checkbox or radio is often hidden under its label
            if ((el.type === 'checkbox' || el.type === 'radio') && el.labels && el.labels.length && !on(el)) target = el.labels[0];
            target.scrollIntoView({ block: 'center', inline: 'center', behavior: 'instant' });
            var point = on(target);
            if (point.x === undefined) return point.covered ? { error: 'The element ' + n + ' is covered by "' + cut(clean(point.covered.innerText) || point.covered.tagName.toLowerCase(), 80) + '": close or finish that first.' } : { error: 'The element ' + n + ' is not visible.' };
            return point;
          }
          function on(el) {
            var rect = Array.prototype.find.call(el.getClientRects(), function (r) { return r.width > 0 && r.height > 0; });
            if (!rect) return {};
            var x = rect.left + rect.width / 2, y = rect.top + rect.height / 2;
            var hit = el.getRootNode().elementFromPoint ? el.getRootNode().elementFromPoint(x, y) : document.elementFromPoint(x, y);
            if (!hit) return {};
            return hit === el || el.contains(hit) || (hit.closest && hit.closest('label') && hit.closest('label').contains(el)) || (hit.shadowRoot && hit.contains(el)) ? { x: x, y: y } : { covered: hit };
          }

          function set(el, value) {
            var type = el.tagName === 'SELECT' ? HTMLSelectElement : el.tagName === 'TEXTAREA' ? HTMLTextAreaElement : HTMLInputElement;
            // The setter of the browser, not the one a framework put over it: only then the framework sees a change
            Object.getOwnPropertyDescriptor(type.prototype, 'value').set.call(el, value);
            changed(el);
          }
          function changed(el) {
            el.dispatchEvent(new Event('input', { bubbles: true }));
            el.dispatchEvent(new Event('change', { bubbles: true }));
          }

          function focus(n, typing, text) {
            var el = get(n);
            if (!el) return gone(n);
            if (off(el)) return { error: 'The element ' + n + ' is disabled.' };
            el.scrollIntoView({ block: 'center', inline: 'center', behavior: 'instant' });
            el.focus();
            if (!typing) return {};
            if (el.readOnly) return { error: 'The element ' + n + ' is read-only.' };
            if (el.tagName === 'TEXTAREA' || (el.tagName === 'INPUT' && textual.test(el.type))) { el.select(); return {}; }
            if (el.isContentEditable) { getSelection().selectAllChildren(el); return {}; }
            if (el.tagName === 'INPUT' && /^(date|time|datetime-local|month|week|color|range)$/.test(el.type)) {
              set(el, text);
              return el.value === text ? { done: true } : { error: 'A field of the type ' + el.type + ' does not take "' + text + '"; it is "' + el.value + '" now.' };
            }
            return { error: 'The element ' + n + ' takes no text: it is a ' + kind(el) + '.' };
          }

          function choose(n, text) {
            var el = get(n);
            if (!el) return gone(n);
            if (el.tagName !== 'SELECT') return { error: 'The element ' + n + ' is no list of the browser: click it, read the page and click the option.' };
            if (off(el)) return { error: 'The element ' + n + ' is disabled.' };
            var wanted = clean(text), options = Array.prototype.slice.call(el.options);
            var option = options.find(function (o) { return clean(o.text) === wanted; }) || options.find(function (o) { return o.value === text; });
            if (!option || option.disabled) return { error: 'The list ' + n + ' has no option "' + wanted + '" to choose. It has: ' + options.filter(function (o) { return !o.disabled; }).slice(0, 30).map(function (o) { return clean(o.text); }).join(' | ') };
            el.focus();
            if (el.multiple) { option.selected = !option.selected; changed(el); }
            else { Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype, 'selectedIndex').set.call(el, option.index); changed(el); }
            return {};
          }

          // The pointer of the AI client, for the user who watches: a layer over the page that no click hits and read never sees
          var layer, parts, at = { x: innerWidth / 2, y: innerHeight + 40 }, resting;
          function draw() {
            if (!layer) {
              layer = document.createElement('div');
              layer.setAttribute('popover', 'manual');
              layer.setAttribute('aria-hidden', 'true');
              layer.style.cssText = 'all:initial;position:fixed;inset:0;width:100vw;height:100vh;margin:0;border:0;padding:0;background:none;overflow:hidden;pointer-events:none;z-index:2147483647';
              var root = layer.attachShadow({ mode: 'closed' });
              root.innerHTML = '<style>'
                + '.glow{position:absolute;inset:0;opacity:0;transition:opacity .35s;box-shadow:inset 0 0 0 2px #7c5cff,inset 0 0 38px 4px rgba(76,141,255,.55);animation:breathe 2.2s ease-in-out infinite}'
                + '@keyframes breathe{50%{box-shadow:inset 0 0 0 2px #4c8dff,inset 0 0 60px 10px rgba(124,92,255,.6)}}'
                + '.ring{position:absolute;opacity:0;border-radius:9px;box-shadow:0 0 0 2px #7c5cff,0 0 20px 4px rgba(124,92,255,.5);transition:opacity .25s}'
                + '.wave{position:absolute;width:56px;height:56px;margin:-28px 0 0 -28px;border-radius:50%;border:3px solid #7c5cff;background:rgba(124,92,255,.25);box-sizing:border-box;opacity:0}'
                + '.pointer{position:absolute;left:0;top:0;filter:drop-shadow(0 3px 6px rgba(0,0,0,.4))}'
                + '.tag{position:absolute;left:19px;top:21px;padding:2px 9px 3px;border-radius:11px;background:linear-gradient(90deg,#7c5cff,#4c8dff);color:#fff;font:600 12px "Segoe UI",sans-serif}'
                + '</style><div class="glow"></div><div class="ring"></div><div class="wave"></div>'
                + '<div class="pointer"><svg width="26" height="28" viewBox="0 0 26 28"><path d="M3 2l19 11-8.3 1.9L9.4 23z" fill="#7c5cff" stroke="#fff" stroke-width="2" stroke-linejoin="round"/></svg><span class="tag">AI</span></div>';
              parts = { glow: root.querySelector('.glow'), ring: root.querySelector('.ring'), wave: root.querySelector('.wave'), pointer: root.querySelector('.pointer') };
              parts.pointer.style.transform = place(at);
            }
            if (!layer.isConnected) document.documentElement.append(layer);
            // The top layer, above a dialog the page opened since: hidden and shown again it comes last
            if (layer.showPopover) { if (layer.matches(':popover-open')) layer.hidePopover(); layer.showPopover(); }
          }
          function place(p) { return 'translate(' + (p.x - 3) + 'px,' + (p.y - 2) + 'px)'; }

          // Moves the pointer to an element; how long that takes, for the caller to wait
          function aim(n) {
            var el = get(n);
            if (!el) return { ms: 0 };
            if ((el.type === 'checkbox' || el.type === 'radio') && el.labels && el.labels.length && on(el).x === undefined) el = el.labels[0];
            el.scrollIntoView({ block: 'center', inline: 'center', behavior: 'instant' });
            var r = el.getBoundingClientRect(), to = { x: r.left + r.width / 2, y: r.top + r.height / 2 };
            var ms = matchMedia('(prefers-reduced-motion: reduce)').matches ? 0 : Math.round(Math.min(850, 300 + Math.hypot(to.x - at.x, to.y - at.y) * .7));
            draw();
            clearTimeout(resting);
            parts.glow.style.opacity = 1;
            parts.ring.style.cssText = 'left:' + (r.left - 4) + 'px;top:' + (r.top - 4) + 'px;width:' + (r.width + 8) + 'px;height:' + (r.height + 8) + 'px;opacity:1';
            parts.pointer.animate([{ transform: place(at) }, { transform: place(to) }], { duration: ms, easing: 'cubic-bezier(.35,.05,.15,1)' });
            parts.pointer.style.transform = place(to);
            at = to;
            return { ms: ms };
          }
          function wave() {
            draw();
            parts.wave.style.left = at.x + 'px';
            parts.wave.style.top = at.y + 'px';
            parts.wave.animate([{ transform: 'scale(.2)', opacity: 1 }, { transform: 'scale(1.5)', opacity: 0 }], { duration: 550, easing: 'ease-out' });
            return {};
          }
          function rest() {
            if (!parts) return {};
            clearTimeout(resting);
            parts.ring.style.opacity = 0;
            resting = setTimeout(function () { parts.glow.style.opacity = 0; }, 1500);
            return {};
          }
          function clear() { if (layer) layer.remove(); return {}; }

          window.__atPage = { read: read, locate: locate, focus: focus, choose: choose, aim: aim, wave: wave, rest: rest, clear: clear };
        })
        """;
}
