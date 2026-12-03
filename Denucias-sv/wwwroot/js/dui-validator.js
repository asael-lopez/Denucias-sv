(function () {
  "use strict";

  function esValido(dui) {
    if (!/^\d{8}-\d$/.test(dui)) return false;
    var pesos = [9, 8, 7, 6, 5, 4, 3, 2];
    var suma = 0;
    for (var i = 0; i < 8; i++) suma += Number(dui.charAt(i)) * pesos[i];
    var verificador = (10 - (suma % 10)) % 10;
    return Number(dui.charAt(9)) === verificador;
  }

  document.querySelectorAll("[data-dui-input]").forEach(function (input) {
    input.addEventListener("blur", function () {
      input.setCustomValidity(esValido(input.value.trim())
        ? ""
        : "El DUI no tiene un dígito verificador válido.");
    });
  });
})();
