

(function () {
  "use strict";

  var MONTHS = ["jan", "feb", "mar", "apr", "maj", "jun", "jul", "aug", "sep", "okt", "nov", "dec"];
  var el = function (id) { return document.getElementById(id); };
  var editing = null, busy = false;

  function make(tag, className, text) {
    var e = document.createElement(tag);
    if (className) e.className = className;
    if (text !== undefined) e.textContent = text;
    return e;
  }

  function pad(n) { return (n < 10 ? "0" : "") + n; }

  function formatTime(value) {
    var d = new Date(value);
    if (isNaN(d.getTime())) return "";
    return d.getDate() + " " + MONTHS[d.getMonth()] + (d.getFullYear() === new Date().getFullYear() ? "" : " " + d.getFullYear()) +
      " kl. " + pad(d.getHours()) + "." + pad(d.getMinutes());
  }

  function formatVersionDate(iso) {
    var m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(iso || "");
    return m ? Number(m[3]) + " " + MONTHS[Number(m[2]) - 1] + " " + m[1] : "";
  }

  function toLocalInput(value) {
    var d = new Date(value);
    return d.getFullYear() + "-" + pad(d.getMonth() + 1) + "-" + pad(d.getDate()) + "T" + pad(d.getHours()) + ":" + pad(d.getMinutes());
  }

  function status(message, isError) {
    el("pushStatus").hidden = !message;
    el("pushStatus").textContent = message || "";
    el("pushStatus").className = "status-message" + (isError ? " error" : "");
  }

  async function request(url, options) {
    var res;
    try { res = await fetch(url, Object.assign({ cache: "no-store" }, options)); }
    catch (_) { throw new Error("Kunde inte nå servern. Försök igen."); }
    if (res.status === 403) { el("pushForbidden").hidden = false; throw new Error(""); }
    var body = await res.json().catch(function () { return null; });
    if (!res.ok) throw new Error(typeof body === "string" ? body : body && body.message || "Åtgärden kunde inte genomföras. Försök igen.");
    return body;
  }

  function later() { return document.querySelector("input[name=pushWhen]:checked").value === "later"; }

  function updateForm() {
    el("pushAt").hidden = !later();
    el("pushAt").required = later();
    el("pushSubmit").textContent = editing ? "Spara" : later() ? "Schemalägg" : "Skicka";
    el("pushCount").textContent = el("pushText").value.length + "/500";
  }

  function openForm(notice) {
    editing = notice || null;
    el("pushForm").hidden = false;
    el("pushNew").hidden = true;
    el("pushText").value = notice ? notice.text : "";
    document.querySelector("input[name=pushWhen][value=" + (notice ? "later" : "now") + "]").checked = true;
    el("pushAt").value = notice ? toLocalInput(notice.publishAt) : "";
    updateForm();
    el("pushText").focus();
  }

  function closeForm() {
    editing = null;
    el("pushForm").hidden = true;
    el("pushNew").hidden = false;
  }

  function shortDate(value) {
    var d = new Date(value);
    if (isNaN(d.getTime())) return "";
    return d.getDate() + " " + MONTHS[d.getMonth()] + (d.getFullYear() === new Date().getFullYear() ? "" : " " + d.getFullYear());
  }

  function setOpen(row, open) {
    el("pushList").querySelectorAll(".push-row").forEach(function (r) {
      var isThis = r === row && open;
      r.classList.toggle("open", isThis);
      r.querySelector(".push-toggle").setAttribute("aria-expanded", isThis ? "true" : "false");
      r.querySelector(".push-body").hidden = !isThis;
    });
  }

  function buildRow(n) {
    var row = make("div", "push-row");
    var head = make("div", "push-head");
    var toggle = make("button", "push-toggle");
    toggle.type = "button";
    toggle.setAttribute("aria-expanded", "false");
    toggle.appendChild(make("span", "al-chevron", "▸")).setAttribute("aria-hidden", "true");
    var label = n.kind === "version" ? "Version " + n.version : n.isPlanned ? "Planerad" : "Utskick";
    toggle.appendChild(make("span", "push-kind" + (n.isPlanned ? " push-kind--planned" : ""), label));
    toggle.appendChild(make("span", "push-first", n.text.split("\n")[0]));
    toggle.appendChild(make("span", "push-date", shortDate(n.publishAt)));
    toggle.addEventListener("click", function () { setOpen(row, toggle.getAttribute("aria-expanded") !== "true"); });
    head.appendChild(toggle);
    var actions = make("span", "al-icons");
    if (n.canEdit) actions.appendChild(AdminPanel.iconButton("edit", "Ändra notisen", function () { if (!busy) openForm(n); }));
    if (n.canDelete) actions.appendChild(AdminPanel.iconButton("delete", "Ta bort notisen", function () { remove(n); }));
    head.appendChild(actions);
    row.appendChild(head);

    var body = make("div", "push-body");
    body.hidden = true;
    body.appendChild(make("p", "push-text", n.text));
    var meta = n.kind === "version"
      ? (n.versionDate ? formatVersionDate(n.versionDate) + " · " : "") + "visas sedan " + formatTime(n.publishAt)
      : (n.isPlanned ? "Visas " : "Visades ") + formatTime(n.publishAt) + (n.createdByName ? " · " + n.createdByName : "");
    body.appendChild(make("p", "push-meta", meta));
    row.appendChild(body);
    return row;
  }

  async function load() {
    try {
      var notices = await request("/admin/notices");
      el("pushList").replaceChildren.apply(el("pushList"), notices.map(buildRow));
      el("pushList").hidden = notices.length === 0;
      if (notices.length === 0) status("Inga notiser ännu.");
    } catch (error) { if (error.message) status(error.message, true); }
  }

  async function remove(n) {
    if (busy) return;
    var question = n.isPlanned ? "Ta bort den planerade notisen? Den visas aldrig." : "Ta bort notisen? Den försvinner för alla.";
    if (!window.confirm(question)) return;
    busy = true;
    try {
      await request("/admin/notices/" + n.id, { method: "DELETE", headers: { "X-Trynet-Request": "1" } });
      status("Notisen är borttagen.");
      await load();
    } catch (error) { if (error.message) status(error.message, true); }
    finally { busy = false; }
  }

  el("pushNew").onclick = function () { if (!busy) openForm(null); };
  el("pushCancel").onclick = closeForm;
  el("pushText").oninput = updateForm;
  document.querySelectorAll("input[name=pushWhen]").forEach(function (r) { r.onchange = updateForm; });
  el("pushForm").addEventListener("submit", async function (event) {
    event.preventDefault();
    if (busy) return;
    var text = el("pushText").value.trim();
    if (!text) { status("Skriv en text till notisen.", true); return; }
    var publishAt = null;
    if (later()) {
      var at = new Date(el("pushAt").value);
      if (isNaN(at.getTime())) { status("Välj datum och klockslag.", true); return; }
      if (at <= new Date()) { status("Välj en tid som inte har passerat, eller Skicka direkt.", true); return; }
      publishAt = at.toISOString();
    }
    busy = true;
    el("pushSubmit").disabled = true;
    try {
      await request(editing ? "/admin/notices/" + editing.id : "/admin/notices", {
        method: editing ? "PUT" : "POST",
        headers: { "Content-Type": "application/json", "X-Trynet-Request": "1" },
        body: JSON.stringify({ text: text, publishAt: publishAt }),
      });
      status(editing ? "Notisen är ändrad." : publishAt ? "Notisen visas " + formatTime(publishAt) + "." : "Notisen är utskickad.");
      closeForm();
      await load();
    } catch (error) { if (error.message) status(error.message, true); }
    finally { busy = false; el("pushSubmit").disabled = false; }
  });

  load();
})();
