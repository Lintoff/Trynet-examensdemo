

(function () {
  "use strict";

  var statusEl = document.getElementById("gruntStatus");
  var forbiddenEl = document.getElementById("gruntForbidden");
  var listEl = document.getElementById("gruntList");

  var MONTHS = ["jan", "feb", "mar", "apr", "maj", "jun", "jul", "aug", "sep", "okt", "nov", "dec"];

  function el(tag, className, text) {
    var e = document.createElement(tag);
    if (className) e.className = className;
    if (text !== undefined) e.textContent = text;
    return e;
  }

  function formatDate(value) {
    var d = new Date(value);
    if (isNaN(d.getTime())) return "";
    return d.getDate() + " " + MONTHS[d.getMonth()] + (d.getFullYear() === new Date().getFullYear() ? "" : " " + d.getFullYear());
  }

  function showStatus(message, isError) {
    statusEl.hidden = !message;
    statusEl.textContent = message || "";
    statusEl.className = "status-message" + (isError ? " error" : "");
  }

  function buildRow(m) {
    var row = el("div", "grunt-row");
    var head = el("button", "grunt-head");
    head.type = "button";
    head.setAttribute("aria-expanded", "false");
    head.appendChild(el("span", "al-chevron", "▸")).setAttribute("aria-hidden", "true");
    head.appendChild(el("span", "grunt-first", m.text.split("\n")[0]));
    head.appendChild(el("span", "grunt-by", m.writtenBy || ""));
    head.appendChild(el("span", "grunt-date", formatDate(m.createdAt)));
    var body = el("div", "grunt-body");
    body.hidden = true;
    body.appendChild(el("p", "grunt-text", m.text));
    head.addEventListener("click", function () {
      var open = head.getAttribute("aria-expanded") !== "true";
      listEl.querySelectorAll(".grunt-row").forEach(function (r) {
        var isThis = r === row && open;
        r.classList.toggle("open", isThis);
        r.querySelector(".grunt-head").setAttribute("aria-expanded", isThis ? "true" : "false");
        r.querySelector(".grunt-body").hidden = !isThis;
      });
    });
    row.appendChild(head);
    row.appendChild(body);
    return row;
  }

  async function load() {
    var res;
    try {
      res = await fetch("/admin/trynet-feedback", { cache: "no-store" });
    } catch (err) {
      showStatus("Kunde inte hämta meddelandena. Försök igen.", true);
      return;
    }
    if (res.status === 403) {
      forbiddenEl.hidden = false;
      return;
    }
    if (!res.ok) {
      showStatus("Kunde inte hämta meddelandena (HTTP " + res.status + ").", true);
      return;
    }
    var messages = await res.json();
    listEl.replaceChildren.apply(listEl, messages.map(buildRow));
    listEl.hidden = messages.length === 0;
    showStatus(messages.length === 0 ? "Inga meddelanden ännu." : "");
  }

  load();
})();
