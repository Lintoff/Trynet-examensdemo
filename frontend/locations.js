

(function () {
  "use strict";

  var state = { counties: [], locations: [] };

  var searchInput = document.getElementById("locationAdminSearch");
  var exportBtn = document.getElementById("locationExportBtn");
  var statusEl = document.getElementById("locationStatusMessage");
  var forbiddenEl = document.getElementById("locationForbiddenMessage");
  var contentEl = document.getElementById("locationContent");
  var listEl = document.getElementById("locationList");
  var addForm = document.getElementById("addLocationForm");
  var newNameInput = document.getElementById("newLocationName");
  var newCountySelect = document.getElementById("newLocationCounty");
  var unrecognizedEl = document.getElementById("unrecognizedLocations");
  var unrecognizedSummary = document.getElementById("unrecognizedSummary");
  var unrecognizedList = document.getElementById("unrecognizedList");
  if (!listEl) return;
  var NO_COUNTY = "";

  function showStatus(message, isError) {
    if (!message) { statusEl.hidden = true; return; }
    if (forbiddenEl.hidden) contentEl.hidden = false;
    statusEl.hidden = false;
    if (typeof message === "string") statusEl.textContent = message; else statusEl.replaceChildren(message);
    statusEl.className = "status-message" + (isError ? " error" : "");
  }

  function showForbidden() {
    forbiddenEl.hidden = false;
    contentEl.hidden = true;
    AdminPanel.setCount("ortlista", null);
  }

  async function readErrorMessage(res) {
    return (await AdminPanel.readError(res)).message;
  }

  async function showError(prefix, res) {
    showStatus(AdminPanel.errorContent(prefix, await AdminPanel.readError(res), function (id) { list.revealId(id); }), true);
  }

  function matchesSearch(location, query) {
    if (!query) return true;
    var q = query.toLowerCase();
    if (location.name.toLowerCase().indexOf(q) !== -1) return true;
    return location.synonyms.some(function (s) { return s.name.toLowerCase().indexOf(q) !== -1; });
  }

  function fillCountySelect(select, selected) {
    select.innerHTML = "";
    var none = document.createElement("option");
    none.value = NO_COUNTY;
    none.textContent = "Inget län";
    select.appendChild(none);
    state.counties.forEach(function (county) {
      var option = document.createElement("option");
      option.value = county.id;
      option.textContent = county.name;
      option.selected = county.id === selected;
      select.appendChild(option);
    });
  }

  function cell(tag, className, text) {
    var c = document.createElement(tag);
    if (className) c.className = className;
    if (text !== undefined) c.textContent = text;
    return c;
  }

  function nameNode(location) {
    var frag = document.createDocumentFragment();
    frag.appendChild(document.createTextNode(location.name));
    if (location.kind === "county") {
      frag.appendChild(document.createTextNode(" "));
      frag.appendChild(cell("span", "al-mark", "län"));
    }
    return frag;
  }

  var list = AdminPanel.createList({
    container: listEl,
    query: function () { return searchInput.value; },
    clearQuery: function () { searchInput.value = ""; },
    matches: matchesSearch,
    groupOf: function (location) { return location.group; },
    nameNode: nameNode,
    canDelete: function (location) { return location.kind === "place"; },
    onDelete: deleteLocation,
    buildBody: function (location, focusName) {
      var body = AdminPanel.rowBody(location, buildEditForm(location), AdminPanel.synonymEditor(location,
        function (name) { addSynonym(location, name); }, function (syn) { removeSynonym(location, syn); }));
      if (focusName) setTimeout(function () { body.querySelector("input[type=text]").focus(); });
      return body;
    },
    emptyText: "Inga orter matchar sökningen.",
  });

  async function loadAndRender() {
    var res = await fetch("/admin/locations");
    if (res.status === 403) { showForbidden(); return; }
    if (!res.ok) { showStatus("Kunde inte läsa ortlistan: " + await readErrorMessage(res), true); return; }

    var body = await res.json();
    state.counties = body.counties;
    state.locations = body.locations;
    forbiddenEl.hidden = true;
    contentEl.hidden = false;
    AdminPanel.setCount("ortlista", state.locations.length);
    if (!newCountySelect.options.length) fillCountySelect(newCountySelect, NO_COUNTY);
    list.setItems(state.locations);
    loadUnrecognized();
  }

  async function loadUnrecognized() {
    var res = await fetch("/admin/locations/unrecognized", { cache: "no-store" });
    if (!res.ok) { unrecognizedEl.hidden = true; return; }
    var body = await res.json();
    unrecognizedList.replaceChildren();
    if (!body.texts.length) { unrecognizedEl.hidden = true; return; }
    unrecognizedSummary.textContent = "Orter som inte känns igen (" + body.assignmentCount + " uppdrag)";
    body.texts.forEach(function (t) {
      var li = document.createElement("li");
      li.textContent = t.count > 1 ? t.text + " (" + t.count + ")" : t.text;
      unrecognizedList.appendChild(li);
    });
    unrecognizedEl.hidden = false;
  }

  function buildEditForm(location) {
    var form = document.createElement("form");
    form.className = "vocab-edit-form";

    var nameInput = document.createElement("input");
    nameInput.type = "text";
    nameInput.value = location.name;
    nameInput.maxLength = 200;
    nameInput.required = true;
    nameInput.setAttribute("aria-label", "Ortens namn");
    form.appendChild(nameInput);

    var countySelect = null;
    if (location.kind === "place") {
      countySelect = document.createElement("select");
      countySelect.setAttribute("aria-label", "Län");
      fillCountySelect(countySelect, location.countyId || NO_COUNTY);
      form.appendChild(countySelect);
    }

    var keepLabel = document.createElement("label");
    keepLabel.className = "vocab-row-case";
    var keepCheckbox = document.createElement("input");
    keepCheckbox.type = "checkbox";
    keepLabel.appendChild(keepCheckbox);
    keepLabel.appendChild(document.createTextNode("Behåll gamla namnet som synonym"));
    form.appendChild(keepLabel);

    var saveBtn = document.createElement("button");
    saveBtn.type = "submit";
    saveBtn.className = "btn-run";
    saveBtn.textContent = "Spara";
    form.appendChild(saveBtn);

    var cancelBtn = document.createElement("button");
    cancelBtn.type = "button";
    cancelBtn.className = "btn-refresh";
    cancelBtn.textContent = "Avbryt";
    cancelBtn.addEventListener("click", function () { list.close(); });
    form.appendChild(cancelBtn);

    form.addEventListener("submit", function (ev) {
      ev.preventDefault();
      send("PUT", "/admin/locations/" + location.id, {
        name: nameInput.value,
        countyId: countySelect && countySelect.value ? countySelect.value : null,
        keepOldNameAsSynonym: keepCheckbox.checked,
      }, "Kunde inte spara orten: ");
    });

    return form;
  }

  async function send(method, url, body, errorPrefix) {
    var options = { method: method, headers: { "X-Trynet-Request": "1" } };
    if (body) {
      options.headers["Content-Type"] = "application/json";
      options.body = JSON.stringify(body);
    }
    var res = await fetch(url, options);
    if (res.status === 403) { showForbidden(); return false; }
    if (!res.ok) { await showError(errorPrefix, res); return false; }
    showStatus(null);
    await loadAndRender();
    return true;
  }

  async function deleteLocation(location) {
    if (!window.confirm('Ta bort orten "' + location.name + '"? Uppdragen med den orten hamnar under Annan ort i filtret.')) return;
    await send("DELETE", "/admin/locations/" + location.id, null, "Kunde inte ta bort orten: ");
  }

  async function addSynonym(location, name) {
    if (await send("POST", "/admin/locations/" + location.id + "/synonyms", { name: name }, "Kunde inte lägga till synonymen: ")) {
      list.focusInOpen(".al-syn-input");
    }
  }

  async function removeSynonym(location, syn) {
    if (!window.confirm('Ta bort synonymen "' + syn.name + '"?')) return;
    await send("DELETE", "/admin/locations/" + location.id + "/synonyms/" + syn.id, null, "Kunde inte ta bort synonymen: ");
  }

  addForm.addEventListener("submit", async function (ev) {
    ev.preventDefault();
    var name = newNameInput.value.trim();
    if (!name) return;
    if (await send("POST", "/admin/locations", { name: name, countyId: newCountySelect.value || null }, "Kunde inte lägga till orten: ")) {
      newNameInput.value = "";
      list.reveal(name);
    }
  });

  searchInput.addEventListener("input", function () { list.render(); });
  exportBtn.addEventListener("click", function () { window.location.href = "/admin/locations/export"; });

  loadAndRender().catch(function (err) { showStatus("Kunde inte läsa ortlistan: " + err.message, true); });
})();
