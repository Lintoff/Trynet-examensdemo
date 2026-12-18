

window.CandidateLists = (function () {
  "use strict";

  var MONTHS = ["jan", "feb", "mar", "apr", "maj", "jun", "jul", "aug", "sep", "okt", "nov", "dec"];
  var FIRST_YEAR = 1950;

  function today() { var d = new Date(); return { year: d.getFullYear(), month: d.getMonth() + 1 }; }

  function emptyWork() { return { title: "", company: "", fromYear: null, fromMonth: null, toYear: null, toMonth: null, ongoing: false }; }

  function isEmptyWork(w) { return !w.title.trim() && !w.company.trim() && w.fromYear === null && w.toYear === null && !w.ongoing; }

  function isAfter(year, month, otherYear, otherMonth) {
    return year !== null && (year > otherYear || (year === otherYear && month !== null && otherMonth !== null && month > otherMonth));
  }

  function checkWork(w) {
    var now = today();
    if (!w.title.trim()) return "Titel krävs.";
    if ((w.toYear !== null || w.ongoing) && w.fromYear === null) return "Till och Pågår kräver Från.";
    if (isAfter(w.fromYear, w.fromMonth, now.year, now.month)) return "Från kan inte vara senare än i dag.";
    if (w.toYear !== null && isAfter(w.toYear, w.toMonth, now.year, now.month)) return "Till kan inte vara senare än i dag.";
    if (w.toYear !== null && isAfter(w.fromYear, w.fromMonth, w.toYear, w.toMonth)) return "Till kan inte vara före Från.";
    return null;
  }

  function length(w) {
    if (w.fromYear === null) return null;
    var now = today(), endYear, endMonth;
    if (w.ongoing) { endYear = now.year; endMonth = now.month; }
    else if (w.toYear !== null) { endYear = w.toYear; endMonth = w.toMonth; }
    else return null;
    if (w.fromMonth !== null && endMonth !== null) {
      var months = Math.max(0, endYear * 12 + endMonth - (w.fromYear * 12 + w.fromMonth) + 1);
      var years = Math.floor(months / 12), rest = months % 12;
      return years === 0 ? rest + " mån" : rest === 0 ? years + " år" : years + " år " + rest + " mån";
    }
    var whole = endYear - w.fromYear;
    return whole <= 0 ? "under 1 år" : whole + " år";
  }

  function point(year, month) { return (month !== null ? MONTHS[month - 1] + " " : "") + year; }

  function describeWork(w) {
    var parts = [w.title];
    if (w.company) parts.push(w.company);
    if (w.fromYear !== null) {
      var period = point(w.fromYear, w.fromMonth);
      if (w.ongoing) period += " – pågår";
      else if (w.toYear !== null) period += " – " + point(w.toYear, w.toMonth);
      else period = "från " + period;
      parts.push(period);
      var len = length(w);
      if (len) parts.push(len);
    }
    return parts.join(" · ");
  }

  function node(tag, className, text) {
    var n = document.createElement(tag);
    if (className) n.className = className;
    if (text !== undefined) n.textContent = text;
    return n;
  }

  function iconButton(symbol, label, onclick) {
    var b = node("button", "list-icon-btn", symbol);
    b.type = "button"; b.title = label; b.setAttribute("aria-label", label); b.onclick = onclick;
    return b;
  }

  function select(placeholder, values, labels, value, onchange) {
    var s = document.createElement("select");
    s.setAttribute("aria-label", placeholder);
    var empty = node("option", null, placeholder); empty.value = ""; s.appendChild(empty);
    values.forEach(function (v, i) {
      var o = node("option", null, labels ? labels[i] : String(v)); o.value = String(v);
      o.selected = v === value; s.appendChild(o);
    });
    s.onchange = function () { onchange(s.value === "" ? null : Number(s.value)); };
    return s;
  }

  function years() { var list = [], y = today().year; for (; y >= FIRST_YEAR; y--) list.push(y); return list; }
  var MONTH_NUMBERS = MONTHS.map(function (_, i) { return i + 1; });

  function create(container, kind, label, onChange) {
    var items = [], draft = blank(), draftError = null, draftOpen = false;

    function blank() { return kind === "work" ? emptyWork() : ""; }
    function isEmpty(v) { return kind === "work" ? isEmptyWork(v) : !v.trim(); }
    function check(v) { return kind === "work" ? checkWork(v) : null; }
    function clean(v) {
      return kind === "work"
        ? Object.assign({}, v, { title: v.title.trim(), company: v.company.trim() })
        : v.trim();
    }

    function inputs(value, update, onEnter) {
      var row = node("div", kind === "work" ? "list-fields list-fields--work" : "list-fields");

      function text(name, current, set, showPlaceholder) {
        var input = document.createElement("input");
        input.type = "text"; input.maxLength = 200; input.value = current;
        if (showPlaceholder) input.placeholder = name;
        input.setAttribute("aria-label", label + ": " + name);
        input.oninput = function () { set(input.value); };
        input.onkeydown = function (event) { if (event.key === "Enter") { event.preventDefault(); onEnter(); } };
        return input;
      }
      if (kind === "text") {
        row.appendChild(text(label === "Utbildning" ? "Utbildning, till exempel Data analyst" : "Certifikat", value, function (v) { update(v); }, false));
        return row;
      }
      row.appendChild(text("Titel", value.title, function (v) { value.title = v; }, true));
      row.appendChild(text("Företag", value.company, function (v) { value.company = v; }, true));
      var period = node("div", "list-period");
      var lengthEl = node("span", "list-length", length(value) || "");
      function changed() { lengthEl.textContent = length(value) || ""; }
      var from = node("span", "list-period-part"); from.appendChild(node("span", "list-period-label", "Från"));
      from.appendChild(select("År", years(), null, value.fromYear, function (v) { value.fromYear = v; changed(); }));
      from.appendChild(select("Månad", MONTH_NUMBERS, MONTHS, value.fromMonth, function (v) { value.fromMonth = v; changed(); }));
      var to = node("span", "list-period-part"); to.appendChild(node("span", "list-period-label", "Till"));
      var toYear = select("År", years(), null, value.toYear, function (v) { value.toYear = v; changed(); });
      var toMonth = select("Månad", MONTH_NUMBERS, MONTHS, value.toMonth, function (v) { value.toMonth = v; changed(); });
      to.append(toYear, toMonth);
      var ongoingLabel = node("label", "list-ongoing");
      var ongoing = document.createElement("input"); ongoing.type = "checkbox"; ongoing.checked = value.ongoing;

      function syncOngoing() { toYear.disabled = toMonth.disabled = ongoing.checked; }
      ongoing.onchange = function () {
        value.ongoing = ongoing.checked;
        if (ongoing.checked) { value.toYear = value.toMonth = null; toYear.value = toMonth.value = ""; }
        syncOngoing(); changed();
      };
      syncOngoing();
      ongoingLabel.append(ongoing, document.createTextNode("Pågår"));
      period.append(from, to, ongoingLabel, lengthEl);
      row.appendChild(period);
      return row;
    }

    function errorLine(message) {
      var p = node("p", "list-error", message || ""); p.hidden = !message; p.setAttribute("role", "alert");
      return p;
    }

    function render() {
      container.replaceChildren();
      items.forEach(function (item, index) {
        var row = node("div", "list-row");
        if (item.editing) {
          var commit = function () {
            var error = check(item.edit);
            if (error) { item.error = error; render(); return; }
            item.value = clean(item.edit); item.editing = false; item.error = null; onChange(); render();
          };
          row.appendChild(inputs(item.edit, function (v) { item.edit = v; }, commit));
          var actions = node("div", "list-actions");
          actions.appendChild(iconButton("✓", "Klar med raden", commit));
          row.appendChild(actions);
          row.appendChild(errorLine(item.error));
        } else {
          row.appendChild(node("span", "list-text", kind === "work" ? describeWork(item.value) : item.value));
          var buttons = node("div", "list-actions");
          buttons.appendChild(iconButton("✎", "Redigera raden", function () {
            item.editing = true; item.edit = kind === "work" ? Object.assign({}, item.value) : item.value; render();
          }));
          buttons.appendChild(iconButton("🗑", "Ta bort raden", function () { items.splice(index, 1); onChange(); render(); }));
          row.appendChild(buttons);
        }
        container.appendChild(row);
      });

      var add = function () {
        if (isEmpty(draft)) return;
        var error = check(draft);
        if (error) { draftError = error; render(); return; }
        items.push({ value: clean(draft), editing: false }); draft = blank(); draftError = null; onChange(); render();
        var first = container.querySelector(".list-row--new input");
        if (first) first.focus();
      };

      if (draftOpen || !isEmpty(draft) || draftError) {
        var newRow = node("div", "list-row list-row--new");
        newRow.appendChild(inputs(draft, function (v) { draft = v; }, add));
        var addActions = node("div", "list-actions");
        addActions.appendChild(iconButton("+", "Lägg till rad under " + label, add));
        addActions.appendChild(iconButton("✕", "Stäng den nya raden", function () {
          draftOpen = false; draft = blank(); draftError = null; render();
          var link = container.querySelector(".list-add-link");
          if (link) link.focus();
        }));
        newRow.appendChild(addActions);
        newRow.appendChild(errorLine(draftError));
        container.appendChild(newRow);
      } else {
        var addLink = node("button", "link-btn list-add-link", "+ Lägg till");
        addLink.type = "button";
        addLink.setAttribute("aria-label", "Lägg till " + label.toLowerCase());
        addLink.onclick = function () {
          draftOpen = true; render();
          var first = container.querySelector(".list-row--new input, .list-row--new select");
          if (first) first.focus();
        };
        container.appendChild(addLink);
      }
    }

    return {
      set: function (values) {
        items = (values || []).map(function (v) {
          return { value: kind === "work" ? Object.assign(emptyWork(), v, { company: v.company || "" }) : v, editing: false };
        });
        draft = blank(); draftError = null; draftOpen = false; render();
      },

      collect: function () {
        var error = null;
        items.forEach(function (item) {
          if (!item.editing) return;
          var e = check(item.edit);
          if (e) { item.error = e; error = error || e; }
          else { item.value = clean(item.edit); item.editing = false; item.error = null; }
        });
        if (!isEmpty(draft)) {
          var e = check(draft);
          if (e) { draftError = e; error = error || e; }
          else { items.push({ value: clean(draft), editing: false }); draft = blank(); draftError = null; }
        }
        render();
        if (error) return { error: label + ": " + error };
        return {
          values: items.map(function (item) {
            if (kind !== "work") return item.value;
            var v = item.value;
            return { title: v.title, company: v.company || null, fromYear: v.fromYear, fromMonth: v.fromMonth,
              toYear: v.toYear, toMonth: v.toMonth, ongoing: v.ongoing };
          })
        };
      },
    };
  }

  return { create: create, length: length, describeWork: function (w) { return describeWork(Object.assign(emptyWork(), w, { company: w.company || "" })); } };
})();
