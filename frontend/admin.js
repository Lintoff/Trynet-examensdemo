

(function () {
  "use strict";

  var state = {
    terms: [],
  };

  var searchInput = document.getElementById("vocabSearch");
  var exportBtn = document.getElementById("exportBtn");
  var statusEl = document.getElementById("statusMessage");
  var forbiddenEl = document.getElementById("forbiddenMessage");
  var contentEl = document.getElementById("adminContent");
  var listEl = document.getElementById("vocabList");
  var addForm = document.getElementById("addTermForm");
  var newTermNameInput = document.getElementById("newTermName");
  var newTermCaseSensitiveInput = document.getElementById("newTermCaseSensitive");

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
    AdminPanel.setCount("kompetenslista", null);
  }

  async function readErrorMessage(res) {
    return (await AdminPanel.readError(res)).message;
  }

  async function showError(prefix, res) {
    showStatus(AdminPanel.errorContent(prefix, await AdminPanel.readError(res), function (id) { list.revealId(id); }), true);
  }

  function matchesSearch(term, query) {
    if (!query) return true;
    var q = query.toLowerCase();
    if (term.name.toLowerCase().indexOf(q) !== -1) return true;
    return term.synonyms.some(function (s) { return s.name.toLowerCase().indexOf(q) !== -1; });
  }

  function cell(tag, className, text) {
    var c = document.createElement(tag);
    if (className) c.className = className;
    if (text !== undefined) c.textContent = text;
    return c;
  }

  function nameNode(term) {
    var frag = document.createDocumentFragment();
    frag.appendChild(document.createTextNode(term.name));
    if (term.caseSensitive) {
      var mark = cell("span", "al-mark", "Aa");
      mark.title = "Skiftlägeskänslig";
      mark.setAttribute("aria-hidden", "true");
      frag.appendChild(mark);
      frag.appendChild(cell("span", "sr-only", " (skiftlägeskänslig)"));
    }
    return frag;
  }

  var list = AdminPanel.createList({
    container: listEl,
    query: function () { return searchInput.value; },
    clearQuery: function () { searchInput.value = ""; },
    matches: matchesSearch,
    nameNode: nameNode,
    canDelete: function () { return true; },
    onDelete: deleteTerm,
    buildBody: buildBody,
    emptyText: "Inga termer matchar sökningen.",
  });

  async function loadAndRender() {
    var res = await fetch("/admin/vocabulary");
    if (res.status === 403) {
      showForbidden();
      return;
    }
    if (!res.ok) {
      showStatus("Kunde inte läsa vokabulären: " + await readErrorMessage(res), true);
      return;
    }

    state.terms = await res.json();
    forbiddenEl.hidden = true;
    contentEl.hidden = false;
    AdminPanel.setCount("kompetenslista", state.terms.length);
    list.setItems(state.terms);
  }

  function renderList() {
    list.render();
  }

  function buildBody(term, focusName) {
    var formSlot = cell("div", "al-form-slot");
    var body = AdminPanel.rowBody(term, formSlot,
      AdminPanel.synonymEditor(term, function (name) { addSynonym(term, name); }, function (syn) { removeSynonym(term, syn); },
        function (syn) { promoteSynonym(term, syn); }));
    body.insertBefore(buildMergeForm(term), body.lastChild);
    loadRenameForm(term, formSlot, focusName);
    return body;
  }

  function buildMergeForm(term) {
    var form = cell("form", "al-syn-add al-merge");
    var input = cell("input", "al-syn-input al-merge-input");
    input.type = "text";
    input.placeholder = "Välj kompetens…";
    input.setAttribute("aria-label", "Kompetens som slås ihop med " + term.name + " och blir synonym till den");
    var options = document.createElement("datalist");
    options.id = "mergeOptions-" + term.id;
    state.terms.forEach(function (t) {
      if (t.id === term.id) return;
      var o = document.createElement("option");
      o.value = t.name;
      options.appendChild(o);
    });
    input.setAttribute("list", options.id);
    var btn = cell("button", "btn-refresh", "Slå ihop med…");
    btn.type = "submit";
    form.appendChild(cell("span", "al-label", "Slå ihop"));
    form.appendChild(input);
    form.appendChild(options);
    form.appendChild(btn);
    form.addEventListener("submit", function (ev) {
      ev.preventDefault();
      var name = input.value.trim().toLowerCase();
      if (!name) return;
      var source = state.terms.filter(function (t) { return t.id !== term.id && t.name.toLowerCase() === name; })[0];
      if (!source) {
        showErrorDialog("Välj en av kompetenserna i listan.");
        return;
      }
      openMergePreview(term, source.id);
    });
    return form;
  }

  function countText(count, one, many) {
    return count + " " + (count === 1 ? one : many);
  }

  async function openMergePreview(target, sourceId) {
    var res = await fetch("/admin/vocabulary/terms/" + target.id + "/merge/preview", {
      method: "POST",
      headers: { "Content-Type": "application/json", "X-Trynet-Request": "1" },
      body: JSON.stringify({ sourceId: sourceId }),
    });
    if (res.status === 403) {
      showForbidden();
      return;
    }
    if (!res.ok) {
      showErrorDialog("Kan inte slå ihop: " + await readErrorMessage(res));
      return;
    }
    var preview = await res.json();

    var dialog = document.createElement("dialog");
    dialog.className = "message-dialog import-dialog";
    var heading = cell("h2", "", "Slå ihop " + preview.sourceName + " med " + preview.targetName);
    heading.id = "mergeDialogTitle";
    dialog.setAttribute("aria-labelledby", heading.id);
    dialog.appendChild(heading);
    var body = cell("div", "import-body");
    body.appendChild(cell("p", "", "”" + preview.sourceName + "” tas bort och blir en synonym till ”" + preview.targetName
      + "”. Inget sparas förrän du bekräftar."));
    var profiles = [];
    if (preview.profilesMoved) {
      profiles.push(countText(preview.profilesMoved, "profil", "profiler") + " får ”" + preview.targetName + "” i stället för ”"
        + preview.sourceName + "”.");
    }
    if (preview.profilesWithBoth) {
      profiles.push(countText(preview.profilesWithBoth, "profil", "profiler") + " har redan båda och behåller ”"
        + preview.targetName + "”.");
    }
    body.appendChild(cell("p", "", profiles.length ? profiles.join(" ") : "Ingen profil har ”" + preview.sourceName + "”."));
    group(body, "Synonymer som följer med", preview.synonymsAdded);
    if (preview.synonymsLost.length) {
      group(body, "Synonymer som försvinner, eftersom ”" + preview.targetName + "” redan har dem", preview.synonymsLost);
    } else {
      body.appendChild(cell("p", "", "Inga synonymer försvinner."));
    }
    dialog.appendChild(body);

    var error = cell("p", "grymta-error");
    error.hidden = true;
    error.setAttribute("role", "alert");
    var actions = cell("div", "grymta-actions");
    var confirm = cell("button", "btn-run", "Slå ihop");
    confirm.type = "button";
    var cancel = cell("button", "btn-refresh", "Avbryt");
    cancel.type = "button";
    cancel.addEventListener("click", function () { dialog.close(); });
    dialog.addEventListener("close", function () { dialog.remove(); });
    confirm.addEventListener("click", async function () {
      confirm.disabled = true;
      cancel.disabled = true;
      error.hidden = true;
      var message;
      try {
        var mergeRes = await fetch("/admin/vocabulary/terms/" + target.id + "/merge", {
          method: "POST",
          headers: { "Content-Type": "application/json", "X-Trynet-Request": "1" },
          body: JSON.stringify({ sourceId: sourceId, fingerprint: preview.fingerprint }),
        });
        if (mergeRes.ok) {
          dialog.close();
          await loadAndRender();
          list.revealId(target.id);
          showStatus("”" + preview.sourceName + "” är ihopslagen med ”" + preview.targetName + "”.");
          return;
        }
        message = mergeRes.status === 403 ? "Bara admin kan slå ihop kompetenser." : await readErrorMessage(mergeRes);
      } catch (err) {
        message = "Sammanslagningen kunde inte skickas: " + err.message;
      }
      error.textContent = message;
      error.hidden = false;
      cancel.disabled = false;
      cancel.textContent = "Stäng";
    });
    actions.appendChild(confirm);
    actions.appendChild(cancel);
    dialog.appendChild(error);
    dialog.appendChild(actions);
    document.body.appendChild(dialog);
    dialog.showModal();
    cancel.focus();
  }

  async function moveSynonymHere(term, synonymId) {
    var res = await fetch("/admin/vocabulary/terms/" + term.id + "/synonyms/move-here", {
      method: "POST",
      headers: { "Content-Type": "application/json", "X-Trynet-Request": "1" },
      body: JSON.stringify({ synonymId: synonymId }),
    });
    if (res.status === 403) {
      showForbidden();
      return;
    }
    if (!res.ok) {
      showErrorDialog("Kunde inte flytta synonymen: " + await readErrorMessage(res));
      return;
    }
    showStatus(null);
    await loadAndRender();
    list.focusInOpen(".al-syn-input");
  }

  async function promoteSynonym(term, syn) {
    if (!window.confirm("Gör ”" + syn.name + "” till en egen kompetens? Profilerna som har ”" + term.name + "” behåller den.")) {
      return;
    }
    var res = await fetch("/admin/vocabulary/terms/" + term.id + "/synonyms/" + syn.id + "/promote", {
      method: "POST",
      headers: { "X-Trynet-Request": "1" },
    });
    if (res.status === 403) {
      showForbidden();
      return;
    }
    if (!res.ok) {
      await showError("Kunde inte göra synonymen till egen kompetens: ", res);
      return;
    }
    var created = await res.json();
    await loadAndRender();
    list.revealId(created.id);
    showStatus("”" + created.name + "” är en egen kompetens. Profilerna har kvar ”" + term.name + "”.");
  }

  async function loadRenameForm(term, slot, focusName) {
    var usageRes = await fetch("/admin/vocabulary/terms/" + term.id + "/usage");
    if (usageRes.status === 403) {
      showForbidden();
      return;
    }
    if (!usageRes.ok) {
      showStatus("Kunde inte hämta användningsantal: " + await readErrorMessage(usageRes), true);
      return;
    }
    var usage = await usageRes.json();
    if (!slot.isConnected) return;
    slot.replaceChildren(buildRenameForm(term, usage));
    if (focusName) slot.querySelector("input[type=text]").focus();
  }

  function buildRenameForm(term, usage) {
    var form = document.createElement("form");
    form.className = "vocab-edit-form";

    var nameInput = document.createElement("input");
    nameInput.type = "text";
    nameInput.value = term.name;
    nameInput.maxLength = 200;
    nameInput.required = true;
    nameInput.setAttribute("aria-label", "Termens namn");
    form.appendChild(nameInput);

    var caseLabel = document.createElement("label");
    caseLabel.className = "vocab-row-case";
    var caseCheckbox = document.createElement("input");
    caseCheckbox.type = "checkbox";
    caseCheckbox.checked = term.caseSensitive;
    caseLabel.appendChild(caseCheckbox);
    caseLabel.appendChild(document.createTextNode("Skiftlägeskänslig"));
    form.appendChild(caseLabel);

    var isUsed = usage.profileCount > 0;
    var keepLabel = document.createElement("label");
    keepLabel.className = "vocab-row-case";
    var keepCheckbox = document.createElement("input");
    keepCheckbox.type = "checkbox";
    keepCheckbox.checked = isUsed;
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

    if (isUsed) {
      var note = document.createElement("span");
      note.className = "vocab-usage-note";
      note.textContent = usage.profileCount + " kandidatprofil(er) använder termen och följer namnbytet automatiskt.";
      form.appendChild(note);
    }

    form.addEventListener("submit", function (ev) {
      ev.preventDefault();
      renameTerm(term, nameInput.value, caseCheckbox.checked, keepCheckbox.checked);
    });

    return form;
  }

  async function renameTerm(term, name, caseSensitive, keepOldNameAsSynonym) {
    var res = await fetch("/admin/vocabulary/terms/" + term.id, {
      method: "PUT",
      headers: { "Content-Type": "application/json", "X-Trynet-Request": "1" },
      body: JSON.stringify({ name: name, caseSensitive: caseSensitive, keepOldNameAsSynonym: keepOldNameAsSynonym }),
    });
    if (res.status === 403) {
      showForbidden();
      return;
    }
    if (!res.ok) {
      await showError("Kunde inte byta namn: ", res);
      return;
    }

    showStatus(null);
    await loadAndRender();
  }

  async function deleteTerm(term) {
    if (!window.confirm('Ta bort termen "' + term.name + '"?')) {
      return;
    }

    var res = await fetch("/admin/vocabulary/terms/" + term.id, { method: "DELETE", headers: { "X-Trynet-Request": "1" } });
    if (res.status === 403) {
      showForbidden();
      return;
    }
    if (res.status === 409) {
      var usage = await res.json();
      showStatus(
        'Kan inte ta bort "' + term.name + '" — ' + usage.profileCount + " kompetensprofil(er) använder termen.",
        true);
      return;
    }
    if (!res.ok) {
      showStatus("Kunde inte ta bort termen: " + await readErrorMessage(res), true);
      return;
    }

    showStatus(null);
    await loadAndRender();
  }

  function showErrorDialog(message, prefix, actions) {
    var dialog = document.createElement("dialog");
    dialog.className = "message-dialog";
    dialog.setAttribute("role", "alertdialog");
    var text = cell("p", "");
    if (typeof message === "string") {
      text.textContent = message;
    } else {
      text.appendChild(AdminPanel.errorContent(prefix || "", message, function (id) {
        dialog.close();
        list.revealId(id);
      }));
    }
    text.id = "messageDialogText";
    dialog.setAttribute("aria-labelledby", text.id);
    var ok = cell("button", "btn-run", "OK");
    ok.type = "button";
    ok.addEventListener("click", function () { dialog.close(); });
    dialog.addEventListener("close", function () { dialog.remove(); });
    dialog.appendChild(text);
    var buttons = cell("div", "message-dialog-actions");
    (actions || []).forEach(function (a) {
      var b = cell("button", "btn-refresh", a.label);
      b.type = "button";
      b.addEventListener("click", function () { dialog.close(); a.run(); });
      buttons.appendChild(b);
    });
    buttons.appendChild(ok);
    dialog.appendChild(buttons);
    document.body.appendChild(dialog);
    dialog.showModal();
    ok.focus();
  }

  async function addSynonym(term, name) {
    var res = await fetch("/admin/vocabulary/terms/" + term.id + "/synonyms", {
      method: "POST",
      headers: { "Content-Type": "application/json", "X-Trynet-Request": "1" },
      body: JSON.stringify({ name: name }),
    });
    if (res.status === 403) {
      showForbidden();
      return;
    }
    if (!res.ok) {

      var error = await AdminPanel.readError(res);
      var actions = [];
      if (error.existingId && error.existingId !== term.id) {
        actions.push(error.existingSynonymId
          ? { label: "Flytta synonymen hit", run: function () { moveSynonymHere(term, error.existingSynonymId); } }
          : { label: "Slå ihop", run: function () { openMergePreview(term, error.existingId); } });
      }
      showErrorDialog(error, "Kunde inte lägga till synonymen: ", actions);
      return;
    }

    showStatus(null);
    await loadAndRender();
    list.focusInOpen(".al-syn-input");
  }

  async function removeSynonym(term, syn) {
    if (!window.confirm('Ta bort synonymen "' + syn.name + '"?')) {
      return;
    }

    var res = await fetch("/admin/vocabulary/terms/" + term.id + "/synonyms/" + syn.id, { method: "DELETE", headers: { "X-Trynet-Request": "1" } });
    if (res.status === 403) {
      showForbidden();
      return;
    }
    if (!res.ok) {
      showStatus("Kunde inte ta bort synonymen: " + await readErrorMessage(res), true);
      return;
    }

    showStatus(null);
    await loadAndRender();
  }

  addForm.addEventListener("submit", async function (ev) {
    ev.preventDefault();
    var name = newTermNameInput.value.trim();
    if (!name) {
      return;
    }

    var res = await fetch("/admin/vocabulary/terms", {
      method: "POST",
      headers: { "Content-Type": "application/json", "X-Trynet-Request": "1" },
      body: JSON.stringify({ name: name, caseSensitive: newTermCaseSensitiveInput.checked }),
    });
    if (res.status === 403) {
      showForbidden();
      return;
    }
    if (!res.ok) {
      await showError("Kunde inte lägga till termen: ", res);
      return;
    }

    newTermNameInput.value = "";
    newTermCaseSensitiveInput.checked = false;
    showStatus(null);
    await loadAndRender();
    list.reveal(name);
  });

  searchInput.addEventListener("input", renderList);

  exportBtn.addEventListener("click", function () {
    window.location.href = "/admin/vocabulary/export";
  });

  var importBtn = document.getElementById("importBtn");
  var importFile = document.getElementById("importFile");
  var lastImportEl = document.getElementById("lastImport");
  var MONTHS = ["jan", "feb", "mars", "april", "maj", "juni", "juli", "aug", "sep", "okt", "nov", "dec"];

  function plural(count, one, many) {
    return count + " " + (count === 1 ? one : many);
  }

  function candidates(count) {
    return plural(count, "kandidat", "kandidater");
  }

  function summaryText(s) {
    var parts = [];
    if (s.added) parts.push(plural(s.added, "ny", "nya"));
    if (s.renamed) parts.push(plural(s.renamed, "namnbyte", "namnbyten"));
    if (s.merged) parts.push(plural(s.merged, "sammanslagen", "sammanslagna"));
    if (s.removed) parts.push(plural(s.removed, "borttagen", "borttagna"));
    if (s.synonymsAdded) parts.push(plural(s.synonymsAdded, "tillagd synonym", "tillagda synonymer"));
    if (s.synonymsRemoved) parts.push(plural(s.synonymsRemoved, "borttagen synonym", "borttagna synonymer"));
    return parts.join(", ");
  }

  function showLastImport(s) {
    if (!s) {
      lastImportEl.textContent = "";
      return;
    }
    var d = new Date(s.importedAt);
    var date = isNaN(d.getTime()) ? "" : d.getDate() + " " + MONTHS[d.getMonth()] + " " + d.getFullYear();
    var counts = summaryText(s);
    lastImportEl.textContent = "Senaste import: " + date + (s.importedBy ? " av " + s.importedBy : "") + (counts ? " – " + counts : "");
  }

  async function loadLastImport() {
    var res = await fetch("/admin/vocabulary/import/latest");
    showLastImport(res.status === 200 ? await res.json() : null);
  }

  function group(parent, title, items) {
    if (items.length === 0) return;
    parent.appendChild(cell("h3", "", title + " (" + items.length + ")"));
    var list = document.createElement("ul");
    items.forEach(function (item) {
      var li = document.createElement("li");
      if (typeof item === "string") li.textContent = item; else li.appendChild(item);
      list.appendChild(li);
    });
    parent.appendChild(list);
  }

  function showImportDialog(file, preview) {
    var dialog = document.createElement("dialog");
    dialog.className = "message-dialog import-dialog";
    var heading = cell("h2", "", preview.errors.length ? "Filen innehåller fel" : "Förhandsvisning av importen");
    heading.id = "importDialogTitle";
    dialog.setAttribute("aria-labelledby", heading.id);
    dialog.appendChild(heading);
    var body = cell("div", "import-body");
    dialog.appendChild(body);
    var error = cell("p", "grymta-error");
    error.hidden = true;
    error.setAttribute("role", "alert");
    var actions = cell("div", "grymta-actions");
    var cancel = cell("button", "btn-refresh", preview.errors.length ? "Stäng" : "Avbryt");
    cancel.type = "button";
    cancel.addEventListener("click", function () { dialog.close(); });
    dialog.addEventListener("close", function () { dialog.remove(); });

    if (preview.errors.length) {
      body.appendChild(cell("p", "", "Ingenting har sparats. Rätta filen och välj den igen."));
      group(body, "Fel", preview.errors);
      actions.appendChild(cancel);
    } else {
      var checkboxes = [];
      var hasChanges = preview.added.length + preview.renamed.length + preview.caseChanged.length
        + preview.synonymChanges.length + preview.merged.length > 0;
      body.appendChild(cell("p", "", hasChanges
        ? "Inget sparas förrän du bekräftar."
        : "Filen ändrar ingenting i kompetenslistan."));
      group(body, "Nya kompetenser", preview.added);
      group(body, "Namnbyten", preview.renamed.map(function (r) { return r.oldName + " → " + r.newName; }));
      group(body, "Slås ihop", preview.merged.map(function (m) {
        return m.name + " slås ihop med " + m.intoName + " (" + candidates(m.candidateCount) + " flyttas)"
          + (m.lostSynonyms.length ? ". Synonymer som försvinner: " + m.lostSynonyms.join(", ") : "");
      }));
      group(body, "Ändrat skiftlägesval", preview.caseChanged.map(function (c) {
        return c.name + ": " + (c.caseSensitive ? "skiftlägeskänslig" : "inte skiftlägeskänslig");
      }));
      group(body, "Ändrade synonymer", preview.synonymChanges.map(function (c) {
        var parts = [];
        if (c.added.length) parts.push("tillagda: " + c.added.join(", "));
        if (c.removed.length) parts.push("borttagna: " + c.removed.join(", "));
        return c.name + " – " + parts.join("; ");
      }));
      group(body, "Saknas i filen", preview.missing.map(function (m) {
        var label = document.createElement("label");
        label.className = "import-remove";
        var box = document.createElement("input");
        box.type = "checkbox";
        box.value = m.id;
        box.addEventListener("change", updateConfirm);
        checkboxes.push(box);
        label.appendChild(box);
        label.appendChild(document.createTextNode("Ta bort " + m.name + (m.candidateCount
          ? " (" + candidates(m.candidateCount) + " förlorar kompetensen)"
          : " (ingen kandidat har den)")));
        return label;
      }));
      if (preview.missing.length) {
        body.appendChild(cell("p", "vocab-usage-note", "Kompetenser som saknas i filen står kvar om du inte kryssar för dem."));
      }

      var confirm = cell("button", "btn-run", "Bekräfta import");
      confirm.type = "button";
      function updateConfirm() {
        confirm.disabled = !hasChanges && !checkboxes.some(function (b) { return b.checked; });
      }
      updateConfirm();
      confirm.addEventListener("click", async function () {
        confirm.disabled = true;
        cancel.disabled = true;
        error.hidden = true;
        var message = null;
        try {
          var res = await fetch("/admin/vocabulary/import", {
            method: "POST",
            headers: { "Content-Type": "application/json", "X-Trynet-Request": "1" },
            body: JSON.stringify({
              file: file,
              removeTermIds: checkboxes.filter(function (b) { return b.checked; }).map(function (b) { return b.value; }),
              fingerprint: preview.fingerprint,
            }),
          });
          if (res.ok) {
            var summary = await res.json();
            dialog.close();
            showStatus("Importen är sparad: " + summaryText(summary) + ".");
            showLastImport(summary);
            await loadAndRender();
            return;
          }
          message = res.status === 403 ? "Bara superadmin kan importera."
            : res.status === 400 ? "Filen innehåller fel. Ingenting sparades. Välj filen igen för att se felen."
            : await readErrorMessage(res);
        } catch (err) {
          message = "Importen kunde inte skickas: " + err.message;
        }
        error.textContent = message;
        error.hidden = false;
        cancel.disabled = false;
        cancel.textContent = "Stäng";
      });
      actions.appendChild(confirm);
      actions.appendChild(cancel);
    }

    dialog.appendChild(error);
    dialog.appendChild(actions);
    document.body.appendChild(dialog);
    dialog.showModal();
    cancel.focus();
  }

  importBtn.addEventListener("click", function () { importFile.click(); });

  importFile.addEventListener("change", async function () {
    var chosen = importFile.files[0];
    importFile.value = "";
    if (!chosen) return;

    var file;
    try {
      file = JSON.parse(await chosen.text());
    } catch (err) {
      showErrorDialog("Filen går inte att läsa som JSON. Ingenting har sparats.");
      return;
    }

    try {
      var res = await fetch("/admin/vocabulary/import/preview", {
        method: "POST",
        headers: { "Content-Type": "application/json", "X-Trynet-Request": "1" },
        body: JSON.stringify(file),
      });
      if (res.status === 403) {
        showErrorDialog("Bara superadmin kan importera.");
        return;
      }
      if (!res.ok) {
        showErrorDialog("Kunde inte förhandsvisa importen: " + await readErrorMessage(res));
        return;
      }
      showImportDialog(file, await res.json());
    } catch (err) {
      showErrorDialog("Kunde inte förhandsvisa importen: " + err.message);
    }
  });

  loadLastImport().catch(function () { showLastImport(null); });

  loadAndRender().catch(function (err) {
    showStatus("Kunde inte läsa vokabulären: " + err.message, true);
  });
})();
