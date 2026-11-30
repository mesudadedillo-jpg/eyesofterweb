// Pantalla de carga del portal (div#pantallaCarga en _Layout.cshtml, estilos en site.css).
//
//  1. Al abrir una página se ve el logo con una barra; cuando todo terminó de cargar
//     (evento "load"), se desvanece.
//  2. Al ir a otra página (clic en un enlace o envío de un formulario) vuelve a aparecer,
//     pero solo si la siguiente página tarda más de 350 ms: así no "parpadea" en cargas rápidas.
//  3. No aparece en descargas (PDF, Excel, QR), enlaces que abren otra pestaña, anclas (#),
//     ni en formularios cuya confirmación se canceló.
//  4. Si el usuario regresa con el botón "Atrás", el navegador puede mostrar la página guardada
//     con la pantalla puesta: "pageshow" la vuelve a quitar.
// Va en un archivo aparte porque la política de seguridad (CSP) no permite JavaScript en la página.
(function () {
    var pantalla = document.getElementById('pantallaCarga');
    if (!pantalla) return;
    var temporizador = null;

    function ocultar() {
        clearTimeout(temporizador);
        pantalla.classList.add('oculta');
    }

    function mostrarEnUnMomento() {
        clearTimeout(temporizador);
        temporizador = setTimeout(function () {
            pantalla.classList.remove('oculta');
            pantalla.classList.add('navegando');
            // Seguro: si la navegación no ocurre (descarga, error de red), se quita sola.
            temporizador = setTimeout(ocultar, 10000);
        }, 350);
    }

    // 1. Carga inicial
    if (document.readyState === 'complete') ocultar();
    else window.addEventListener('load', ocultar);
    // 4. Regreso con "Atrás"
    window.addEventListener('pageshow', function (e) { if (e.persisted) ocultar(); });

    // ¿Este enlace lleva a otra página del portal en la misma pestaña?
    function esNavegacion(a, e) {
        if (!a || !a.href || e.defaultPrevented || e.button !== 0) return false;
        if (e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return false;      // nueva pestaña/ventana
        if (a.target && a.target !== '_self') return false;
        if (a.hasAttribute('download') || a.hasAttribute('data-sin-carga')) return false;
        if (a.getAttribute('data-bs-toggle')) return false;                        // pestañas, menús de Bootstrap
        var url = new URL(a.href, location.href);
        if (url.origin !== location.origin) return false;
        if (url.pathname === location.pathname && url.search === location.search && url.hash) return false; // ancla
        if (/(pdf|excel|png|qr|archivo)$/i.test(url.pathname)) return false;     // descargas
        return true;
    }

    document.addEventListener('click', function (e) {
        var a = e.target.closest && e.target.closest('a');
        if (esNavegacion(a, e)) mostrarEnUnMomento();
    });

    // Se registra al final: si el formulario tiene data-confirmar y la persona dice "Cancelar",
    // site.js ya llamó a preventDefault y aquí no se muestra nada.
    document.addEventListener('submit', function (e) {
        var f = e.target;
        if (e.defaultPrevented || f.hasAttribute('data-sin-carga') || f.target === '_blank') return;
        if (/(pdf|excel|png|qr|archivo)(\?|$)/i.test(f.getAttribute('action') || '')) return;   // descargas
        mostrarEnUnMomento();
    });
})();
