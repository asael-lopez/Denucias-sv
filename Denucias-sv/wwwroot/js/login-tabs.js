(function () {
  "use strict";

  function show(name) {
    document.querySelectorAll("[data-panel]").forEach(function (panel) {
      panel.hidden = panel.getAttribute("data-panel") !== name;
    });
    document.querySelectorAll("[data-tab]").forEach(function (tab) {
      tab.classList.toggle("active", tab.getAttribute("data-tab") === name);
    });
  }

  document.querySelectorAll("[data-show-panel]").forEach(function (button) {
    button.addEventListener("click", function () {
      show(button.getAttribute("data-show-panel"));
    });
  });

  var authPage = document.querySelector("[data-login-panel]");
  show(authPage ? authPage.getAttribute("data-login-panel") : "login");
})();
