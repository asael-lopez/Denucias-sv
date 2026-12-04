(function () {
  "use strict";

  /*
   * estado-parcial.js — Actualización parcial del estado de la denuncia
   * -----------------------------------------------------------------------
   * Se incluye en Estado.cshtml. Consulta GET /api/denuncias/estado/{ticket}
   * cada 30 segundos y, cuando el estado cambia, actualiza en el DOM:
   *   - el badge de estado del encabezado
   *   - cada entrada de la línea de tiempo
   *   - el aviso de resultado (si ya fue finalizada)
   *   - el aviso de negación (si fue negada)
   * …sin recargar la página completa.
   *
   * Requisitos HTML en Estado.cshtml:
   *   data-ticket="{ticket}"          → contenedor raíz con el ticket actual
   *   data-estado-badge               → el <span> del badge de estado
   *   data-estado-badge-text          → el <span> de texto dentro del badge
   *   data-timeline                   → el <div> que contiene las entradas del historial
   *   data-resultado-aviso            → el <div> del aviso de resultado (oculto si no hay)
   *   data-resultado-texto            → el <p> dentro del aviso de resultado
   *   data-negacion-aviso             → el <div> del aviso de negación (oculto si no hay)
   *   data-negacion-motivo            → el <p> del motivo de negación
   */

  var INTERVALO_MS = 30000; // cada 30 segundos
  var estadoAnterior = null;
  var timer = null;

  /* ---- Localizar elementos del DOM ---- */
  var raiz = document.querySelector("[data-ticket]");
  if (!raiz) return; // la vista no tiene el atributo: salir silenciosamente

  var ticket = raiz.getAttribute("data-ticket");
  if (!ticket) return;

  var badgeContenedor = document.querySelector("[data-estado-badge]");
  var badgeTexto = document.querySelector("[data-estado-badge-text]");
  var timeline = document.querySelector("[data-timeline]");
  var resultadoAviso = document.querySelector("[data-resultado-aviso]");
  var resultadoTexto = document.querySelector("[data-resultado-texto]");
  var negacionAviso = document.querySelector("[data-negacion-aviso]");
  var negacionMotivo = document.querySelector("[data-negacion-motivo]");

  /* ---- Clases de badge por estado ---- */
  function clasesBadge(estado) {
    if (estado === "Finalizado") return ["badge", "badge-green"];
    if (estado === "En proceso") return ["badge", "badge-orange"];
    if (estado === "Negada") return ["badge", "badge-red"];
    if (estado === "Duplicada") return ["badge", "badge-gray"];
    return ["badge", "badge-blue"];
  }

  function claseTimeline(estado) {
    if (estado === "Finalizado") return "timeline-event--green";
    if (estado === "En proceso") return "timeline-event--orange";
    if (estado === "Negada") return "timeline-event--red";
    if (estado === "Duplicada") return "timeline-event--gray";
    return "timeline-event--blue";
  }

  /* ---- Renderizar un item de la línea de tiempo ---- */
  function renderizarItem(item) {
    var div = document.createElement("div");
    div.className = "timeline-event " + claseTimeline(item.estado);

    var marcador = document.createElement("span");
    marcador.className = "timeline-marker";
    marcador.setAttribute("aria-hidden", "true");
    marcador.appendChild(document.createElement("i"));
    div.appendChild(marcador);

    var contenido = document.createElement("div");
    contenido.className = "timeline-content";

    var strong = document.createElement("strong");
    strong.textContent = item.estado;
    contenido.appendChild(strong);

    if (item.mensaje) {
      var p = document.createElement("p");
      p.textContent = item.mensaje;
      contenido.appendChild(p);
    }

    var small = document.createElement("small");
    small.textContent = formatearFecha(item.fecha);
    contenido.appendChild(small);
    div.appendChild(contenido);

    return div;
  }

  /* ---- Formatear fecha ISO a "dd/MM/yyyy HH:mm" hora local ---- */
  function formatearFecha(isoString) {
    if (!isoString) return "";
    var d = new Date(isoString);
    if (isNaN(d.getTime())) return isoString;
    // Ajustar a UTC-6 (El Salvador no tiene horario de verano)
    var utcMs = d.getTime();
    var offsetMs = -6 * 60 * 60 * 1000;
    var local = new Date(utcMs + offsetMs);
    var pad = function (n) { return String(n).padStart(2, "0"); };
    return (
      pad(local.getUTCDate()) + "/" +
      pad(local.getUTCMonth() + 1) + "/" +
      local.getUTCFullYear() + " " +
      pad(local.getUTCHours()) + ":" +
      pad(local.getUTCMinutes())
    );
  }

  /* ---- Aplicar cambios al DOM ---- */
  function aplicarCambios(datos) {
    // Badge de estado
    if (badgeContenedor && badgeTexto) {
      badgeContenedor.className = clasesBadge(datos.estado).join(" ");
      badgeTexto.textContent = datos.estado;
      // Accesibilidad: anunciar el nuevo estado a lectores de pantalla
      badgeContenedor.setAttribute("aria-label", "Estado: " + datos.estado);
    }

    // Línea de tiempo
    if (timeline && Array.isArray(datos.historial)) {
      timeline.innerHTML = "";
      datos.historial.forEach(function (item) {
        timeline.appendChild(renderizarItem(item));
      });
    }

    // Aviso de resultado
    if (resultadoAviso && resultadoTexto) {
      if (datos.resultado) {
        resultadoTexto.textContent = datos.resultado;
        resultadoAviso.hidden = false;
      } else {
        resultadoAviso.hidden = true;
      }
    }

    // Aviso de negación
    if (negacionAviso && negacionMotivo) {
      if (datos.estado === "Negada" && datos.motivoNegacion) {
        negacionMotivo.textContent = datos.motivoNegacion;
        negacionAviso.hidden = false;
      } else {
        negacionAviso.hidden = true;
      }
    }
  }

  /* ---- Consultar el endpoint y actualizar si cambió ---- */
  async function verificarEstado() {
    try {
      var response = await fetch("/api/denuncias/estado/" + encodeURIComponent(ticket), {
        method: "GET",
        headers: { "Accept": "application/json" },
        credentials: "same-origin"
      });

      // 401 → la sesión expiró; detener el polling y redirigir al login
      if (response.status === 401) {
        detener();
        window.location.assign("/login");
        return;
      }
      if (!response.ok) return; // cualquier otro error: esperar el siguiente ciclo

      var datos = await response.json();

      // Solo actualizar el DOM si el estado cambió respecto a la última lectura
      if (datos.estado !== estadoAnterior) {
        estadoAnterior = datos.estado;
        aplicarCambios(datos);

        // Si la denuncia llega a un estado terminal, detener el polling
        var estadosTerminales = ["Finalizado", "Negada", "Duplicada"];
        if (estadosTerminales.indexOf(datos.estado) !== -1) {
          detener();
        }
      }
    } catch (_) {
      // Sin conexión: ignorar y reintentar en el próximo ciclo
    }
  }

  /* ---- Control del polling ---- */
  function iniciar() {
    // Leer el estado inicial del DOM para evitar un parpadeo innecesario en la primera carga
    if (badgeTexto) estadoAnterior = badgeTexto.textContent.trim();
    // Primera verificación diferida 30 s; no llamar de inmediato para no sobrecargar el arranque
    timer = setInterval(verificarEstado, INTERVALO_MS);
  }

  function detener() {
    if (timer) {
      clearInterval(timer);
      timer = null;
    }
  }

  // Arrancar cuando el DOM esté listo
  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", iniciar);
  } else {
    iniciar();
  }

  // Limpiar el intervalo si el usuario navega a otra página (SPA-safety)
  window.addEventListener("pagehide", detener);
})();
