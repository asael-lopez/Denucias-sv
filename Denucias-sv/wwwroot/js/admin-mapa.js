/* Mapa territorial del panel administrativo.
   Usa Leaflet local y los marcadores reales que la vista entrega en el
   atributo data-markers del contenedor [data-admin-map] (JSON).
   Incluye filtros de búsqueda, tipo y prioridad, y un modo "zonas con más
   reportes" que dibuja círculos de calor sobre los puntos visibles. */
(function () {
  "use strict";

  if (!window.L) return;

  var contenedor = document.querySelector("[data-admin-map]");
  if (!contenedor) return;

  // Marcadores reales entregados por el controlador (JSON dentro de #mapa-datos).
  var marcadores = [];
  var datosNodo = document.getElementById("mapa-datos");
  if (datosNodo) {
    try { marcadores = JSON.parse(datosNodo.textContent) || []; } catch (e) { marcadores = []; }
  }

  var CENTRO_SOYAPANGO = [13.7105, -89.1405];

  if (L.Icon && L.Icon.Default) {
    L.Icon.Default.mergeOptions({
      iconRetinaUrl: "/lib/leaflet/images/marker-icon-2x.png",
      iconUrl: "/lib/leaflet/images/marker-icon.png",
      shadowUrl: "/lib/leaflet/images/marker-shadow.png"
    });
  }

  var mapa = L.map(contenedor, { zoomControl: false }).setView(CENTRO_SOYAPANGO, 14);
  L.tileLayer("https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png", {
    maxZoom: 19,
    updateWhenIdle: true,
    updateWhenZooming: false,
    keepBuffer: 2,
    attribution: "&copy; OpenStreetMap"
  }).addTo(mapa);

  var zoomIn = contenedor.querySelector("[data-map-zoom-in]");
  var zoomOut = contenedor.querySelector("[data-map-zoom-out]");
  if (zoomIn) zoomIn.addEventListener("click", function () { mapa.zoomIn(); });
  if (zoomOut) zoomOut.addEventListener("click", function () { mapa.zoomOut(); });

  var capaPuntos = L.layerGroup().addTo(mapa);
  var capaCalor = L.layerGroup().addTo(mapa);
  var mostrarCalor = false;

  function escapar(texto) {
    return String(texto == null ? "" : texto)
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;");
  }

  function colorPrioridad(prioridad) {
    if (prioridad === "Súper urgente") return "#dc2626";
    if (prioridad === "Urgente") return "#f59e0b";
    return "#2563eb";
  }

  function pintar(lista) {
    capaPuntos.clearLayers();
    capaCalor.clearLayers();

    lista.forEach(function (p) {
      var marcador = L.marker([p.lat, p.lng]).addTo(capaPuntos);
      marcador.bindPopup(
        "<strong>" + escapar(p.titulo) + "</strong><br>" +
        escapar(p.categoria) + "<br>" + escapar(p.estado) + "<br>" +
        "<strong>Manual:</strong> " + escapar(p.direccion) + "<br>" +
        "<strong>Automática:</strong> " +
        escapar(p.direccionAutomatica || "No disponible") + "<br>" +
        "<a href=\"" + escapar(p.url) + "\">Ver detalle</a>"
      );
      if (mostrarCalor) {
        L.circle([p.lat, p.lng], {
          radius: 120,
          stroke: false,
          fillColor: colorPrioridad(p.prioridad),
          fillOpacity: 0.28
        }).addTo(capaCalor);
      }
    });

    // Contadores del resumen flotante.
    var total = document.querySelector("[data-map-total]");
    var urgentes = document.querySelector("[data-map-urgent]");
    var proceso = document.querySelector("[data-map-progress]");
    if (total) total.textContent = lista.length;
    if (urgentes) urgentes.textContent = lista.filter(function (p) { return p.prioridad === "Súper urgente"; }).length;
    if (proceso) proceso.textContent = lista.filter(function (p) { return p.estado === "En proceso"; }).length;

    if (lista.length) {
      mapa.fitBounds(L.featureGroup(capaPuntos.getLayers()).getBounds().pad(0.2));
    }
  }

  // ---- Filtros ----
  var buscador = document.querySelector("[data-admin-map-search]");
  var selectTipo = document.querySelector("[data-admin-map-type]");
  var selectPrioridad = document.querySelector("[data-admin-map-priority]");
  var checkCalor = document.querySelector(".heat-toggle input");

  // Llena el filtro de tipos con las categorías reales presentes.
  if (selectTipo) {
    var categorias = [];
    marcadores.forEach(function (p) {
      if (p.categoria && categorias.indexOf(p.categoria) === -1) categorias.push(p.categoria);
    });
    categorias.sort();
    categorias.forEach(function (categoria) {
      var opcion = document.createElement("option");
      opcion.value = categoria;
      opcion.textContent = categoria;
      selectTipo.appendChild(opcion);
    });
  }

  function aplicarFiltros() {
    var texto = buscador && buscador.value ? buscador.value.trim().toLowerCase() : "";
    var tipo = selectTipo ? selectTipo.value : "";
    var prioridad = selectPrioridad ? selectPrioridad.value : "";

    var filtrados = marcadores.filter(function (p) {
      if (tipo && p.categoria !== tipo) return false;
      if (prioridad && p.prioridad !== prioridad) return false;
      if (texto) {
        var heno = ((p.direccion || "") + " " + (p.direccionAutomatica || "") + " " +
          (p.titulo || "") + " " + (p.categoria || "")).toLowerCase();
        if (heno.indexOf(texto) === -1) return false;
      }
      return true;
    });

    pintar(filtrados);
  }

  if (buscador) buscador.addEventListener("input", aplicarFiltros);
  if (selectTipo) selectTipo.addEventListener("change", aplicarFiltros);
  if (selectPrioridad) selectPrioridad.addEventListener("change", aplicarFiltros);
  if (checkCalor) {
    checkCalor.addEventListener("change", function () {
      mostrarCalor = checkCalor.checked;
      aplicarFiltros();
    });
  }

  pintar(marcadores);
})();
