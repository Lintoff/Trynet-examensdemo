

(function () {
  "use strict";

  var GAP = 8;      // mellan knappen och bubblan
  var MARGIN = 16;  // mellan bubblan och fönstrets kant

  document.querySelectorAll(".help-btn[aria-controls]").forEach(function (button) {
    var panel = document.getElementById(button.getAttribute("aria-controls"));
    if (!panel) return;

    function place() {
      var r = button.getBoundingClientRect();
      var below = window.innerHeight - r.bottom - GAP - MARGIN;
      var above = r.top - GAP - MARGIN;
      var wanted = Math.min(panel.scrollHeight + 4, window.innerHeight * 0.6);
      var up = below < wanted && above > below;
      panel.style.maxHeight = Math.max(120, Math.min(window.innerHeight * 0.6, up ? above : below)) + "px";
      panel.style.top = up ? "auto" : (r.bottom + GAP) + "px";
      panel.style.bottom = up ? (window.innerHeight - r.top + GAP) + "px" : "auto";
      panel.style.right = Math.max(MARGIN, window.innerWidth - r.right) + "px";
    }

    function setOpen(open) {
      panel.hidden = !open;
      button.setAttribute("aria-expanded", open ? "true" : "false");
      if (open) {
        panel.style.maxHeight = "none";
        place();
        panel.scrollTop = 0;
      }
    }

    button.addEventListener("click", function () { setOpen(panel.hidden); });
    document.addEventListener("click", function (ev) {
      if (!panel.hidden && !panel.contains(ev.target) && !button.contains(ev.target)) setOpen(false);
    });
    document.addEventListener("keydown", function (ev) {
      if (ev.key === "Escape" && !panel.hidden) { setOpen(false); button.focus(); }
    });

    window.addEventListener("scroll", function () { if (!panel.hidden) place(); }, { passive: true });
    window.addEventListener("resize", function () { if (!panel.hidden) place(); });
  });
})();
