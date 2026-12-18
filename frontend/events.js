

(function () {
  "use strict";

  var listEl = document.getElementById("eventsList");
  if (!listEl) return;
  var statusEl = document.getElementById("eventsStatus");
  var forbiddenEl = document.getElementById("eventsForbidden");
  var typeEl = document.getElementById("eventsType");
  var stateEl = document.getElementById("eventsState");

  var MONTHS = ["jan", "feb", "mar", "apr", "maj", "jun", "jul", "aug", "sep", "okt", "nov", "dec"];
  var TYPE_NAMES = { sources: "Källor", mail: "Mejl", ai: "AI", daily: "Dagliga analyser", lists: "Listor och start", other: "Övrigt" };
  var STATE_NAMES = { "new": "Ny", seen: "Sedd", resolved: "Åtgärdad" };
  var openId = null;

  function el(tag, className, text) {
    var e = document.createElement(tag);
    if (className) e.className = className;
    if (text !== undefined) e.textContent = text;
    return e;
  }

  function formatTime(value) {
    var d = new Date(value);
    if (isNaN(d.getTime())) return "";
    var pad = function (n) { return (n < 10 ? "0" : "") + n; };
    return d.getDate() + " " + MONTHS[d.getMonth()] + (d.getFullYear() === new Date().getFullYear() ? "" : " " + d.getFullYear())
      + " " + pad(d.getHours()) + "." + pad(d.getMinutes());
  }

  function times(count) {
    return count === 1 ? "1 gång" : count + " gånger";
  }

  function showStatus(message, isError) {
    statusEl.hidden = !message;
    statusEl.textContent = message || "";
    statusEl.className = "status-message" + (isError ? " error" : "");
  }

  function link(text, href, external) {
    var a = el("a", "", text);
    a.href = href;
    if (external) { a.target = "_blank"; a.rel = "noopener"; }
    return a;
  }

  function line(label, content) {
    var p = el("p", "event-line");
    p.appendChild(el("span", "event-label", label));
    if (typeof content === "string") p.appendChild(document.createTextNode(content)); else p.appendChild(content);
    return p;
  }

  function buildBody(e) {
    var body = el("div", "event-body");
    body.appendChild(line("Typ", TYPE_NAMES[e.category] + (e.level === "error" ? " · fel" : " · varning")));
    body.appendChild(line("Hur ofta", times(e.count) + ", första " + formatTime(e.firstSeenAt) + ", senast " + formatTime(e.lastSeenAt)));
    if (e.assignment) {
      body.appendChild(line("Uppdrag", link(e.assignment.title, "index.html#uppdrag-" + e.assignment.id)));
    }
    if (e.adUrl) {
      body.appendChild(line("Annons", link("Öppna annonsen ↗", e.adUrl, true)));
    }
    if (e.mail) {
      var mail = "Mejl" + (e.mail.senderDomain ? " från " + e.mail.senderDomain : "") + ", " + formatTime(e.mail.receivedAt)
        + (e.mail.subject ? ": ”" + e.mail.subject + "”" : "");
      body.appendChild(line("Mejl", mail));
    }
    if (e.profile) {
      var who = (e.profile.isSubcontractor ? "(UK) " : "") + e.profile.name + " (" + e.profile.consultantId + ")";
      body.appendChild(line("Profil", link(who, "candidates.html#profil-" + encodeURIComponent(e.profile.consultantId))));
    }
    if (e.state !== "new" && e.stateChangedAt) {
      body.appendChild(line("Status", STATE_NAMES[e.state] + (e.stateChangedBy ? " av " + e.stateChangedBy : "") + " " + formatTime(e.stateChangedAt)));
    }

    var actions = el("div", "event-actions");
    function action(text, state, primary) {
      var b = el("button", primary ? "btn-run" : "btn-refresh", text);
      b.type = "button";
      b.addEventListener("click", function () { setState(e, state); });
      actions.appendChild(b);
    }
    if (e.state === "new") action("Markera som sedd", "seen", false);
    if (e.state !== "resolved") action("Åtgärdad", "resolved", true);
    else action("Öppna igen", "new", false);
    body.appendChild(actions);
    return body;
  }

  function buildRow(e) {
    var row = el("div", "event-row event-row--" + e.state + (e.id === openId ? " open" : ""));
    var head = el("button", "event-head");
    head.type = "button";
    head.setAttribute("aria-expanded", String(e.id === openId));
    head.appendChild(el("span", "al-chevron", "▸")).setAttribute("aria-hidden", "true");
    var dot = el("span", "event-dot event-dot--" + e.level);
    dot.title = e.level === "error" ? "Fel" : "Varning";
    head.appendChild(dot);
    head.appendChild(el("span", "sr-only", e.level === "error" ? "Fel: " : "Varning: "));
    head.appendChild(el("span", "event-title", e.title));
    head.appendChild(el("span", "event-count", times(e.count)));
    head.appendChild(el("span", "event-date", formatTime(e.lastSeenAt)));
    head.appendChild(el("span", "event-state event-state--" + e.state, STATE_NAMES[e.state]));
    var body = buildBody(e);
    body.hidden = e.id !== openId;
    head.addEventListener("click", function () {
      openId = openId === e.id ? null : e.id;
      listEl.querySelectorAll(".event-row").forEach(function (r) {
        var isThis = r === row && openId === e.id;
        r.classList.toggle("open", isThis);
        r.querySelector(".event-head").setAttribute("aria-expanded", String(isThis));
        r.querySelector(".event-body").hidden = !isThis;
      });
    });
    row.appendChild(head);
    row.appendChild(body);
    return row;
  }

  async function setState(e, state) {
    var res;
    try {
      res = await fetch("/admin/events/" + e.id + "/state", {
        method: "POST",
        headers: { "Content-Type": "application/json", "X-Trynet-Request": "1" },
        body: JSON.stringify({ state: state }),
      });
    } catch (err) {
      showStatus("Kunde inte spara. Försök igen.", true);
      return;
    }
    if (!res.ok) {
      showStatus("Kunde inte spara (HTTP " + res.status + ").", true);
      return;
    }
    if (state === "resolved") openId = null;
    await load();
  }

  async function load() {
    var params = new URLSearchParams();
    if (typeEl.value) params.set("type", typeEl.value);
    params.set("state", stateEl.value);
    var res;
    try {
      res = await fetch("/admin/events?" + params.toString(), { cache: "no-store" });
    } catch (err) {
      showStatus("Kunde inte hämta händelserna. Försök igen.", true);
      return;
    }
    if (res.status === 403) {
      forbiddenEl.hidden = false;
      listEl.hidden = true;
      return;
    }
    if (!res.ok) {
      showStatus("Kunde inte hämta händelserna (HTTP " + res.status + ").", true);
      return;
    }
    var data = await res.json();

    Array.prototype.forEach.call(typeEl.options, function (o) {
      if (!o.value) return;
      var n = data.openCounts[o.value] || 0;
      o.textContent = TYPE_NAMES[o.value] + (n ? " (" + n + ")" : "");
    });
    var newCount = data.newCount || null;
    AdminPanel.setCount("superadmin", newCount);
    AdminPanel.setCount("handelser", newCount);
    listEl.replaceChildren.apply(listEl, data.items.map(buildRow));
    listEl.hidden = data.items.length === 0;
    showStatus(data.items.length === 0
      ? (stateEl.value === "open" ? "Inga öppna händelser. Allt fungerar som det ska." : "Inga händelser.")
      : "");
  }

  typeEl.addEventListener("change", function () { openId = null; load(); });
  stateEl.addEventListener("change", function () { openId = null; load(); });

  document.addEventListener("trynet:session", function (ev) {
    if (ev.detail && ev.detail.isSuperAdmin) load();
  });
})();
