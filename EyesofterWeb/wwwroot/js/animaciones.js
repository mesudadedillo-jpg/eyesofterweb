// ==========================================================================
// EYESOFTER Suite — Animaciones del portal
//
// Se carga desde _Layout.cshtml después de bootstrap.bundle.min.js y site.js.
// La CSP del portal (Seguridad/CabecerasSeguridad.cs) solo permite scripts propios:
// por eso todo vive aquí, sin <script> en línea ni atributos onclick.
//
// Qué hace:
//   1. Entrada escalonada al hacer scroll (.revelar + IntersectionObserver).
//   2. Contadores que suben de 0 al valor real (.contador[data-valor]).
//   3. Sección plegable que recuerda si el usuario la cerró (localStorage).
//   4. Carrusel de la presentación: autoplay, botón de pausa y pausa con el foco.
//
// Regla general: si el usuario pidió "reducir movimiento" en su sistema,
// no se anima nada y todo queda con su valor final desde el principio.
// ==========================================================================
(function () {
    'use strict';

    // ¿El usuario pidió menos movimiento? (Ajuste del sistema operativo o del navegador)
    var movimientoReducido = window.matchMedia &&
        window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    // IntersectionObserver avisa cuando un elemento entra en la pantalla.
    // Si el navegador no lo tiene (muy viejo), simplemente no animamos al hacer scroll.
    var hayObservador = 'IntersectionObserver' in window;


    // ----------------------------------------------------------------------
    // 1. ENTRADA ESCALONADA AL HACER SCROLL
    // Las secciones .revelar que ya están en pantalla al cargar se animan solas
    // con CSS. A las que están más abajo les ponemos .en-espera (ocultas) y se
    // la quitamos cuando el usuario llega a ellas: así la animación ocurre a la vista.
    // ----------------------------------------------------------------------
    function prepararEntradas() {
        if (movimientoReducido || !hayObservador) return;

        var observador = new IntersectionObserver(function (entradas) {
            entradas.forEach(function (entrada) {
                if (!entrada.isIntersecting) return;
                entrada.target.classList.remove('en-espera');
                observador.unobserve(entrada.target);
            });
        }, { rootMargin: '0px 0px -10% 0px', threshold: 0.05 });

        var altoPantalla = window.innerHeight || document.documentElement.clientHeight;

        document.querySelectorAll('.revelar').forEach(function (el) {
            // Solo las que empiezan por debajo del borde inferior de la pantalla
            if (el.getBoundingClientRect().top > altoPantalla) {
                el.classList.add('en-espera');
                observador.observe(el);
            }
        });
    }


    // ----------------------------------------------------------------------
    // 2. CONTADORES ANIMADOS
    // <span class="contador" data-valor="45.5">45.5</span>
    // El HTML ya trae el valor final (por si no hay JavaScript). Aquí lo ponemos
    // en 0 y lo subimos con requestAnimationFrame cuando el número se ve en pantalla.
    // ----------------------------------------------------------------------
    function cuantosDecimales(texto) {
        var punto = texto.indexOf('.');
        return punto === -1 ? 0 : Math.min(texto.length - punto - 1, 2);
    }

    function animarContador(el) {
        var textoFinal = el.textContent;                 // lo que imprimió el servidor
        var valor = parseFloat(el.dataset.valor);
        var decimales = cuantosDecimales(el.dataset.valor);
        var duracion = 1200;                             // milisegundos
        var inicio = null;

        function paso(tiempo) {
            if (inicio === null) inicio = tiempo;
            var avance = Math.min((tiempo - inicio) / duracion, 1);
            // Curva "ease-out cúbica": sube rápido y frena al llegar
            var suavizado = 1 - Math.pow(1 - avance, 3);
            el.textContent = (valor * suavizado).toFixed(decimales);
            if (avance < 1) {
                window.requestAnimationFrame(paso);
            } else {
                el.textContent = textoFinal;             // terminamos con el texto exacto del servidor
            }
        }

        window.requestAnimationFrame(paso);
    }

    function prepararContadores() {
        if (movimientoReducido) return;                  // se queda el valor final

        var contadores = Array.prototype.filter.call(
            document.querySelectorAll('.contador[data-valor]'),
            function (el) {
                // Si data-valor no es un número (por ejemplo "—"), no se anima
                return !isNaN(parseFloat(el.dataset.valor)) && parseFloat(el.dataset.valor) !== 0;
            });

        if (!contadores.length) return;

        if (!hayObservador) {
            contadores.forEach(animarContador);
            return;
        }

        var observador = new IntersectionObserver(function (entradas) {
            entradas.forEach(function (entrada) {
                if (!entrada.isIntersecting) return;
                observador.unobserve(entrada.target);
                animarContador(entrada.target);
            });
        }, { threshold: 0.4 });

        contadores.forEach(function (el) {
            // El cero inicial evita que se vea el número final y luego "salte" a 0
            el.textContent = (0).toFixed(cuantosDecimales(el.dataset.valor));
            observador.observe(el);
        });
    }


    // ----------------------------------------------------------------------
    // 3. SECCIÓN PLEGABLE QUE SE RECUERDA
    // <div class="collapse show" data-recordar-plegable="clave">
    // Guarda "cerrada" o "abierta" en localStorage. localStorage puede fallar
    // (modo privado, almacenamiento lleno o bloqueado): por eso va en try/catch
    // y, si falla, la sección simplemente se queda abierta.
    // ----------------------------------------------------------------------
    function leerPreferencia(clave) {
        try {
            return window.localStorage.getItem(clave);
        } catch (e) {
            return null;
        }
    }

    function guardarPreferencia(clave, valor) {
        try {
            window.localStorage.setItem(clave, valor);
        } catch (e) {
            // Sin almacenamiento: no pasa nada, solo no se recuerda.
        }
    }

    function prepararPlegables() {
        document.querySelectorAll('[data-recordar-plegable]').forEach(function (panel) {
            var clave = panel.dataset.recordarPlegable;
            var botones = document.querySelectorAll('[data-bs-target="#' + panel.id + '"]');

            // Si la última vez la cerró, la dejamos cerrada (sin animación)
            if (leerPreferencia(clave) === 'cerrada') {
                panel.classList.remove('show');
                botones.forEach(function (b) {
                    b.setAttribute('aria-expanded', 'false');
                    b.classList.add('collapsed');
                });
            }

            // Bootstrap lanza estos eventos al terminar de abrir o cerrar
            panel.addEventListener('hidden.bs.collapse', function (e) {
                if (e.target === panel) guardarPreferencia(clave, 'cerrada');
            });
            panel.addEventListener('shown.bs.collapse', function (e) {
                if (e.target === panel) guardarPreferencia(clave, 'abierta');
            });
        });
    }


    // ----------------------------------------------------------------------
    // 4. CARRUSEL DE LA PRESENTACIÓN
    // Bootstrap pone el carrusel; aquí controlamos el autoplay:
    //   - No arranca solo si el usuario pidió movimiento reducido.
    //   - Botón de pausa/reproducción (WCAG 2.2.2: todo lo que se mueve solo se puede pausar).
    //   - Se detiene mientras el foco del teclado está dentro (para leer con calma).
    //   - Se detiene si el carrusel está oculto (sección plegada) o fuera de la pantalla.
    // ----------------------------------------------------------------------
    function prepararCarruseles() {
        if (!window.bootstrap || !window.bootstrap.Carousel) return;

        document.querySelectorAll('[data-presentacion]').forEach(function (el) {
            // ride:false → nosotros decidimos cuándo arranca; pause:false → sin pausa por hover
            // (la manejamos aquí para que el botón de pausa sea la única fuente de verdad).
            var carrusel = window.bootstrap.Carousel.getOrCreateInstance(el, {
                ride: false,
                pause: false,
                interval: parseInt(el.dataset.bsInterval || '9000', 10)
            });

            var boton = el.querySelector('[data-presentacion-pausa]');
            var region = el.querySelector('.carousel-inner');
            var reproduciendo = !movimientoReducido;     // lo que quiere el usuario
            var visible = false;                         // ¿se ve en pantalla?
            var conFoco = false;                         // ¿el teclado está dentro?

            function actualizarBoton() {
                if (!boton) return;
                var icono = boton.querySelector('.bi');
                boton.setAttribute('aria-label', reproduciendo ? 'Pausar la presentación' : 'Reproducir la presentación');
                boton.setAttribute('aria-pressed', reproduciendo ? 'false' : 'true');
                if (icono) {
                    icono.classList.toggle('bi-pause-fill', reproduciendo);
                    icono.classList.toggle('bi-play-fill', !reproduciendo);
                }
                // Detenido: los cambios de diapositiva se anuncian al lector de pantalla
                if (region) region.setAttribute('aria-live', reproduciendo ? 'off' : 'polite');
            }

            function aplicar() {
                if (reproduciendo && visible && !conFoco && el.offsetParent !== null) {
                    carrusel.cycle();
                } else {
                    carrusel.pause();
                }
            }

            if (boton) {
                boton.addEventListener('click', function () {
                    reproduciendo = !reproduciendo;
                    actualizarBoton();
                    aplicar();
                });
            }

            el.addEventListener('focusin', function (e) {
                // El botón de pausa no cuenta: si no, al tocarlo se pausaría solo
                if (e.target === boton) return;
                conFoco = true;
                aplicar();
            });
            el.addEventListener('focusout', function (e) {
                if (!el.contains(e.relatedTarget)) {
                    conFoco = false;
                    aplicar();
                }
            });

            // Si está dentro de una sección plegable, se detiene al cerrarla
            var plegable = el.closest('.collapse');
            if (plegable) {
                plegable.addEventListener('shown.bs.collapse', aplicar);
                plegable.addEventListener('hidden.bs.collapse', aplicar);
            }

            if (hayObservador) {
                new IntersectionObserver(function (entradas) {
                    visible = entradas[0].isIntersecting;
                    aplicar();
                }, { threshold: 0.3 }).observe(el);
            } else {
                visible = true;
                aplicar();
            }

            actualizarBoton();
        });
    }


    // ----------------------------------------------------------------------
    // 5. PESTAÑAS QUE CAMBIAN LA DIRECCIÓN
    // <ul data-pestanas-url> con enlaces <a href data-bs-toggle="tab" data-titulo>:
    // al cambiar de pestaña se actualiza la URL (sin recargar) y el título de la pestaña
    // del navegador, para que recargar o compartir el enlace abra la misma pestaña.
    // ----------------------------------------------------------------------
    function prepararPestanasConUrl() {
        if (!window.history || !window.history.replaceState) return;

        document.querySelectorAll('[data-pestanas-url]').forEach(function (lista) {
            lista.addEventListener('shown.bs.tab', function (e) {
                var enlace = e.target;
                var destino = enlace.getAttribute('href');
                if (destino) window.history.replaceState(null, '', destino);
                if (enlace.dataset.titulo) {
                    document.title = enlace.dataset.titulo + ' - EYESOFTER Web';
                }
            });
        });
    }


    // ----------------------------------------------------------------------
    // Arranque. El script va al final del <body>, así que el HTML ya existe.
    // El orden importa: primero el plegable (puede ocultar el carrusel) y luego el carrusel.
    // ----------------------------------------------------------------------
    prepararPlegables();
    prepararEntradas();
    prepararContadores();
    prepararCarruseles();
    prepararPestanasConUrl();
})();
