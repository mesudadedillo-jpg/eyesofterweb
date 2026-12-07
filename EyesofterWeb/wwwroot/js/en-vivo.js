// Actualización en vivo de las páginas de consulta del portal (listas, paneles y expedientes).
//
// Problema: la web solo mostraba los cambios hechos en la app móvil o en el escritorio cuando
// alguien recargaba la página. Ahora, las páginas marcadas con data-en-vivo (el <main> del
// layout, cuando la vista pone ViewData["EnVivo"] = true) se vuelven a pedir al servidor cada
// pocos segundos y, si algo cambió, se reemplaza su contenido sin recargar toda la página.
//
// Para no estorbar a quien está trabajando, NO se actualiza si:
//   - la pestaña no está a la vista;
//   - el cursor está en un campo de texto, lista o casilla dentro de la página;
//   - algún campo tiene un valor escrito que todavía no se envía (formulario "sucio");
//   - hay una ventana modal o un menú desplegable abierto, o texto seleccionado.
// Y deja de consultar tras 10 minutos sin actividad, para que el cierre de sesión por
// inactividad siga funcionando igual (cada consulta renueva la sesión en el servidor).
//
// Es un archivo propio (no código en línea) para cumplir la CSP script-src 'self'.
(function () {
    'use strict';

    var INTERVALO_MS = 8000;              // cada cuánto se revisa
    var INACTIVIDAD_MAX_MS = 10 * 60000;  // sin actividad del usuario por más de esto, se pausa

    var contenedor = document.querySelector('[data-en-vivo]');
    if (!contenedor || !window.fetch || !window.DOMParser) return;

    var ultimaActividad = Date.now();
    ['mousemove', 'keydown', 'click', 'scroll', 'touchstart'].forEach(function (evento) {
        document.addEventListener(evento, function () { ultimaActividad = Date.now(); }, { passive: true });
    });

    // El token antifalsificación cambia en cada respuesta: se ignora al comparar.
    function normalizar(html) {
        return html
            .replace(/name="__RequestVerificationToken"[^>]*value="[^"]*"/g, '')
            .replace(/value="[^"]*"([^>]*name="__RequestVerificationToken")/g, '$1')
            .replace(/\s+/g, ' ')
            .trim();
    }

    function campoSucio(campo) {
        if (campo.type === 'hidden' || campo.type === 'submit' || campo.type === 'button') return false;
        if (campo.type === 'checkbox' || campo.type === 'radio') return campo.checked !== campo.defaultChecked;
        if (campo.tagName === 'SELECT') {
            return Array.prototype.some.call(campo.options, function (o) { return o.selected !== o.defaultSelected; });
        }
        return campo.value !== campo.defaultValue;
    }

    function usuarioOcupado() {
        var activo = document.activeElement;
        if (activo && contenedor.contains(activo) && /^(INPUT|TEXTAREA|SELECT)$/.test(activo.tagName)) return true;
        if (Array.prototype.some.call(contenedor.querySelectorAll('input, textarea, select'), campoSucio)) return true;
        if (document.querySelector('.modal.show, .dropdown-menu.show, .offcanvas.show')) return true;
        var seleccion = window.getSelection && window.getSelection();
        if (seleccion && !seleccion.isCollapsed && contenedor.contains(seleccion.anchorNode)) return true;
        return false;
    }

    // Punto de comparación: la página tal como la manda el servidor. No se toma del DOM porque
    // animaciones.js le agrega clases al cargar y siempre parecería "distinta". La primera
    // consulta (al segundo de abrir la página) solo guarda esa referencia.
    var actual = null;
    var consultando = false;

    function revisar() {
        if (consultando || document.visibilityState !== 'visible') return;
        if (Date.now() - ultimaActividad > INACTIVIDAD_MAX_MS) return;
        if (usuarioOcupado()) return;
        consultando = true;
        fetch(window.location.href, {
            credentials: 'same-origin',
            cache: 'no-store',
            headers: { 'X-En-Vivo': '1' }
        }).then(function (r) {
            // Si la sesión venció, el servidor manda al inicio de sesión: no se toca la página.
            if (!r.ok || r.redirected) throw new Error('sin cambios');
            return r.text();
        }).then(function (texto) {
            var doc = new DOMParser().parseFromString(texto, 'text/html');
            var nuevo = doc.querySelector('[data-en-vivo]');
            if (!nuevo) return;
            var normal = normalizar(nuevo.innerHTML);
            if (actual === null) { actual = normal; return; }        // primera vuelta: solo la referencia
            if (normal === actual || usuarioOcupado()) return;   // nada nuevo, o el usuario empezó a escribir
            var scroll = window.scrollY;
            // Conservar lo que el usuario abrió o plegó (paneles .collapse, <details>, pestañas).
            var abiertos = {};
            contenedor.querySelectorAll('.collapse[id], details[id], .tab-pane[id]').forEach(function (el) {
                abiertos[el.id] = el.tagName === 'DETAILS' ? el.open : el.classList.contains('show');
            });
            contenedor.innerHTML = nuevo.innerHTML;
            Object.keys(abiertos).forEach(function (id) {
                var el = document.getElementById(id);
                if (!el || !contenedor.contains(el)) return;
                if (el.tagName === 'DETAILS') { el.open = abiertos[id]; return; }
                el.classList.toggle('show', abiertos[id]);
                if (el.classList.contains('tab-pane')) el.classList.toggle('active', abiertos[id]);
                document.querySelectorAll('[data-bs-target="#' + id + '"], [href="#' + id + '"]').forEach(function (b) {
                    b.classList.toggle('collapsed', !abiertos[id]);
                    if (b.getAttribute('data-bs-toggle') === 'tab') b.classList.toggle('active', abiertos[id]);
                    b.setAttribute('aria-expanded', abiertos[id] ? 'true' : 'false');
                });
            });
            actual = normal;
            window.scrollTo(0, scroll);
            // Otras partes del portal pueden reaccionar (por ejemplo, volver a armar algo).
            document.dispatchEvent(new CustomEvent('en-vivo:actualizado'));
        }).catch(function () { /* sin red o sin sesión: se intenta en la siguiente vuelta */ })
          .then(function () { consultando = false; });
    }

    setTimeout(revisar, 1000);   // referencia inicial
    setInterval(revisar, INTERVALO_MS);
    // Al volver a la pestaña, revisar de inmediato.
    document.addEventListener('visibilitychange', function () {
        if (document.visibilityState === 'visible') revisar();
    });
})();
