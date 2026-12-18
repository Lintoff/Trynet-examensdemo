

(function () {
  "use strict";

  var api = null;
  var searches = [];
  var saveBtn = document.getElementById("saveSearchStart");
  var savePanelEl = document.getElementById("saveSearchPanel");
  var listBtn = document.getElementById("searchesToggle");
  var listPanelEl = document.getElementById("searchesPanel");
  var countEl = document.getElementById("searchesCount");
  var listEl = document.getElementById("searchesList");
  var emptyEl = document.getElementById("searchesEmpty");
  var formEl = document.getElementById("saveSearchForm");
  var nameEl = document.getElementById("saveSearchName");
  var previewEl = document.getElementById("saveSearchPreview");
  var errorEl = document.getElementById("saveSearchError");
  var submitBtn = document.getElementById("saveSearchSubmit");
  var cancelBtn = document.getElementById("saveSearchCancel");
  if (!saveBtn || !listBtn) return;

  function label(s) { return s.name || api.describe(s.query); }

  function showError(message) {
    errorEl.textContent = message || "";
    errorEl.hidden = !message;
  }

  function render() {
    countEl.textContent = "(" + searches.length + ")";
    listEl.replaceChildren();
    emptyEl.hidden = searches.length > 0;
    searches.forEach(function (s) {
      var li = document.createElement("li");
      li.className = "searches-item";
      var open = document.createElement("button");
      open.type = "button";
      open.className = "searches-open";
      open.textContent = label(s);
      if (s.name) open.title = api.describe(s.query);
      open.addEventListener("click", function () {
        closeAll();
        api.apply(s.query);
      });
      var remove = document.createElement("button");
      remove.type = "button";
      remove.className = "searches-remove";
      remove.textContent = "🗑";
      remove.title = "Ta bort sökningen";
      remove.setAttribute("aria-label", "Ta bort sökningen " + label(s));
      remove.addEventListener("click", function () { removeSearch(s, remove); });
      li.appendChild(open);
      li.appendChild(remove);
      listEl.appendChild(li);
    });
  }

  function setSaveOpen(open) {
    savePanelEl.hidden = !open;
    saveBtn.setAttribute("aria-expanded", open ? "true" : "false");
    if (!open) return;
    setListOpen(false);
    if (api.onOpen) api.onOpen();
    showError(null);
    nameEl.value = "";
    previewEl.textContent = "Sparar: " + api.describe(api.capture());
    nameEl.focus();
  }

  function setListOpen(open) {
    listPanelEl.hidden = !open;
    listBtn.setAttribute("aria-expanded", open ? "true" : "false");
    if (!open) return;
    setSaveOpen(false);
    if (api.onOpen) api.onOpen();
  }

  function closeAll() {
    setSaveOpen(false);
    setListOpen(false);
  }

  async function load() {
    var response = await fetch("/saved-searches", { cache: "no-store" });
    if (!response.ok) throw new Error("GET /saved-searches gav " + response.status);
    searches = await response.json();
    render();
  }

  async function errorText(response, fallback) {
    try {
      var body = await response.json();
      if (body && body.error) return body.error;
    } catch (_) { /* inget felmeddelande i svaret */ }
    return fallback;
  }

  formEl.addEventListener("submit", async function (ev) {
    ev.preventDefault();
    submitBtn.disabled = true;
    showError(null);
    try {
      var response = await fetch("/saved-searches", {
        method: "POST",
        headers: { "Content-Type": "application/json", "X-Trynet-Request": "1" },
        body: JSON.stringify({ name: nameEl.value.trim() || null, query: api.capture() }),
      });
      if (!response.ok) {
        showError(await errorText(response, "Sökningen kunde inte sparas (" + response.status + ")."));
        return;
      }
      searches.unshift(await response.json());
      render();
      setSaveOpen(false);
      saveBtn.focus();
    } catch (err) {
      showError("Sökningen kunde inte sparas: " + err.message);
    } finally {
      submitBtn.disabled = false;
    }
  });

  async function removeSearch(s, btn) {
    btn.disabled = true;
    try {
      var response = await fetch("/saved-searches/" + encodeURIComponent(s.id), {
        method: "DELETE", headers: { "X-Trynet-Request": "1" },
      });

      if (!response.ok && response.status !== 404) {
        btn.disabled = false;
        return;
      }
      searches = searches.filter(function (x) { return x.id !== s.id; });
      render();
    } catch (err) {
      btn.disabled = false;
    }
  }

  saveBtn.addEventListener("click", function () { if (api) setSaveOpen(savePanelEl.hidden); });
  cancelBtn.addEventListener("click", function () { setSaveOpen(false); saveBtn.focus(); });
  listBtn.addEventListener("click", function () { if (api) setListOpen(listPanelEl.hidden); });
  document.addEventListener("click", function (ev) {
    if (!document.contains(ev.target)) return;
    if (!savePanelEl.hidden && !savePanelEl.contains(ev.target) && !saveBtn.contains(ev.target)) setSaveOpen(false);
    if (!listPanelEl.hidden && !listPanelEl.contains(ev.target) && !listBtn.contains(ev.target)) setListOpen(false);
  });
  document.addEventListener("keydown", function (ev) {
    if (ev.key !== "Escape") return;
    if (!savePanelEl.hidden) { setSaveOpen(false); saveBtn.focus(); }
    if (!listPanelEl.hidden) { setListOpen(false); listBtn.focus(); }
  });

  window.TrynetSavedSearches = {

    init: function (hooks) {
      api = hooks;
      return load();
    },
    close: closeAll,
  };
})();
