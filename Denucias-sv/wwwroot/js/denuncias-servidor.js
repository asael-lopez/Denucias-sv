(function () {
  "use strict";

  /* ------------------------------------------------------------------ */
  /* Utilidades                                                          */
  /* ------------------------------------------------------------------ */
  function token() {
    var input = document.querySelector('input[name="__RequestVerificationToken"]');
    return input ? input.value : "";
  }

  function mostrarError(selector, mensaje) {
    var error = document.querySelector(selector);
    if (error) {
      error.textContent = mensaje;
      error.hidden = false;
    }
  }

  function mensajeDeProblem(datos, porDefecto) {
    if (!datos) return porDefecto;
    if (datos.errors) {
      var mensajes = [];
      Object.keys(datos.errors).forEach(function (clave) {
        (datos.errors[clave] || []).forEach(function (texto) {
          if (texto) mensajes.push(texto);
        });
      });
      if (mensajes.length) return mensajes.join(" ");
    }
    return datos.detail || datos.title || porDefecto;
  }

  /* ------------------------------------------------------------------ */
  /* Modal de negación (Admin / Detalle)                                 */
  /* ------------------------------------------------------------------ */
  var denialModal = document.querySelector("[data-denial-modal]");
  var denialOpen = document.querySelector("[data-open-denial]");
  var previouslyFocused = null;

  function abrirNegacion() {
    if (!denialModal) return;
    previouslyFocused = document.activeElement;
    denialModal.hidden = false;
    var motivo = denialModal.querySelector("textarea");
    if (motivo) motivo.focus();
  }

  function cerrarNegacion() {
    if (!denialModal) return;
    denialModal.hidden = true;
    if (previouslyFocused) previouslyFocused.focus();
  }

  if (denialOpen) denialOpen.addEventListener("click", abrirNegacion);
  document.querySelectorAll("[data-close-denial]").forEach(function (elemento) {
    elemento.addEventListener("click", cerrarNegacion);
  });

  if (denialModal) {
    denialModal.addEventListener("keydown", function (evento) {
      if (evento.key === "Escape") {
        evento.preventDefault();
        cerrarNegacion();
        return;
      }
      if (evento.key !== "Tab") return;

      var focusables = Array.prototype.filter.call(
        denialModal.querySelectorAll('button:not([disabled]), textarea:not([disabled]), input:not([disabled]), [href], [tabindex]:not([tabindex="-1"])'),
        function (elemento) { return elemento.offsetParent !== null; }
      );
      if (focusables.length === 0) return;
      var primero = focusables[0];
      var ultimo = focusables[focusables.length - 1];
      if (evento.shiftKey && document.activeElement === primero) {
        evento.preventDefault();
        ultimo.focus();
      } else if (!evento.shiftKey && document.activeElement === ultimo) {
        evento.preventDefault();
        primero.focus();
      }
    });
  }

  var aperturaAutomatica = document.querySelector("[data-abrir-modal-negacion]");
  if (aperturaAutomatica &&
      aperturaAutomatica.getAttribute("data-abrir-modal-negacion") === "true") {
    document.addEventListener("DOMContentLoaded", function () {
      abrirNegacion();
    });
  }

  /* ------------------------------------------------------------------ */
  /* Enviar denuncia (crear-denuncia)                                    */
  /* ------------------------------------------------------------------ */
  var complaintForm = document.querySelector(".create-layout");
  if (complaintForm) {
    complaintForm.addEventListener("submit", async function (event) {
      event.preventDefault();
      var button = event.submitter;
      if (!button || !button.matches("[data-submit-complaint]")) {
        button = complaintForm.querySelector("[data-submit-complaint]");
      }
      if (!button) return;

      var category = document.querySelector("[data-complaint-type]");
      var description = document.querySelector("[data-complaint-description]");
      var address = document.querySelector("[data-complaint-location]");
      var automaticAddress = document.querySelector("[data-complaint-auto-location]");
      var errorSelector = "[data-complaint-error]";

      if (!category || !category.value) {
        mostrarError(errorSelector, "Selecciona el tipo de incidente.");
        return;
      }
      if (!description || description.value.trim().length < 1) {
        mostrarError(errorSelector, "Describe el problema antes de enviar.");
        return;
      }
      if (!address || address.value.trim().length < 1) {
        mostrarError(errorSelector, "Escribe la dirección exacta del reporte.");
        return;
      }

      var form = new FormData();
      var reference = document.querySelector("[data-complaint-reference]");
      var latitude = document.querySelector("[data-complaint-latitude]");
      var longitude = document.querySelector("[data-complaint-longitude]");
      var source = document.querySelector("[data-complaint-location-source]");
      var priority = document.querySelector("[data-complaint-priority]");
      var photo = document.querySelector("[data-photo-input]");

      form.append("Categoria", category.value);
      form.append("Descripcion", description.value);
      form.append("Direccion", address.value);
      form.append("DireccionAutomatica", automaticAddress ? automaticAddress.value : "");
      form.append("Referencia", reference ? reference.value : "");
      form.append("Latitud", latitude ? latitude.value : "");
      form.append("Longitud", longitude ? longitude.value : "");
      form.append("CoordenadaAproximada", source ? (source.value !== "gps").toString() : "true");
      form.append("Prioridad", priority ? priority.value : "Común");
      if (photo && photo.files && photo.files[0]) form.append("foto", photo.files[0]);

      var error = document.querySelector(errorSelector);
      if (error) error.hidden = true;
      button.disabled = true;

      try {
        var response = await fetch(window.location.pathname, {
          method: "POST",
          body: form,
          headers: {
            "RequestVerificationToken": token(),
            "X-Requested-With": "XMLHttpRequest"
          },
          credentials: "same-origin"
        });

        if (response.redirected) {
          window.location.assign(response.url);
          return;
        }
        if (response.ok) {
          var datos = await response.json().catch(function () { return null; });
          window.location.assign((datos && datos.url) ? datos.url : "/mis-denuncias");
          return;
        }

        var problem = await response.json().catch(function () { return null; });
        mostrarError(errorSelector, mensajeDeProblem(problem, "No se pudo registrar la denuncia. Revisa los datos e inténtalo nuevamente."));
      } catch (e) {
        mostrarError(errorSelector, "No se pudo conectar con el servidor. Inténtalo nuevamente.");
      } finally {
        button.disabled = false;
      }
    });
  }

  /* ------------------------------------------------------------------ */
  /* Guardar cambios del caso (Admin / Detalle)                          */
  /* ------------------------------------------------------------------ */
  var saveCase = document.querySelector("[data-save-case]");
  if (saveCase) {
    saveCase.addEventListener("click", async function () {
      var status = document.querySelector("[data-admin-case-status]");
      var priority = document.querySelector("[data-admin-case-priority]");
      var department = document.querySelector("[data-admin-case-department]");
      var result = document.querySelector("[data-admin-case-result]");

      if (status && status.value === "Finalizado" && (!result || !result.value.trim())) {
        mostrarError("[data-admin-case-error]",
          "Para finalizar la denuncia debes indicar el resultado de la atención.");
        return;
      }

      var body = new URLSearchParams({
        Estado: status ? status.value : "Recibido",
        Prioridad: priority ? priority.value : "Común",
        Departamento: department ? department.value : "",
        Resultado: result ? result.value : ""
      });

      var error = document.querySelector("[data-admin-case-error]");
      if (error) error.hidden = true;

      saveCase.disabled = true;
      try {
        var response = await fetch(window.location.pathname, {
          method: "POST",
          headers: {
            "Content-Type": "application/x-www-form-urlencoded",
            "RequestVerificationToken": token()
          },
          body: body.toString(),
          credentials: "same-origin"
        });

        if (response.redirected || response.ok) {
          window.location.assign(response.url || window.location.pathname);
          return;
        }

        var problem = await response.json().catch(function () { return null; });
        mostrarError("[data-admin-case-error]",
          mensajeDeProblem(problem, "No se pudieron guardar los cambios."));
      } catch (e) {
        mostrarError("[data-admin-case-error]",
          "No se pudo conectar con el servidor. Inténtalo nuevamente.");
      } finally {
        saveCase.disabled = false;
      }
    });
  }

  /* ------------------------------------------------------------------ */
  /* Derivar denuncia (Admin / Detalle)                                  */
  /* ------------------------------------------------------------------ */
  var deriveCase = document.querySelector("[data-derive-case]");
  if (deriveCase) {
    deriveCase.addEventListener("click", async function () {
      var department = document.querySelector("[data-admin-case-department]");
      var valor = department ? department.value : "";
      if (!valor) {
        mostrarError("[data-admin-case-error]", "Selecciona el departamento de destino antes de derivar.");
        return;
      }

      var error = document.querySelector("[data-admin-case-error]");
      if (error) error.hidden = true;

      var body = new URLSearchParams({ departamento: valor });
      var base = window.location.pathname.replace(/\/$/, "");
      deriveCase.disabled = true;
      try {
        var response = await fetch(base + "/derivar", {
          method: "POST",
          headers: {
            "Content-Type": "application/x-www-form-urlencoded",
            "RequestVerificationToken": token()
          },
          body: body.toString(),
          credentials: "same-origin"
        });

        if (response.redirected || response.ok) {
          window.location.assign(response.url || window.location.pathname);
          return;
        }

        var problem = await response.json().catch(function () { return null; });
        mostrarError("[data-admin-case-error]",
          mensajeDeProblem(problem, "No se pudo derivar la denuncia."));
      } catch (e) {
        mostrarError("[data-admin-case-error]",
          "No se pudo conectar con el servidor. Inténtalo nuevamente.");
      } finally {
        deriveCase.disabled = false;
      }
    });
  }

  /* ------------------------------------------------------------------ */
  /* Vista lista / tarjetas (Admin / Panel de control)                   */
  /* ------------------------------------------------------------------ */
  var adminTable = document.querySelector("[data-admin-table]");
  var viewButtons = document.querySelectorAll(".view-toggle [data-view]");
  if (adminTable && viewButtons.length) {
    viewButtons.forEach(function (boton) {
      boton.addEventListener("click", function () {
        viewButtons.forEach(function (otro) { otro.classList.remove("active"); });
        boton.classList.add("active");
        adminTable.classList.toggle("card-view",
          boton.getAttribute("data-view") === "cards");
      });
    });
  }
})();
