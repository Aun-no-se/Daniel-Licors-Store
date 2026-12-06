/* ==========================================================================
   offers-stories.js — "Estados" de ofertas (combos y promociones) del index.

   Blazor pinta la fila de círculos (.os-ring) y manda las ofertas con init().
   Este archivo construye el visor a pantalla completa y maneja todo lo táctil
   sin viajes al servidor:
     · tocar a la derecha = siguiente · a la izquierda = anterior
     · mantener el dedo = pausa · deslizar arriba = ver detalle · abajo = cerrar
     · barras de progreso, cuenta regresiva real y precio que sube contando
   Recuerda en el teléfono qué ofertas ya se vieron (aro gris) en localStorage.
   Solo el visor abierto captura el dedo; la fila de círculos se desplaza normal.
   ========================================================================== */
(function () {
    'use strict';

    if (window.offersStories) return;

    var SLIDE_MS = 7000;
    var HOLD_MS = 220;
    var KEY = 'dls_seen_offers_v1';

    var offers = [];
    var ref = null;
    var vw = null;
    var ph = null;
    var cur = 0;
    var seen = {};
    var tick = null;
    var raf = 0;
    var sw = null;
    var busy = false;
    var wired = false;
    var savedHtml = '';
    var savedBody = '';

    function esc(s) {
        return String(s == null ? '' : s).replace(/[&<>"']/g, function (c) {
            return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
        });
    }

    function money(n) { return 'RD$' + Math.round(n).toLocaleString('es-DO'); }
    function cssUrl(u) { return 'url("' + String(u).replace(/"/g, '%22') + '")'; }
    function sig(o) { return o.key + '|' + (o.price != null ? o.price : (o.big || '')); }

    function loadSeen() { try { seen = JSON.parse(localStorage.getItem(KEY) || '{}') || {}; } catch (e) { seen = {}; } }
    function saveSeen() { try { localStorage.setItem(KEY, JSON.stringify(seen)); } catch (e) { } }

    // Aro dorado/rojo girando = nueva · aro gris = ya vista · la primera nueva late
    function markRings() {
        var rings = document.querySelectorAll('.os-ring');
        var live = {};
        var pulsed = false;
        offers.forEach(function (o) { live[sig(o)] = true; });
        Object.keys(seen).forEach(function (k) { if (!live[k]) delete seen[k]; });

        rings.forEach(function (r) {
            var o = offers[+r.getAttribute('data-os-i')];
            var isSeen = !!(o && seen[sig(o)]);
            r.classList.toggle('os-seen', isSeen);
            var isPulse = !isSeen && !pulsed;
            r.classList.toggle('os-pulse', isPulse);
            if (isPulse) pulsed = true;
        });
    }

    function build() {
        if (vw) return;
        vw = document.createElement('div');
        vw.className = 'os-viewer';
        vw.hidden = true;
        vw.setAttribute('role', 'dialog');
        vw.setAttribute('aria-modal', 'true');
        vw.setAttribute('aria-label', 'Ofertas de hoy');
        vw.innerHTML = '<div class="os-phone"></div>';
        document.body.appendChild(vw);
        ph = vw.firstChild;

        ph.addEventListener('pointerdown', onDown);
        ph.addEventListener('pointerup', onUp);
        ph.addEventListener('pointercancel', onCancel);
        document.addEventListener('keydown', function (e) {
            if (!vw || vw.hidden) return;
            if (e.key === 'Escape') close();
            else if (e.key === 'ArrowRight') show(cur + 1);
            else if (e.key === 'ArrowLeft') show(cur - 1);
        });
        // Si se cambia de pestaña, la historia se pausa para no perderse la oferta
        document.addEventListener('visibilitychange', function () {
            if (!vw || vw.hidden) return;
            ph.classList.toggle('os-hold', document.hidden);
        });
    }

    function lock(on) {
        if (on) {
            savedHtml = document.documentElement.style.overflow;
            savedBody = document.body.style.overflow;
            document.documentElement.style.overflow = 'hidden';
            document.body.style.overflow = 'hidden';
        } else {
            document.documentElement.style.overflow = savedHtml;
            document.body.style.overflow = savedBody;
        }
    }

    function open(i) {
        if (!offers.length) return;
        build();
        vw.hidden = false;
        lock(true);
        show(i);
    }

    function close() {
        if (!vw || vw.hidden) return;
        vw.hidden = true;
        clearInterval(tick);
        cancelAnimationFrame(raf);
        lock(false);
        markRings();
    }

    function dust() {
        var h = '';
        for (var k = 0; k < 14; k++) {
            var s = 3 + Math.random() * 5;
            h += '<s style="left:' + (Math.random() * 100) + '%;width:' + s + 'px;height:' + s +
                'px;animation-duration:' + (5 + Math.random() * 6) + 's;animation-delay:' + (-Math.random() * 8) +
                's;--x:' + ((Math.random() - 0.5) * 60) + 'px"></s>';
        }
        return h;
    }

    function show(i) {
        if (i < 0) i = 0;
        if (i >= offers.length) { close(); return; }
        cur = i;
        var o = offers[i];

        seen[sig(o)] = true;
        saveSeen();

        clearInterval(tick);
        cancelAnimationFrame(raf);
        ph.classList.remove('os-hold');

        var isCombo = o.kind === 'combo';
        var main = o.big
            ? '<div class="os-big os-big-text">' + esc(o.big) + '</div>'
            : '<div class="os-big" id="os-cnt">' + money(0) + '</div>';
        var sub = '';
        if (o.big && o.price != null) {
            sub = '<div class="os-sub"><b>' + money(o.price) + '</b>' + (o.oldPrice ? ' <s>' + money(o.oldPrice) + '</s>' : '') + '</div>';
        }
        var old = (!o.big && o.oldPrice) ? '<div class="os-old">' + money(o.oldPrice) + '</div>' : '';
        var stamp = o.save > 0 ? '<div class="os-stamp">AHORRAS<br>' + money(o.save) + '</div>' : '';

        var bars = '';
        for (var j = 0; j < offers.length; j++) {
            bars += '<b class="' + (j < i ? 'd' : j === i ? 'on' : '') + '"><i></i></b>';
        }

        ph.innerHTML =
            '<div class="os-bg" style="background-image:' + cssUrl(o.imageUrl) + '"></div>' +
            '<img class="os-main" src="' + esc(o.imageUrl) + '" alt="' + esc(o.title) + '" draggable="false">' +
            '<div class="os-shade"></div><div class="os-dust">' + dust() + '</div>' +
            '<div class="os-bars">' + bars + '</div>' +
            '<div class="os-hd"><div class="os-mini" style="background-image:' + cssUrl(o.imageUrl) + '"></div>' +
            '<div>Daniel Liquor<small>' + (isCombo ? 'Combo del día' : 'Promoción especial') + '</small></div>' +
            '<button type="button" class="os-x" aria-label="Cerrar">✕</button></div>' +
            '<div class="os-info">' +
            '<span class="os-chip" style="--n:0">' + (isCombo ? '🔥 COMBO' : '🏷️ PROMO') + '</span>' +
            '<h2 style="--n:1">' + esc(o.title) + '</h2>' +
            '<div class="os-pr" style="--n:2">' + main + old + stamp + '</div>' +
            (sub ? '<div style="--n:2">' + sub + '</div>' : '') +
            '<div class="os-its" style="--n:3">' + (o.items || []).map(function (x) { return '<span>' + esc(x) + '</span>'; }).join('') + '</div>' +
            '<div class="os-meta" style="--n:4"><span class="os-cd" id="os-cd"></span>' +
            (o.left ? '<span class="os-low">Quedan ' + o.left + '</span>' : '') + '</div>' +
            '<div class="os-acts" style="--n:5">' +
            '<button type="button" class="os-buy">Agregar al carrito</button>' +
            '<button type="button" class="os-det"><b>⌃</b> Desliza o toca para ver el detalle</button></div></div>';

        // Foto vertical (afiche): se muestra alta; horizontal: como banda de cine
        var im = ph.querySelector('.os-main');
        var fit = function () { if (im.naturalHeight > im.naturalWidth) im.classList.add('os-portrait'); };
        if (im.complete) fit(); else im.onload = fit;

        ph.querySelector('.os-bars .on i').addEventListener('animationend', function () { show(cur + 1); });
        ph.querySelector('.os-x').onclick = close;
        ph.querySelector('.os-buy').onclick = function () { add(this); };
        ph.querySelector('.os-det').onclick = detail;

        // Cuenta regresiva real hacia la fecha fin de la oferta
        var cd = ph.querySelector('#os-cd');
        if (o.endsAtMs) {
            var t = function () {
                var r = Math.max(0, o.endsAtMs - Date.now());
                var d = Math.floor(r / 864e5), h = Math.floor(r / 36e5) % 24;
                var m = Math.floor(r / 6e4) % 60, s = Math.floor(r / 1e3) % 60;
                cd.textContent = '⏳ Termina en ' + (d ? d + 'd ' : '') + h + 'h ' + ('0' + m).slice(-2) + 'm ' + ('0' + s).slice(-2) + 's';
            };
            t();
            tick = setInterval(t, 1000);
        }

        // Precio que sube contando (solo combos y promos con precio principal)
        var cnt = ph.querySelector('#os-cnt');
        if (cnt && o.price != null) {
            var t0 = performance.now() + 450;
            var f = function (n) {
                var p = Math.min(1, Math.max(0, (n - t0) / 1100));
                cnt.textContent = money(o.price * (1 - Math.pow(1 - p, 3)));
                if (p < 1) raf = requestAnimationFrame(f);
            };
            raf = requestAnimationFrame(f);
        }

        // Precarga la siguiente imagen para que el cambio sea instantáneo
        if (offers[i + 1]) { var pre = new Image(); pre.src = offers[i + 1].imageUrl; }
    }

    // ── Acciones ─────────────────────────────────────────────────────────
    function toast(msg, status) {
        var old = ph.querySelector('.os-toast');
        if (old) old.remove();
        var t = document.createElement('div');
        t.className = 'os-toast os-toast-' + (status || 'ok');
        t.textContent = (status === 'ok' ? '🛒 ' : '') + msg;
        ph.appendChild(t);
        setTimeout(function () { if (t.parentNode) t.remove(); }, 2600);
    }

    function add(btn) {
        if (busy || !ref) return;
        busy = true;
        btn.disabled = true;
        ph.classList.add('os-hold'); // la historia espera mientras se agrega
        ref.invokeMethodAsync('AddToCart', cur).then(function (r) {
            if (r.status === 'login') { close(); return; }
            toast(r.message, r.status);
            if (r.status === 'ok') {
                btn.textContent = '✓ Agregado';
                btn.classList.add('os-done');
            }
        }).catch(function () {
            toast('No se pudo agregar. Intenta de nuevo', 'error');
        }).then(function () {
            busy = false;
            btn.disabled = false;
            setTimeout(function () { if (ph) ph.classList.remove('os-hold'); }, 1500);
        });
    }

    function detail() {
        var i = cur;
        close();
        if (ref) ref.invokeMethodAsync('OpenDetail', i);
    }

    // ── Gestos ───────────────────────────────────────────────────────────
    function onDown(e) {
        if (e.target.closest('button')) return;
        sw = { x: e.clientX, y: e.clientY, held: false };
        sw.timer = setTimeout(function () { sw.held = true; ph.classList.add('os-hold'); }, HOLD_MS);
    }

    function onUp(e) {
        if (!sw) return;
        clearTimeout(sw.timer);
        ph.classList.remove('os-hold');
        var s = sw;
        sw = null;
        var dx = e.clientX - s.x, dy = e.clientY - s.y;
        var vert = Math.abs(dy) > Math.abs(dx);

        if (dy < -70 && vert) { detail(); return; }
        if (dy > 100 && vert) { close(); return; }
        if (s.held) return;

        var box = ph.getBoundingClientRect();
        show(e.clientX - box.left < box.width * 0.33 ? cur - 1 : cur + 1);
    }

    function onCancel() {
        if (sw) { clearTimeout(sw.timer); sw = null; }
        ph.classList.remove('os-hold');
    }

    // ── API para Blazor ──────────────────────────────────────────────────
    window.offersStories = {
        init: function (dotNetRef, data) {
            ref = dotNetRef;
            offers = data || [];
            loadSeen();
            build();
            markRings();

            if (!wired) {
                wired = true;
                // Delegación: sirve aunque Blazor vuelva a pintar la fila
                document.addEventListener('click', function (e) {
                    var r = e.target.closest && e.target.closest('.os-ring');
                    if (r) open(+r.getAttribute('data-os-i'));
                });
            }
        },
        dispose: function () {
            close();
            ref = null;
        }
    };
})();
