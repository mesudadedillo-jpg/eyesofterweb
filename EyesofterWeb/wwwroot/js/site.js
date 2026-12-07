// Convierte a mayúsculas los campos marcados (por ejemplo, la matrícula) mientras se escriben.
document.addEventListener('input', function (e) {
    if (e.target.classList && e.target.classList.contains('campo-mayusculas')) {
        var pos = e.target.selectionStart;
        e.target.value = e.target.value.toUpperCase();
        e.target.setSelectionRange(pos, pos);
    }
});

// W-RFNN-01: la sesión expira tras N minutos sin actividad (lo decide el servidor con la cookie).
// Aquí solo se avisa un minuto antes y, al vencer, se manda al inicio de sesión.
(function () {
    var minutos = parseInt(document.body.dataset.inactividad || '0', 10);
    if (!minutos) return;
    var aviso = document.getElementById('avisoInactividad');
    var temporizadorAviso, temporizadorFin;

    function reiniciar() {
        clearTimeout(temporizadorAviso);
        clearTimeout(temporizadorFin);
        if (aviso) aviso.classList.add('d-none');
        temporizadorAviso = setTimeout(function () {
            if (aviso) { aviso.classList.remove('d-none'); document.getElementById('seguirConectado').focus(); }
        }, (minutos - 1) * 60000);
        temporizadorFin = setTimeout(function () {
            window.location.href = '/Cuenta/Login?expirada=true';
        }, minutos * 60000);
    }

    var boton = document.getElementById('seguirConectado');
    if (boton) boton.addEventListener('click', function () {
        // Una petición al servidor renueva la cookie (expiración deslizante).
        fetch('/Home/Mantener', { credentials: 'same-origin' }).then(reiniciar);
    });
    reiniciar();
})();

// Confirmación antes de acciones irreversibles: <form data-confirmar="¿Seguro? Detalle…">
//
// Antes usaba window.confirm(), que abre la caja del NAVEGADOR ("eyesofterweb-production… dice"),
// con su estilo y sin el diseño del portal. Ahora se muestra una ventana modal de Bootstrap dentro
// de la página. Cómo funciona:
//   1. Al enviar un formulario con data-confirmar, se DETIENE el envío y se abre la modal.
//   2. La primera oración (hasta el "?") es el título; el resto, la explicación.
//   3. "Confirmar" marca el formulario como confirmado y lo vuelve a enviar (con el mismo botón,
//      por si el botón lleva name/value). Esta vez el envío pasa, y carga.js muestra el indicador.
//   4. "Cancelar", Esc o clic fuera: no pasa nada.
// Si el botón que envía es rojo (btn-danger / btn-outline-danger) la modal también va en rojo.
// Opcional: data-confirmar-boton="Sí, eliminar" cambia el texto del botón.
// Si Bootstrap no cargó, se usa window.confirm() como antes, para no perder la confirmación.
(function () {
    var modal = null, partes = null, alConfirmar = null;

    function crearModal() {
        // Se arma con el DOM (textContent), nunca con innerHTML: el mensaje puede traer un
        // correo u otro dato escrito por alguien y así no puede inyectar HTML.
        var raiz = document.createElement('div');
        raiz.className = 'modal fade modal-confirmar';
        raiz.tabIndex = -1;
        raiz.setAttribute('aria-hidden', 'true');
        raiz.setAttribute('aria-labelledby', 'confirmarTitulo');
        var dialogo = document.createElement('div');
        dialogo.className = 'modal-dialog modal-dialog-centered';
        var contenido = document.createElement('div');
        contenido.className = 'modal-content';
        var cuerpo = document.createElement('div');
        cuerpo.className = 'modal-body';
        var icono = document.createElement('div');
        icono.className = 'confirmar-icono';
        icono.setAttribute('aria-hidden', 'true');
        var i = document.createElement('i');
        icono.appendChild(i);
        var titulo = document.createElement('h2');
        titulo.className = 'confirmar-titulo';
        titulo.id = 'confirmarTitulo';
        var texto = document.createElement('p');
        texto.className = 'confirmar-texto';
        cuerpo.append(icono, titulo, texto);
        var pie = document.createElement('div');
        pie.className = 'modal-footer';
        var cancelar = document.createElement('button');
        cancelar.type = 'button';
        cancelar.className = 'btn btn-outline-secondary';
        cancelar.setAttribute('data-bs-dismiss', 'modal');
        cancelar.textContent = 'Cancelar';
        var aceptar = document.createElement('button');
        aceptar.type = 'button';
        aceptar.className = 'btn btn-primary';
        pie.append(cancelar, aceptar);
        contenido.append(cuerpo, pie);
        dialogo.appendChild(contenido);
        raiz.appendChild(dialogo);
        document.body.appendChild(raiz);

        aceptar.addEventListener('click', function () {
            var accion = alConfirmar;
            alConfirmar = null;
            bootstrap.Modal.getOrCreateInstance(raiz).hide();
            if (accion) accion();
        });
        // Al abrir, el foco va a "Cancelar": un Enter por accidente no borra nada.
        raiz.addEventListener('shown.bs.modal', function () { cancelar.focus(); });

        partes = { icono: i, caja: icono, titulo: titulo, texto: texto, aceptar: aceptar };
        return raiz;
    }

    function separar(mensaje) {
        // "¿Eliminar X? Ya no podrá…" → título "¿Eliminar X?" y texto "Ya no podrá…".
        var corte = mensaje.indexOf('?');
        if (corte === -1 || corte === mensaje.length - 1) return { titulo: mensaje, texto: '' };
        return { titulo: mensaje.slice(0, corte + 1).trim(), texto: mensaje.slice(corte + 1).trim() };
    }

    document.addEventListener('submit', function (e) {
        var form = e.target;
        var mensaje = form.dataset && form.dataset.confirmar;
        if (!mensaje) return;
        if (form.dataset.confirmado === '1') { delete form.dataset.confirmado; return; }   // ya se confirmó
        e.preventDefault();
        var boton = e.submitter && e.submitter.form === form ? e.submitter : null;

        if (!window.bootstrap || !bootstrap.Modal) {                    // respaldo sin Bootstrap
            if (window.confirm(mensaje)) { form.dataset.confirmado = '1'; form.requestSubmit(boton || undefined); }
            return;
        }

        modal = modal || crearModal();
        var peligro = !!(boton && /\bbtn-(outline-)?danger\b/.test(boton.className));
        var t = separar(mensaje);
        partes.titulo.textContent = t.titulo;
        partes.texto.textContent = t.texto;
        partes.texto.hidden = !t.texto;
        partes.caja.classList.toggle('peligro', peligro);
        partes.icono.className = peligro ? 'bi bi-exclamation-triangle' : 'bi bi-question-circle';
        partes.aceptar.className = peligro ? 'btn btn-danger' : 'btn btn-primary';
        partes.aceptar.textContent = form.dataset.confirmarBoton || (peligro ? 'Sí, continuar' : 'Confirmar');

        alConfirmar = function () {
            form.dataset.confirmado = '1';
            // requestSubmit vuelve a lanzar 'submit' (validaciones, carga.js) y conserva el botón.
            if (form.requestSubmit) form.requestSubmit(boton || undefined);
            else form.submit();
        };
        bootstrap.Modal.getOrCreateInstance(modal).show();
    });
})();

// Grados según el nivel: <select|input data-grados-segun="#idDelNivel">.
// Primaria va de 1° a 6°; secundaria solo de 1° a 3° (misma regla que GrupoEscolar.GradoMaximo).
//  - En un <select>, se ocultan y desactivan las opciones 4, 5 y 6; si estaba elegida una, se limpia.
//  - En un <input type="number">, se cambia el máximo y se corrige el valor si se pasaba.
// El nivel se reconoce por el TEXTO de la opción ("Secundaria"), porque unos formularios mandan
// el nombre y otros el número del enum.
(function () {
    function gradoMaximo(selectNivel) {
        var opcion = selectNivel.options[selectNivel.selectedIndex];
        return opcion && /secundaria/i.test(opcion.text) ? 3 : 6;
    }

    function aplicar(campo) {
        var nivel = document.querySelector(campo.dataset.gradosSegun);
        if (!nivel) return;
        var max = gradoMaximo(nivel);
        if (campo.tagName === 'SELECT') {
            Array.prototype.forEach.call(campo.options, function (o) {
                var n = parseInt(o.value, 10);
                var fuera = !isNaN(n) && n > max;
                o.hidden = fuera;
                o.disabled = fuera;
            });
            var actual = parseInt(campo.value, 10);
            if (!isNaN(actual) && actual > max) campo.value = '';
        } else {
            campo.max = max;
            if (parseInt(campo.value, 10) > max) campo.value = max;
        }
    }

    function todos() {
        document.querySelectorAll('[data-grados-segun]').forEach(aplicar);
    }

    document.addEventListener('change', function (e) {
        document.querySelectorAll('[data-grados-segun]').forEach(function (campo) {
            if (e.target.matches && e.target.matches(campo.dataset.gradosSegun)) aplicar(campo);
        });
    });
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', todos); else todos();
})();

// Filtros que se aplican al cambiar la opción: <select data-auto-enviar>. (La CSP no permite onchange en línea.)
document.addEventListener('change', function (e) {
    if (e.target.matches && e.target.matches('[data-auto-enviar]') && e.target.form) e.target.form.submit();
});

// Filtro de texto sobre una lista: <input data-filtro-lista="#idLista">. Oculta los elementos que no coinciden.
document.addEventListener('input', function (e) {
    var selector = e.target.dataset && e.target.dataset.filtroLista;
    if (!selector) return;
    var lista = document.querySelector(selector);
    if (!lista) return;
    var texto = e.target.value.trim().toLowerCase();
    lista.querySelectorAll('.list-group-item').forEach(function (el) {
        el.classList.toggle('d-none', texto !== '' && el.textContent.toLowerCase().indexOf(texto) === -1);
    });
});

// CURP → fecha de nacimiento: <input data-curp-fecha="#idDeLaFecha">. La CURP trae AAMMDD y el
// carácter 17 dice el siglo (dígito = 1900, letra = 2000). Misma regla que Validation/Curp.cs.
document.addEventListener('input', function (e) {
    var campo = e.target;
    if (!campo.matches || !campo.matches('[data-curp-fecha]')) return;
    var c = campo.value.trim().toUpperCase();
    if (c.length < 17) return;
    var m = /^[A-Z]{4}(\d{2})(\d{2})(\d{2})[HMX][A-Z]{5}([A-Z\d])/.exec(c);
    var fecha = document.querySelector(campo.dataset.curpFecha);
    if (!m || !fecha) return;
    var anio = (/\d/.test(m[4]) ? 1900 : 2000) + parseInt(m[1], 10);
    var valor = anio + '-' + m[2] + '-' + m[3];
    if (!isNaN(Date.parse(valor))) fecha.value = valor;
});
