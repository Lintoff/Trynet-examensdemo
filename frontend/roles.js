

(function () {
  "use strict";

  var state = {
    areas: [],
    roles: [],
  };

  var searchInput = document.getElementById("roleSearch");
  var exportBtn = document.getElementById("roleExportBtn");
  var statusEl = document.getElementById("roleStatusMessage");
  var forbiddenEl = document.getElementById("roleForbiddenMessage");
  var contentEl = document.getElementById("roleContent");
  var listEl = document.getElementById("roleList");
  var addForm = document.getElementById("addRoleForm");
  var newRoleNameInput = document.getElementById("newRoleName");
  var newRoleAreaSelect = document.getElementById("newRoleArea");

  function showStatus(message, isError) {
    if (!message) {
      statusEl.hidden = true;
      return;
    }
    if (forbiddenEl.hidden) contentEl.hidden = false;
    statusEl.hidden = false;
    if (typeof message === "string") statusEl.textContent = message; else statusEl.replaceChildren(message);
    statusEl.className = "status-message" + (isError ? " error" : "");
  }

  function showForbidden() {
    forbiddenEl.hidden = false;
    contentEl.hidden = true;
    AdminPanel.setCount("rollista", null);
  }

  async function readErrorMessage(res) {
    return (await AdminPanel.readError(res)).message;
  }

  async function showError(prefix, res) {
    showStatus(AdminPanel.errorContent(prefix, await AdminPanel.readError(res), function (id) { list.revealId(id); }), true);
  }

  function matchesSearch(role, query) {
    if (!query) return true;
    var q = query.toLowerCase();
    if (role.name.toLowerCase().indexOf(q) !== -1) return true;
    return role.synonyms.some(function (s) { return s.name.toLowerCase().indexOf(q) !== -1; });
  }

  function fillAreaSelect(select, selected) {
    select.innerHTML = "";
    state.areas.forEach(function (area) {
      var option = document.createElement("option");
      option.value = area;
      option.textContent = area;
      option.selected = area === selected;
      select.appendChild(option);
    });
  }

  var list = AdminPanel.createList({
    container: listEl,
    query: function () { return searchInput.value; },
    clearQuery: function () { searchInput.value = ""; },
    matches: matchesSearch,
    groupOf: function (role) { return role.area; },
    nameNode: function (role) { return document.createTextNode(role.name); },
    canDelete: function () { return true; },
    onDelete: deleteRole,
    buildBody: function (role, focusName) {
      var body = AdminPanel.rowBody(role, buildEditForm(role), AdminPanel.synonymEditor(role,
        function (name) { addSynonym(role, name); }, function (syn) { removeSynonym(role, syn); }));
      if (focusName) setTimeout(function () { body.querySelector("input[type=text]").focus(); });
      return body;
    },
    emptyText: "Inga roller matchar sökningen.",
  });

  async function loadAndRender() {
    var res = await fetch("/admin/roles");
    if (res.status === 403) {
      showForbidden();
      return;
    }
    if (!res.ok) {
      showStatus("Kunde inte läsa rollistan: " + await readErrorMessage(res), true);
      return;
    }

    var body = await res.json();
    state.areas = body.areas;
    state.roles = body.roles;
    forbiddenEl.hidden = true;
    contentEl.hidden = false;
    AdminPanel.setCount("rollista", state.roles.length);
    if (!newRoleAreaSelect.options.length) fillAreaSelect(newRoleAreaSelect, state.areas[0]);
    list.setItems(state.roles);
  }

  function buildEditForm(role) {
    var form = document.createElement("form");
    form.className = "vocab-edit-form";

    var nameInput = document.createElement("input");
    nameInput.type = "text";
    nameInput.value = role.name;
    nameInput.maxLength = 200;
    nameInput.required = true;
    nameInput.setAttribute("aria-label", "Rollens namn");
    form.appendChild(nameInput);

    var areaSelect = document.createElement("select");
    areaSelect.setAttribute("aria-label", "Område");
    fillAreaSelect(areaSelect, role.area);
    form.appendChild(areaSelect);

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
      updateRole(role, nameInput.value, areaSelect.value, keepCheckbox.checked);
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
    if (res.status === 403) {
      showForbidden();
      return false;
    }
    if (!res.ok) {
      await showError(errorPrefix, res);
      return false;
    }

    showStatus(null);
    await loadAndRender();
    return true;
  }

  function updateRole(role, name, area, keepOldNameAsSynonym) {
    return send("PUT", "/admin/roles/" + role.id,
      { name: name, area: area, keepOldNameAsSynonym: keepOldNameAsSynonym }, "Kunde inte spara rollen: ");
  }

  async function deleteRole(role) {
    if (!window.confirm('Ta bort rollen "' + role.name + '"? Den försvinner ur marknadsradarn, också bakåt i tiden.')) {
      return;
    }
    await send("DELETE", "/admin/roles/" + role.id, null, "Kunde inte ta bort rollen: ");
  }

  async function addSynonym(role, name) {
    if (await send("POST", "/admin/roles/" + role.id + "/synonyms", { name: name }, "Kunde inte lägga till synonymen: ")) {
      list.focusInOpen(".al-syn-input");
    }
  }

  async function removeSynonym(role, syn) {
    if (!window.confirm('Ta bort synonymen "' + syn.name + '"?')) {
      return;
    }
    await send("DELETE", "/admin/roles/" + role.id + "/synonyms/" + syn.id, null, "Kunde inte ta bort synonymen: ");
  }

  addForm.addEventListener("submit", async function (ev) {
    ev.preventDefault();
    var name = newRoleNameInput.value.trim();
    if (!name) {
      return;
    }

    if (await send("POST", "/admin/roles", { name: name, area: newRoleAreaSelect.value }, "Kunde inte lägga till rollen: ")) {
      newRoleNameInput.value = "";
      list.reveal(name);
    }
  });

  searchInput.addEventListener("input", function () { list.render(); });

  exportBtn.addEventListener("click", function () {
    window.location.href = "/admin/roles/export";
  });

  loadAndRender().catch(function (err) {
    showStatus("Kunde inte läsa rollistan: " + err.message, true);
  });
})();
