(function () {
  "use strict";

  try {
    if (localStorage.getItem("das-theme") === "dark") {
      document.documentElement.setAttribute("data-theme", "dark");
    }
  } catch (error) {
    // Theme persistence is optional when browser storage is unavailable.
  }
})();
