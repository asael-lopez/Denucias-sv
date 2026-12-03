/* Inicializa las gráficas de la página de Reportes (Chart.js local, sin CDN).
   Los datos llegan en el <script type="application/json" id="reportes-datos">
   que renderiza Views/Admin/Reportes.cshtml. */
(function () {
  "use strict";

  if (!window.Chart) return;

  var nodo = document.getElementById("reportes-datos");
  var lienzoPrincipal = document.getElementById("mainChart");
  var lienzoTipos = document.getElementById("typeChart");
  if (!nodo || (!lienzoPrincipal && !lienzoTipos)) return;

  var datos;
  try { datos = JSON.parse(nodo.textContent); } catch (e) { return; }
  if (!datos) return;

  // Colores tomados de las variables CSS del tema.
  var estilo = getComputedStyle(document.documentElement);
  function color(nombre, respaldo) {
    var valor = (estilo.getPropertyValue(nombre) || "").trim();
    return valor || respaldo;
  }
  var azul = color("--blue", "#2563eb");
  var verde = color("--green", "#16a34a");

  Chart.defaults.font.family = "system-ui, -apple-system, 'Segoe UI', Roboto, sans-serif";
  Chart.defaults.color = color("--muted", "#6b7280");

  var periodos = {
    week: { serie: datos.semana, titulo: "Denuncias por día", subtitulo: "Últimos 7 días" },
    month: { serie: datos.mes, titulo: "Denuncias por semana", subtitulo: "Últimas 6 semanas" },
    year: { serie: datos.anio, titulo: "Denuncias por mes", subtitulo: "Últimos 12 meses" }
  };

  var graficaPrincipal = null;
  if (lienzoPrincipal) {
    var inicial = periodos.week.serie;
    graficaPrincipal = new Chart(lienzoPrincipal, {
      type: "bar",
      data: {
        labels: inicial.etiquetas,
        datasets: [
          { label: "Recibidas", data: inicial.recibidas, backgroundColor: azul, borderRadius: 6, maxBarThickness: 40 },
          { label: "Finalizadas", data: inicial.finalizadas, backgroundColor: verde, borderRadius: 6, maxBarThickness: 40 }
        ]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: { legend: { display: false } },
        scales: {
          x: { grid: { display: false } },
          y: { beginAtZero: true, ticks: { precision: 0 } }
        }
      }
    });
  }

  // Selector de período (Semanal / Mensual / Anual).
  var botones = document.querySelectorAll("[data-period]");
  Array.prototype.forEach.call(botones, function (boton) {
    boton.addEventListener("click", function () {
      var periodo = periodos[boton.getAttribute("data-period")];
      if (!periodo || !graficaPrincipal) return;

      Array.prototype.forEach.call(botones, function (otro) {
        otro.classList.remove("active");
        otro.setAttribute("aria-selected", "false");
      });
      boton.classList.add("active");
      boton.setAttribute("aria-selected", "true");

      var titulo = document.querySelector("[data-chart-title]");
      var subtitulo = document.querySelector("[data-chart-subtitle]");
      if (titulo) titulo.textContent = periodo.titulo;
      if (subtitulo) subtitulo.textContent = periodo.subtitulo;

      graficaPrincipal.data.labels = periodo.serie.etiquetas;
      graficaPrincipal.data.datasets[0].data = periodo.serie.recibidas;
      graficaPrincipal.data.datasets[1].data = periodo.serie.finalizadas;
      graficaPrincipal.update();
    });
  });

  // Gráfica horizontal por tipo de incidente.
  if (lienzoTipos && datos.tipos) {
    new Chart(lienzoTipos, {
      type: "bar",
      data: {
        labels: datos.tipos.etiquetas,
        datasets: [{ label: "Denuncias", data: datos.tipos.valores, backgroundColor: azul, borderRadius: 6, maxBarThickness: 36 }]
      },
      options: {
        indexAxis: "y",
        responsive: true,
        maintainAspectRatio: false,
        plugins: { legend: { display: false } },
        scales: {
          x: { beginAtZero: true, ticks: { precision: 0 } },
          y: { grid: { display: false } }
        }
      }
    });
  }
})();
