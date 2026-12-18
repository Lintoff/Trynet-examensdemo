

window.AdminPanel = (function () {
  "use strict";

  var buttons = document.querySelectorAll(".admin-tabs [data-panel]");
  var panels = document.querySelectorAll("[data-admin-panel]");
  var subButtons = document.querySelectorAll(".admin-subtabs [data-subpanel]");
  var subPanels = document.querySelectorAll("[data-superadmin-panel]");

  var SUBPANELS = ["handelser", "ai-feedback", "grymtningar", "pushnotiser"];

  function show(hash) {
    var parts = hash.split("/");
    var name = parts[0];
    var sub = parts[1];
    if (SUBPANELS.indexOf(name) !== -1) { sub = name; name = "superadmin"; }
    var found = Array.prototype.some.call(panels, function (p) { return p.id === name; });
    if (!found) name = "kompetenslista";
    panels.forEach(function (p) { p.hidden = p.id !== name; });
    buttons.forEach(function (b) { b.setAttribute("aria-pressed", String(b.dataset.panel === name)); });
    if (name === "superadmin") {
      if (SUBPANELS.indexOf(sub) === -1) sub = SUBPANELS[0];
      subPanels.forEach(function (p) { p.hidden = p.id !== sub; });
      subButtons.forEach(function (b) { b.setAttribute("aria-pressed", String(b.dataset.subpanel === sub)); });
    }
  }

  buttons.forEach(function (b) {
    b.addEventListener("click", function () {
      history.replaceState(null, "", "#" + b.dataset.panel);
      show(b.dataset.panel);
    });
  });
  subButtons.forEach(function (b) {
    b.addEventListener("click", function () {
      history.replaceState(null, "", "#superadmin/" + b.dataset.subpanel);
      show("superadmin/" + b.dataset.subpanel);
    });
  });

  show(location.hash.replace("#", ""));

  window.addEventListener("hashchange", function () { show(location.hash.replace("#", "")); });

  var MONTHS = ["jan", "feb", "mar", "apr", "maj", "jun", "jul", "aug", "sep", "okt", "nov", "dec"];

  function updatedText(updatedBy, updatedAt) {
    var d = new Date(updatedAt);
    var date = isNaN(d.getTime()) ? "" : " den " + d.getDate() + " " + MONTHS[d.getMonth()] + " " + d.getFullYear();
    return "Uppdaterad" + (updatedBy ? " av " + updatedBy : "") + date;
  }

  var ICONS = {
    edit: '<path d="M4 20h4L19 9l-4-4L4 16z"></path><path d="M13 7l4 4"></path>',
    delete: '<path d="M4 7h16"></path><path d="M9 7V4h6v3"></path><path d="M6 7l1 13h10l1-13"></path><path d="M10 11v6M14 11v6"></path>',
  };

  function iconButton(kind, label, onclick) {
    var b = document.createElement("button");
    b.type = "button"; b.className = "admin-icon-btn";
    b.setAttribute("aria-label", label); b.title = label;
    b.innerHTML = '<svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linejoin="miter">' + ICONS[kind] + "</svg>";
    b.addEventListener("click", onclick);
    return b;
  }

  function setCount(panel, count) {
    var el = document.querySelector(".admin-tabs [data-panel='" + panel + "'] .admin-tab-count, .admin-subtabs [data-subpanel='" + panel + "'] .admin-tab-count");
    if (el) el.textContent = count === null ? "" : "(" + count + ")";
  }

  function node(tag, className, text) {
    var el = document.createElement(tag);
    if (className) el.className = className;
    if (text !== undefined) el.textContent = text;
    return el;
  }

  function shortDate(updatedAt) {
    var d = new Date(updatedAt);
    return isNaN(d.getTime()) ? "" : d.getDate() + " " + MONTHS[d.getMonth()] + " " + d.getFullYear();
  }

  function synonymSummary(synonyms) {
    var names = synonyms.map(function (s) { return s.name; });
    var shown = names.slice(0, 2).join(", ");
    return names.length > 2 ? shown + " +" + (names.length - 2) : shown;
  }

  var listCounter = 0;

  function createList(options) {
    var listId = "al" + (++listCounter);
    var items = [];
    var openId = null;
    var openGroups = {};
    var closedWhileSearching = {};
    var lastQuery = "";
    var rows = {};

    function setOpen(item, focusName) {
      var previous = openId !== null ? rows[openId] : null;

      if (item !== null && previous && openId === item.id && focusName) {
        var nameInput = previous.body.querySelector("input[type=text]");
        if (nameInput) nameInput.focus();
        return;
      }
      if (previous) closeRow(previous);
      if (item === null || (previous && openId === item.id && !focusName)) {
        openId = null;
        return;
      }
      openId = item.id;
      var row = rows[item.id];
      if (row) openRow(row, item, focusName);
    }

    function closeRow(row) {
      row.li.classList.remove("open");
      row.toggle.setAttribute("aria-expanded", "false");
      row.body.hidden = true;
      row.body.replaceChildren();
    }

    function openRow(row, item, focusName) {
      row.li.classList.add("open");
      row.toggle.setAttribute("aria-expanded", "true");
      row.body.replaceChildren(options.buildBody(item, focusName));
      row.body.hidden = false;
    }

    function buildRow(item, index) {
      var li = node("li", "al-row");
      var head = node("div", "al-head");
      var toggle = node("button", "al-toggle");
      toggle.type = "button";
      toggle.setAttribute("aria-expanded", "false");
      var bodyId = listId + "-" + index;
      toggle.setAttribute("aria-controls", bodyId);
      toggle.appendChild(node("span", "al-chevron", "▸")).setAttribute("aria-hidden", "true");
      var name = node("span", "al-name");
      name.appendChild(options.nameNode(item));
      toggle.appendChild(name);
      var syn = node("span", "al-syn", synonymSummary(item.synonyms));
      if (item.synonyms.length) syn.title = item.synonyms.map(function (s) { return s.name; }).join(", ");
      toggle.appendChild(syn);
      var updated = node("span", "al-updated", shortDate(item.updatedAt));
      updated.title = updatedText(item.updatedBy, item.updatedAt);
      toggle.appendChild(updated);
      toggle.addEventListener("click", function () { setOpen(item, false); });
      head.appendChild(toggle);

      var icons = node("span", "al-icons");
      icons.appendChild(iconButton("edit", "Ändra " + item.name, function () { setOpen(item, true); }));
      if (options.canDelete(item)) {
        icons.appendChild(iconButton("delete", "Ta bort " + item.name, function () { options.onDelete(item); }));
      }
      head.appendChild(icons);
      li.appendChild(head);

      var body = node("div", "al-body");
      body.id = bodyId;
      body.hidden = true;
      li.appendChild(body);

      var row = { li: li, toggle: toggle, body: body };
      rows[item.id] = row;
      if (item.id === openId) openRow(row, item, false);
      return li;
    }

    function buildGroup(name, groupItems, query, startIndex) {
      var section = node("section", "al-group");
      var expanded = query ? !closedWhileSearching[name] : !!openGroups[name];
      var headId = listId + "-g" + startIndex;
      var head = node("button", "al-group-head");
      head.type = "button";
      head.id = headId;
      head.setAttribute("aria-expanded", String(expanded));
      head.appendChild(node("span", "al-chevron", "▸")).setAttribute("aria-hidden", "true");
      head.appendChild(document.createTextNode(name + " "));
      head.appendChild(node("span", "al-group-count", String(groupItems.length)));
      var ul = node("ul", "al-rows");
      ul.setAttribute("aria-labelledby", headId);
      ul.hidden = !expanded;
      groupItems.forEach(function (item, i) { ul.appendChild(buildRow(item, startIndex + i)); });
      head.addEventListener("click", function () {
        var nowExpanded = ul.hidden;
        if (query) closedWhileSearching[name] = !nowExpanded; else openGroups[name] = nowExpanded;
        ul.hidden = !nowExpanded;
        head.setAttribute("aria-expanded", String(nowExpanded));
      });
      section.appendChild(head);
      section.appendChild(ul);
      return section;
    }

    function render() {
      var query = options.query().trim();
      if (query !== lastQuery) { closedWhileSearching = {}; lastQuery = query; }
      rows = {};
      options.container.replaceChildren();
      var visible = items.filter(function (item) { return options.matches(item, query); });
      if (visible.length === 0) {
        options.container.appendChild(node("p", "admin-empty al-empty", options.emptyText));
        return;
      }
      if (!options.groupOf) {
        var ul = node("ul", "al-rows");
        visible.forEach(function (item, i) { ul.appendChild(buildRow(item, i)); });
        options.container.appendChild(ul);
        return;
      }

      var groups = [];
      visible.forEach(function (item) {
        var g = options.groupOf(item);
        if (!groups.length || groups[groups.length - 1].name !== g) groups.push({ name: g, items: [] });
        groups[groups.length - 1].items.push(item);
      });
      var index = 0;
      groups.forEach(function (g) {
        options.container.appendChild(buildGroup(g.name, g.items, query, index));
        index += g.items.length;
      });
    }

    return {
      setItems: function (list) { items = list; render(); },

      revealId: function (id) {
        var item = items.filter(function (i) { return i.id === id; })[0];
        if (!item) return;
        if (!options.matches(item, options.query().trim()) && options.clearQuery) options.clearQuery();
        if (options.groupOf) openGroups[options.groupOf(item)] = true;
        closedWhileSearching = {};
        openId = item.id;
        render();
        var row = rows[item.id];
        if (row) {
          row.li.scrollIntoView({ block: "center" });
          row.toggle.focus();
        }
      },
      render: render,
      close: function () { setOpen(null); },

      reveal: function (name) {
        var item = items.filter(function (i) { return i.name === name; })[0];
        if (!item) return;
        if (options.groupOf) openGroups[options.groupOf(item)] = true;
        closedWhileSearching = {};
        openId = item.id;
        render();
        var row = rows[item.id];
        if (row) row.li.scrollIntoView({ block: "center" });
      },

      focusInOpen: function (selector) {
        var row = openId !== null ? rows[openId] : null;
        var el = row && row.body.querySelector(selector);
        if (el) el.focus();
      },
    };
  }

  async function readError(res) {
    try {
      var body = await res.json();
      if (typeof body === "string") return { message: body, existingId: null };
      if (body && typeof body.message === "string") {
        return { message: body.message, existingId: body.existingId || null, existingSynonymId: body.existingSynonymId || null };
      }
      return { message: JSON.stringify(body), existingId: null };
    } catch (err) {
      return { message: "HTTP " + res.status, existingId: null };
    }
  }

  function errorContent(prefix, error, onShow) {
    var frag = document.createDocumentFragment();
    frag.appendChild(document.createTextNode(prefix + error.message));
    if (error.existingId) {
      frag.appendChild(document.createTextNode(" "));
      var show = node("button", "link-btn", "Visa");
      show.type = "button";
      show.addEventListener("click", function () { onShow(error.existingId); });
      frag.appendChild(show);
    }
    return frag;
  }

  function synonymEditor(item, onAdd, onRemove, onPromote) {
    var wrap = node("div", "al-synonyms");
    wrap.appendChild(node("span", "al-label", "Synonymer"));
    var chips = node("div", "al-chips");
    if (!item.synonyms.length) chips.appendChild(node("span", "al-none", "Inga synonymer"));
    item.synonyms.forEach(function (syn) {
      var chip = node("span", "admin-synonym");
      chip.appendChild(document.createTextNode(syn.name));
      if (onPromote) {
        var promoteBtn = node("button", "chip-remove chip-promote", "↗");
        promoteBtn.type = "button";
        promoteBtn.title = "Gör till egen kompetens";
        promoteBtn.setAttribute("aria-label", "Gör " + syn.name + " till egen kompetens");
        promoteBtn.addEventListener("click", function () { onPromote(syn); });
        chip.appendChild(promoteBtn);
      }
      var removeBtn = node("button", "chip-remove", "×");
      removeBtn.type = "button";
      removeBtn.title = "Ta bort synonymen";
      removeBtn.setAttribute("aria-label", "Ta bort synonymen " + syn.name);
      removeBtn.addEventListener("click", function () { onRemove(syn); });
      chip.appendChild(removeBtn);
      chips.appendChild(chip);
    });
    wrap.appendChild(chips);

    var form = node("form", "al-syn-add");
    var input = node("input", "al-syn-input");
    input.type = "text";
    input.maxLength = 200;
    input.placeholder = "Ny synonym…";
    input.setAttribute("aria-label", "Ny synonym för " + item.name);
    var add = node("button", "btn-refresh", "Lägg till synonym");
    add.type = "submit";
    form.appendChild(input);
    form.appendChild(add);
    form.addEventListener("submit", function (ev) {
      ev.preventDefault();
      var name = input.value.trim();
      if (name) onAdd(name);
    });
    wrap.appendChild(form);
    return wrap;
  }

  function rowBody(item, form, synonyms) {
    var body = node("div", "al-body-inner");
    body.appendChild(form);
    body.appendChild(synonyms);
    body.appendChild(node("p", "al-updated-full", updatedText(item.updatedBy, item.updatedAt)));
    return body;
  }

  document.querySelectorAll(".admin-add-btn").forEach(function (btn) {
    var form = document.getElementById(btn.getAttribute("aria-controls"));
    function setShown(shown) {
      form.hidden = !shown;
      btn.setAttribute("aria-expanded", String(shown));
      if (shown) form.querySelector("input[type=text]").focus(); else btn.focus();
    }
    btn.addEventListener("click", function () { setShown(form.hidden); });
    form.querySelector("[data-close-add]").addEventListener("click", function () { setShown(false); });
  });

  document.querySelectorAll(".admin-more").forEach(function (wrap) {
    var btn = wrap.querySelector(".admin-more-btn");
    var menu = wrap.querySelector(".admin-more-menu");
    function setShown(shown) {
      menu.hidden = !shown;
      btn.setAttribute("aria-expanded", String(shown));
    }
    btn.addEventListener("click", function () { setShown(menu.hidden); });
    menu.addEventListener("click", function (ev) { if (ev.target.closest("button")) setShown(false); });
    document.addEventListener("click", function (ev) { if (!wrap.contains(ev.target)) setShown(false); });
    wrap.addEventListener("keydown", function (ev) {
      if (ev.key === "Escape" && !menu.hidden) { setShown(false); btn.focus(); }
    });
  });

  return {
    updatedText: updatedText, iconButton: iconButton, setCount: setCount,
    createList: createList, synonymEditor: synonymEditor, rowBody: rowBody,
    readError: readError, errorContent: errorContent,
  };
})();
