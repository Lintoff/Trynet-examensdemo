

(function () {
  "use strict";

  var collator = new Intl.Collator("sv-SE");

  function el(id) { return document.getElementById(id); }

  function formatChange(change) {
    return change > 0 ? "+" + change : change < 0 ? "−" + Math.abs(change) : "0";
  }

  function cell(tr, text, className) {
    var td = document.createElement("td");
    td.textContent = text;
    if (className) {
      td.className = className;
    }
    tr.appendChild(td);
    return td;
  }

  function line(parent, text, className) {
    var div = document.createElement("div");
    div.className = className;
    div.textContent = text;
    parent.appendChild(div);
  }

  function sortableTable(tableId, rows, nameOf, fillRow) {
    var table = el(tableId);
    var sortKey = "current";
    var ascending = false;

    function compare(a, b) {
      var primary = sortKey === "name" ? collator.compare(nameOf(a), nameOf(b)) : a[sortKey] - b[sortKey];
      if (primary !== 0) return ascending ? primary : -primary;

      return (b.current - a.current) || collator.compare(nameOf(a), nameOf(b));
    }

    function render() {
      var sorted = rows.slice().sort(compare);
      var body = table.tBodies[0];
      body.textContent = "";
      sorted.forEach(function (row) {
        var tr = document.createElement("tr");
        fillRow(tr, row);
        cell(tr, String(row.current), "radar-num");
        cell(tr, String(row.previous), "radar-num");
        cell(tr, formatChange(row.change), "radar-num");
        body.appendChild(tr);
      });

      table.querySelectorAll(".radar-sort").forEach(function (button) {
        var th = button.parentElement;
        if (button.dataset.sort === sortKey) {
          th.setAttribute("aria-sort", ascending ? "ascending" : "descending");
        } else {
          th.removeAttribute("aria-sort");
        }
      });
    }

    table.querySelectorAll(".radar-sort").forEach(function (button) {
      button.addEventListener("click", function () {
        if (button.dataset.sort === sortKey) {
          ascending = !ascending;
        } else {
          sortKey = button.dataset.sort;
          ascending = sortKey === "name";
        }
        render();
      });
    });
    render();
  }

  function showTab(tableId) {
    document.querySelectorAll("[data-radar-tab]").forEach(function (button) {
      var selected = button.dataset.radarTab === tableId;
      button.setAttribute("aria-pressed", selected ? "true" : "false");
      el(button.dataset.radarTab).hidden = !selected;
    });
  }

  document.querySelectorAll("[data-radar-tab]").forEach(function (button) {
    button.addEventListener("click", function () { showTab(button.dataset.radarTab); });
  });

  document.addEventListener("click", function (ev) {
    var details = el("withoutRole");
    if (details.open && !details.contains(ev.target)) details.open = false;
  });
  document.addEventListener("keydown", function (ev) {
    if (ev.key === "Escape" && el("withoutRole").open) {
      el("withoutRole").open = false;
      el("withoutRoleSummary").focus();
    }
  });

  function showWithoutRole(titles) {
    if (titles.length === 0) {
      return;
    }
    var count = titles.reduce(function (sum, t) { return sum + t.count; }, 0);
    el("withoutRoleSummary").textContent = "Titlar utan roll (" + count + " uppdrag)";
    var list = el("withoutRoleList");
    titles.forEach(function (t) {
      var li = document.createElement("li");
      li.textContent = t.count > 1 ? t.title + " (" + t.count + ")" : t.title;
      list.appendChild(li);
    });
    el("withoutRole").hidden = false;
  }

  function show(radar) {
    el("radarBasis").textContent = "Senaste 30 dagarna: " + radar.current.assignmentCount + " uppdrag · 30 dagarna innan: " +
      radar.previous.assignmentCount + " uppdrag";
    el("radarBasis").hidden = false;
    el("radarToolbar").hidden = false;
    showWithoutRole(radar.titlesWithoutRole);

    if (radar.roles.length === 0 && radar.rows.length === 0) {
      el("radarStatus").textContent = "Inga uppdrag med kompetenser ur kompetenslistan de senaste 60 dagarna.";
      return;
    }

    sortableTable("roleTable", radar.roles, function (r) { return r.role; }, function (tr, row) {
      var td = cell(tr, "");
      line(td, row.role, "radar-name");

      line(td, row.area, "radar-area-inline");
      if (row.topCompetences.length > 0) {
        line(td, row.topCompetences.map(function (t) { return t.term + " " + t.count; }).join(" · "), "radar-top");
      }
      cell(tr, row.area, "radar-area");
    });
    sortableTable("termTable", radar.rows, function (r) { return r.term; }, function (tr, row) {
      cell(tr, row.term);
    });

    el("radarTabs").hidden = false;
    showTab("roleTable");
    el("radarStatus").hidden = true;
  }

  fetch("/market-radar")
    .then(function (res) {
      if (!res.ok) {
        throw new Error("status " + res.status);
      }
      return res.json();
    })
    .then(show)
    .catch(function () {
      el("radarStatus").textContent = "Kunde inte läsa marknadsradarn. Ladda om sidan och försök igen.";
    });
})();
