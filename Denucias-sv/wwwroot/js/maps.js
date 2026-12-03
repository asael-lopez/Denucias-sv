/* Inicialización de mapas Leaflet del portal (solo mapas locales, sin CDN).
   Convenciones (atributos en el contenedor con clase .leaflet-map):
     data-lat / data-lng      -> marcador fijo único.
     data-markers             -> JSON con varios marcadores [{lat,lng,titulo,estado}].
     data-editable="true"     -> marcador arrastrable + clic para fijar punto.
   Los mapas editables escriben en los inputs ocultos [data-complaint-latitude]
   y [data-complaint-longitude], y se mantienen sincronizados entre sí. */
(function () {
  "use strict";

  if (!window.L) return;

  var CENTRO_SOYAPANGO = [13.7105, -89.1405];

  if (L.Icon && L.Icon.Default) {
    L.Icon.Default.mergeOptions({
      iconRetinaUrl: "marker-icon-2x.png",
      iconUrl: "marker-icon.png",
      shadowUrl: "marker-shadow.png"
    });
  }

  function crearMapa(contenedor) {
    var lat = parseFloat(contenedor.getAttribute("data-lat"));
    var lng = parseFloat(contenedor.getAttribute("data-lng"));
    var editable = contenedor.getAttribute("data-editable") === "true";
    var tienePunto = !isNaN(lat) && !isNaN(lng);

    var mapa = L.map(contenedor, {
      zoomControl: false,
      attributionControl: true
    }).setView(tienePunto ? [lat, lng] : CENTRO_SOYAPANGO, tienePunto ? 16 : 14);

    L.tileLayer("https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png", {
      maxZoom: 19,
      attribution: "&copy; OpenStreetMap"
    }).addTo(mapa);

    // Botones de zoom propios
    var zoomIn = contenedor.querySelector("[data-map-zoom-in]");
    var zoomOut = contenedor.querySelector("[data-map-zoom-out]");
    if (zoomIn) zoomIn.addEventListener("click", function () { mapa.zoomIn(); });
    if (zoomOut) zoomOut.addEventListener("click", function () { mapa.zoomOut(); });

    // Marcadores múltiples (mapa administrativo)
    var marcadoresJson = contenedor.getAttribute("data-markers");
    if (marcadoresJson) {
      try {
        var puntos = JSON.parse(marcadoresJson);
        var grupo = [];
        puntos.forEach(function (p) {
          if (typeof p.lat !== "number" || typeof p.lng !== "number") return;
          var marcador = L.marker([p.lat, p.lng]).addTo(mapa);
          if (p.titulo) {
            marcador.bindPopup("<strong>" + escapar(p.titulo) + "</strong>" +
              (p.estado ? "<br>" + escapar(p.estado) : "") +
              (p.ticket ? "<br>" + escapar(p.ticket) : ""));
          }
          grupo.push(marcador);
        });
        if (grupo.length) {
          mapa.fitBounds(L.featureGroup(grupo).getBounds().pad(0.2));
        }
      } catch (e) { /* JSON inválido: se ignora */ }
    }

    if (editable) {
      return crearMapaEditable(mapa, contenedor, tienePunto ? lat : null, tienePunto ? lng : null);
    }

    // Marcador fijo único
    if (tienePunto) {
      L.marker([lat, lng]).addTo(mapa);
    }
    return null;
  }

  // ---- Mapas editables (formulario de creación) ----
  var editables = [];
  var estado = { lat: null, lng: null };

  function crearMapaEditable(mapa, contenedor, lat, lng) {
    var marcador = null;

    var entrada = {
      mapa: mapa,
      contenedor: contenedor,
      sincronizar: function (nuevoLat, nuevoLng, centrar) {
        estado.lat = nuevoLat;
        estado.lng = nuevoLng;
        if (!marcador) {
          marcador = L.marker([nuevoLat, nuevoLng], { draggable: true }).addTo(mapa);
          marcador.on("dragend", function () {
            var pos = marcador.getLatLng();
            actualizarEstado(pos.lat, pos.lng);
          });
        } else {
          marcador.setLatLng([nuevoLat, nuevoLng]);
        }
        if (centrar) mapa.setView([nuevoLat, nuevoLng], 16);
      },
      activarMarcador: function () {
        if (marcador) marcador.dragging.enable();
      }
    };

    mapa.on("click", function (evento) {
      actualizarEstado(evento.latlng.lat, evento.latlng.lng);
    });

    if (lat !== null && lng !== null) {
      entrada.sincronizar(lat, lng, false);
    }
    editables.push(entrada);
    return entrada;
  }

  function actualizarEstado(lat, lng, fuente) {
    var latInput = document.querySelector("[data-complaint-latitude]");
    var lngInput = document.querySelector("[data-complaint-longitude]");
    var sourceInput = document.querySelector("[data-complaint-location-source]");
    if (latInput) latInput.value = lat.toFixed(6);
    if (lngInput) lngInput.value = lng.toFixed(6);
    if (sourceInput) sourceInput.value = fuente || "manual";

    var titulo = document.querySelector("[data-location-title]");
    var descripcion = document.querySelector("[data-location-description]");
    var direccion = document.querySelector("[data-complaint-location]");
    var direccionMapa = document.querySelector("[data-location-address]");
    if (titulo) titulo.textContent = "Ubicación seleccionada";
    if (descripcion) {
      descripcion.textContent = lat.toFixed(6) + ", " + lng.toFixed(6) + " (mueve el pin para ajustar)";
    }
    if (direccionMapa) {
      direccionMapa.textContent = direccion && direccion.value.trim()
        ? direccion.value.trim()
        : lat.toFixed(6) + ", " + lng.toFixed(6);
    }

    editables.forEach(function (entrada) {
      entrada.sincronizar(lat, lng, true);
      entrada.activarMarcador();
    });
  }

  // ---- Geolocalización GPS ----
  var botonUbicacion = document.querySelector("[data-use-location]");
  if (botonUbicacion) {
    botonUbicacion.addEventListener("click", function () {
      if (!navigator.geolocation) {
        marcarErrorGps("Tu navegador no permite obtener la ubicación.");
        return;
      }
      botonUbicacion.disabled = true;
      navigator.geolocation.getCurrentPosition(
        function (posicion) {
          botonUbicacion.disabled = false;
          var lat = posicion.coords.latitude;
          var lng = posicion.coords.longitude;
          actualizarEstado(lat, lng, "gps");
          var titulo = document.querySelector("[data-location-title]");
          if (titulo) titulo.textContent = "Ubicación GPS detectada";
        },
        function () {
          botonUbicacion.disabled = false;
          marcarErrorGps("No pudimos obtener tu ubicación. Puedes ubicar el pin manualmente.");
        },
        { enableHighAccuracy: true, timeout: 10000 }
      );
    });
  }

  function marcarErrorGps(mensaje) {
    var error = document.querySelector("[data-complaint-error]");
    if (error) {
      error.textContent = mensaje;
      error.hidden = false;
    }
  }

  function escapar(texto) {
    return String(texto)
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;");
  }

  document.querySelectorAll(".leaflet-map").forEach(crearMapa);
})();
