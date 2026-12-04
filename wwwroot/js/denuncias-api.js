(function () {
  "use strict";

  var token = null;
  var tokenPromise = null;
  var reports = null;
  var evidenceUrls = {};

  function ApiError(message, status, details) {
    this.name = "ApiError";
    this.message = message;
    this.status = status;
    this.details = details || {};
  }
  ApiError.prototype = Object.create(Error.prototype);
  ApiError.prototype.constructor = ApiError;

  async function obtenerToken(forceRefresh) {
    if (token && !forceRefresh) return token;
    if (tokenPromise) return tokenPromise;
    tokenPromise = fetch("/api/auth/token", {
      method: "GET",
      credentials: "same-origin",
      headers: { Accept: "application/json" },
      cache: "no-store"
    })
      .then(leerRespuesta)
      .then(function (body) {
        token = body.accessToken;
        return token;
      })
      .finally(function () { tokenPromise = null; });
    return tokenPromise;
  }

  async function leerRespuesta(response) {
    if (response.status === 204) return null;
    var contentType = response.headers.get("content-type") || "";
    var body;
    if (contentType.indexOf("json") !== -1) {
      body = await response.json();
    } else {
      body = await response.text();
    }

    if (!response.ok) {
      var validationMessages = body && body.errors
        ? Object.keys(body.errors).reduce(function (messages, key) {
          var errors = body.errors[key];
          return messages.concat(Array.isArray(errors) ? errors : errors ? [String(errors)] : []);
        }, [])
        : [];
      var message = validationMessages.length
        ? validationMessages.join(" ")
        : body && (body.detail || body.title)
          ? [body.title, body.detail].filter(Boolean).join(" ")
          : "La solicitud no pudo completarse.";
      throw new ApiError(message, response.status, body);
    }
    return body;
  }

  async function solicitar(url, options, retry) {
    var requestOptions = Object.assign({}, options || {});
    requestOptions.credentials = "same-origin";
    requestOptions.headers = Object.assign({ Accept: "application/json" }, requestOptions.headers || {});
    requestOptions.headers.Authorization = "Bearer " + await obtenerToken(false);

    var response = await fetch(url, requestOptions);
    if (response.status === 401 && retry !== false) {
      token = null;
      return solicitar(url, options, false);
    }
    return leerRespuesta(response);
  }

  function normalizar(report) {
    return {
      id: report.id,
      ticket: report.ticket,
      categoryId: report.categoriaId,
      type: report.tipo,
      statusId: report.estadoId,
      status: report.estado,
      priorityId: report.prioridadId,
      priority: report.prioridad,
      departmentId: report.departamentoId,
      department: report.departamento || "",
      description: report.descripcion,
      location: report.direccion,
      reference: report.referencia || "",
      latitude: report.latitud,
      longitude: report.longitud,
      coordinateApproximate: report.latitud == null || report.longitud == null,
      result: report.resultado || "",
      createdAt: report.fechaCreacion,
      updatedAt: report.fechaActualizacion,
      ownerDui: report.duiCiudadano || "",
      citizenName: report.nombreCiudadano || "",
      demo: false,
      history: (report.historial || []).map(function (item) {
        return {
          type: item.tipo === "creacion" || item.tipo === "estado"
            ? "status"
            : item.tipo === "resultado" ? "result" : item.tipo,
          status: item.estado || report.estado,
          message: item.detalle,
          at: item.fecha,
          by: item.actorNombre
        };
      }),
      evidences: report.evidencias || [],
      photoData: null
    };
  }

  function guardarEnCache(report) {
    if (!reports) reports = [];
    var index = reports.findIndex(function (item) { return item.ticket === report.ticket; });
    if (index < 0) reports.push(report);
    else reports[index] = report;
    document.dispatchEvent(new CustomEvent("denuncias:actualizadas", { detail: reports }));
  }

  function notificar(error) {
    document.dispatchEvent(new CustomEvent("denuncias:error", { detail: error }));
  }

  async function cargarDenuncias() {
    try {
      var response = await solicitar("/api/denuncias", { method: "GET" });
      reports = response.map(normalizar);
      document.dispatchEvent(new CustomEvent("denuncias:actualizadas", { detail: reports }));
      return reports.slice();
    } catch (error) {
      reports = null;
      notificar(error);
      throw error;
    }
  }

  async function crearDenuncia(request) {
    var created = await solicitar("/api/denuncias", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(request)
    });
    await cargarDenuncias();
    var normalized = normalizar(created);
    guardarEnCache(normalized);
    return normalized;
  }

  async function actualizarDenuncia(id, request) {
    var updated = await solicitar("/api/denuncias/" + encodeURIComponent(id), {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(request)
    });
    await cargarDenuncias();
    var normalized = normalizar(updated);
    guardarEnCache(normalized);
    return normalized;
  }

  async function eliminarDenuncia(id) {
    await solicitar("/api/denuncias/" + encodeURIComponent(id), { method: "DELETE" });
    await cargarDenuncias();
  }

  async function buscarTicket(ticket) {
    var report = await solicitar("/api/denuncias/ticket/" + encodeURIComponent(ticket), { method: "GET" });
    var normalized = normalizar(report);
    guardarEnCache(normalized);
    return normalized;
  }

  async function subirEvidencia(id, file) {
    var form = new FormData();
    form.append("archivo", file, file.name);
    var evidence = await solicitar("/api/denuncias/" + encodeURIComponent(id) + "/evidencias", {
      method: "POST",
      body: form
    });
    await cargarDenuncias();
    return evidence;
  }

  async function cargarImagen(evidence) {
    if (evidenceUrls[evidence.id]) return evidenceUrls[evidence.id];
    var blob = await descargarEvidencia(evidence);
    var objectUrl = URL.createObjectURL(blob);
    evidenceUrls[evidence.id] = objectUrl;
    return objectUrl;
  }

  async function descargarEvidencia(evidence, retry) {
    var response = await fetch(evidence.url, {
      credentials: "same-origin",
      headers: { Authorization: "Bearer " + await obtenerToken(false) }
    });
    if (response.status === 401 && retry !== false) {
      token = null;
      await obtenerToken(true);
      return descargarEvidencia(evidence, false);
    }
    if (!response.ok) {
      await leerRespuesta(response);
    }
    return response.blob();
  }

  window.SistemasDenunciasApi = {
    cargarDenuncias: cargarDenuncias,
    crearDenuncia: crearDenuncia,
    actualizarDenuncia: actualizarDenuncia,
    eliminarDenuncia: eliminarDenuncia,
    buscarTicket: buscarTicket,
    subirEvidencia: subirEvidencia,
    cargarImagen: cargarImagen,
    descargarEvidencia: descargarEvidencia,
    obtenerDenuncias: function () { return reports ? reports.slice() : null; },
    ApiError: ApiError
  };

  obtenerToken(false)
    .then(cargarDenuncias)
    .then(function () {
      var ticket = new URLSearchParams(window.location.search).get("ticket");
      var needsDetails = document.querySelector(
        "[data-case-timeline], [data-ticket-number], [data-admin-case-history]"
      );
      if (ticket && needsDetails) return buscarTicket(ticket);
      return null;
    })
    .catch(function (error) {
      reports = null;
      notificar(error);
    });
})();
