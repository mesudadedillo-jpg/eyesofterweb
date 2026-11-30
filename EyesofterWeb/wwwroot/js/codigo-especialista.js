// Pantalla del QR del especialista (Views/Pases/Index.cshtml).
// Cada 3 segundos pregunta al servidor si el tutor ya compartió el resultado:
//   - "Compartida" → abre los resultados del alumno (la URL la manda el servidor).
//   - "Vencida" o "Cancelada" → avisa y pide generar otro código.
// Mientras espera, muestra cuánto tiempo le queda al código.
(function () {
    var contenedor = document.getElementById('codigoEspecialista');
    if (!contenedor) return;
    var urlEstado = contenedor.dataset.urlEstado;
    var segundos = parseInt(contenedor.dataset.segundos, 10) || 0;
    var aviso = document.getElementById('estadoCodigo');
    var reloj = document.getElementById('tiempoRestante');
    var terminado = false;

    function mostrarTiempo() {
        if (!reloj) return;
        var m = Math.floor(segundos / 60);
        var s = segundos % 60;
        reloj.textContent = '(vence en ' + m + ':' + (s < 10 ? '0' : '') + s + ')';
    }

    function terminar(clase, texto) {
        terminado = true;
        aviso.className = 'alert ' + clase + ' d-flex gap-2 align-items-center';
        aviso.textContent = texto;
    }

    function consultar() {
        if (terminado) return;
        fetch(urlEstado, { credentials: 'same-origin', headers: { 'Accept': 'application/json' } })
            .then(function (r) { return r.ok ? r.json() : null; })
            .then(function (d) {
                if (!d || terminado) return;
                segundos = d.segundosRestantes;
                if (d.estado === 'Compartida' && d.url) {
                    terminar('alert-success', 'El tutor compartió el resultado. Abriendo los datos del alumno…');
                    window.location.href = d.url;
                } else if (d.estado === 'Vencida') {
                    terminar('alert-warning', 'El código venció. Genera uno nuevo.');
                } else if (d.estado === 'Cancelada') {
                    terminar('alert-warning', 'Este código ya no es válido. Genera uno nuevo.');
                }
            })
            .catch(function () { /* sin red: se vuelve a intentar en el siguiente ciclo */ });
    }

    mostrarTiempo();
    setInterval(function () {
        if (terminado) return;
        if (segundos > 0) segundos--;
        mostrarTiempo();
    }, 1000);
    setInterval(consultar, 3000);
})();
