// Botón "Reenviar código" (Cuenta/VerificarCorreo).
//
// 1. Cuenta regresiva: el servidor solo deja pedir un código por minuto. El botón trae en
//    data-espera los segundos que faltan; mientras tanto queda deshabilitado y dice
//    "Reenviar código en 42 s". Así la persona no pulsa varias veces sin que pase nada.
// 2. Al enviarse copia el correo escrito en el primer formulario (por si lo corrigió).
//
// Va en un archivo aparte porque la política de seguridad (CSP) no permite <script> en línea.
(function () {
    'use strict';

    document.querySelectorAll('form[data-reenviar-codigo]').forEach(function (form) {
        var boton = form.querySelector('button[data-espera]');
        var texto = boton.querySelector('[data-texto]');
        var aviso = form.querySelector('[data-aviso-espera]');
        var oculto = form.querySelector('input[data-copiar-de]');
        var restantes = parseInt(boton.getAttribute('data-espera'), 10) || 0;

        function pintar() {
            if (restantes > 0) {
                boton.disabled = true;
                texto.textContent = 'Reenviar código en ' + restantes + ' s';
                aviso.textContent = 'Puedes pedir un código nuevo cada minuto.';
            } else {
                boton.disabled = false;
                texto.textContent = 'Reenviar código';
                aviso.textContent = '';
            }
        }

        pintar();
        if (restantes > 0) {
            var reloj = setInterval(function () {
                restantes--;
                pintar();
                if (restantes <= 0) clearInterval(reloj);
            }, 1000);
        }

        form.addEventListener('submit', function (e) {
            var origen = oculto && document.getElementById(oculto.getAttribute('data-copiar-de'));
            if (origen) oculto.value = origen.value.trim();
            if (!oculto || !oculto.value) {
                e.preventDefault();
                aviso.textContent = 'Escribe primero tu correo.';
                if (origen) origen.focus();
                return;
            }
            boton.disabled = true; // evita el doble clic mientras se envía
        });
    });
})();
