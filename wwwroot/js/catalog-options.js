(function () {
  "use strict";

  var selects = Array.prototype.slice.call(
    document.querySelectorAll("select[data-catalog-list][data-catalog-endpoint]")
  );
  if (!selects.length) return;

  function showStatus(select, message) {
    var container = select.closest(".field") || select.parentElement;
    if (!container) return;

    var status = container.querySelector("[data-catalog-status]");
    if (!status) {
      status = document.createElement("small");
      status.className = "catalog-options-error";
      status.setAttribute("data-catalog-status", "");
      status.setAttribute("role", "alert");
      container.appendChild(status);
    }

    status.textContent = message;
    status.hidden = !message;
  }

  function readList(payload, name) {
    var list = payload[name];
    if (!Array.isArray(list)) {
      throw new Error("La respuesta de catálogos no incluye una lista válida: " + name + ".");
    }

    return list.map(function (item) {
      var text = item && (item.text || item.Text);
      if (typeof text !== "string" || !text.trim()) {
        throw new Error("La lista de catálogos contiene una opción inválida: " + name + ".");
      }
      var value = item && (item.value || item.Value);
      if (value === undefined || value === null || String(value).trim() === "") {
        throw new Error("La lista de catálogos contiene una opción sin identificador: " + name + ".");
      }
      return { value: String(value), text: text.trim() };
    });
  }

  function updateSelect(select, options) {
    var pendingValue = select.getAttribute("data-catalog-selected");
    var selectedValue = pendingValue === null ? select.value : pendingValue;
    var selectedOption = select.options[select.selectedIndex];
    var selectedText = selectedOption ? selectedOption.textContent.trim() : "";
    var placeholder = Array.prototype.find.call(select.options, function (option) {
      return option.value === "";
    });

    select.replaceChildren();
    if (placeholder) select.appendChild(placeholder.cloneNode(true));

    options.forEach(function (item) {
      var option = document.createElement("option");
      option.value = item.value;
      option.textContent = item.text;
      select.appendChild(option);
    });

    var selectedItem = options.find(function (item) {
      return item.value === selectedValue;
    }) || options.find(function (item) {
      return item.text === selectedValue || item.text === selectedText;
    });
    if (selectedItem) {
      select.value = selectedItem.value;
    } else if (selectedValue) {
      var current = document.createElement("option");
      current.value = selectedValue;
      current.textContent = selectedText || selectedValue;
      current.selected = true;
      select.appendChild(current);
    } else if (placeholder) {
      select.value = "";
    }
    select.removeAttribute("data-catalog-selected");

    select.disabled = options.length === 0 && !selectedValue;
    if (!options.length && !selectedValue && !placeholder) {
      var empty = document.createElement("option");
      empty.value = "";
      empty.textContent = "No hay opciones activas";
      select.appendChild(empty);
    }

    showStatus(select, options.length ? "" : "No hay opciones activas para este campo.");
    select.dispatchEvent(new Event("change", { bubbles: true }));
  }

  var endpoint = selects[0].getAttribute("data-catalog-endpoint");
  fetch(new URL(endpoint, window.location.href).toString(), {
    headers: { Accept: "application/json" },
    credentials: "same-origin",
    cache: "no-store"
  })
    .then(function (response) {
      if (!response.ok) {
        throw new Error("El servicio de catálogos respondió con HTTP " + response.status + ".");
      }
      return response.json();
    })
    .then(function (payload) {
      var lists = {};
      selects.forEach(function (select) {
        var name = select.getAttribute("data-catalog-list");
        if (!Object.prototype.hasOwnProperty.call(lists, name)) {
          lists[name] = readList(payload, name);
        }
      });
      selects.forEach(function (select) {
        updateSelect(select, lists[select.getAttribute("data-catalog-list")]);
      });
    })
    .catch(function (error) {
      console.error("No se pudieron actualizar los catálogos desde el servidor.", error);
      selects.forEach(function (select) {
        showStatus(select, "No se pudieron actualizar las opciones. Se conservan las disponibles; revisa tu conexión o intenta recargar.");
      });
    });
})();
