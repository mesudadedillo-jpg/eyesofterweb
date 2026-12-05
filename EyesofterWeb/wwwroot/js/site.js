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

// Confirmación antes de acciones irreversibles: <form data-confirmar="¿Seguro?">
document.addEventListener('submit', function (e) {
    var mensaje = e.target.dataset && e.target.dataset.confirmar;
    if (mensaje && !window.confirm(mensaje)) e.preventDefault();
});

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
