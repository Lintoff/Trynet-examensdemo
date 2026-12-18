

(function () {
  "use strict";

  var statusEl = document.getElementById("aiFeedbackStatus");
  var forbiddenEl = document.getElementById("aiFeedbackForbidden");
  var statsEl = document.getElementById("aiFeedbackStats");
  var listEl = document.getElementById("aiFeedbackList");

  var MONTHS = ["jan", "feb", "mar", "apr", "maj", "jun", "jul", "aug", "sep", "okt", "nov", "dec"];
  var RECOMMENDATIONS = {
    Recommended: ["Rekommenderas", "fb-tag fb-tag--yes"],
    Possible: ["Kanske", "fb-tag"],
    Abstain: ["Ej lämplig", "fb-tag fb-tag--no"],
  };
  var RATINGS = { up: ["👍", "Håller med AI:n"], down: ["👎", "Håller inte med AI:n"] };

  var FILTERS = [
    { key: "all", text: "Alla", label: "Alla", test: function () { return true; } },
    { key: "comments", text: "💬 Kommentarer", label: "Med kommentar", test: function (a) { return a.commentCount > 0; } },
    { key: "up", text: "👍", label: "Med 👍 Håller med AI:n", test: function (a) { return a.upCount > 0; } },
    { key: "down", text: "👎", label: "Med 👎 Håller inte med AI:n", test: function (a) { return a.downCount > 0; } },
  ];

  var analyses = [], filter = "all", open = {};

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

  function count(label, value, className) {
    var span = el("span", className || "", label + " " + value);
    return span;
  }

  function renderStats(data) {
    statsEl.replaceChildren();
    [["💬", data.commentCount, data.commentCount === 1 ? "kommentar" : "kommentarer"],
     ["👍", data.upCount, "håller med"],
     ["👎", data.downCount, "håller inte med"]].forEach(function (s) {
      var span = el("span");
      span.append(s[0] + " ", el("b", "", String(s[1])), " " + s[2]);
      statsEl.appendChild(span);
    });
    var buttons = el("div", "fb-filter");
    buttons.setAttribute("role", "group");
    buttons.setAttribute("aria-label", "Visa");
    FILTERS.forEach(function (f) {
      var b = el("button", "", f.text);
      b.type = "button";
      b.setAttribute("aria-pressed", f.key === filter ? "true" : "false");
      b.setAttribute("aria-label", f.label);
      b.onclick = function () { filter = f.key; renderStats(data); renderList(); };
      buttons.appendChild(b);
    });
    statsEl.appendChild(buttons);
    statsEl.hidden = false;
  }

  function buildCandidate(c) {
    var row = el("div", "fb-cand");
    var name = el("div", "fb-cname", c.name ? c.name + " " : "");
    name.appendChild(el("span", "", c.consultantId));
    var rec = RECOMMENDATIONS[c.recommendation] || [c.recommendation, "fb-tag"];
    name.appendChild(el("span", rec[1], rec[0]));
    var thumbs = el("div", "fb-thumbs");
    c.ratings.forEach(function (r) {
      var def = RATINGS[r.rating];
      if (!def) return;
      var t = el("span", "", def[0] + (r.ratedBy ? " " + r.ratedBy : ""));
      t.setAttribute("aria-label", def[1] + (r.ratedBy ? " – " + r.ratedBy : ""));
      thumbs.appendChild(t);
    });
    row.append(name, thumbs, el("div", "fb-why", c.rationale));
    return row;
  }

  function buildBody(a) {
    var body = el("div", "fb-body");
    body.id = "fb-body-" + a.analysisId;

    if (a.individualConsultantId) {
      body.appendChild(el("p", "fb-meta fb-individual",
        "Enskild analys: " + (a.individualName ? a.individualName + " " : "") + "(" + a.individualConsultantId + ")"));
    }
    var meta = el("p", "fb-meta");
    if (a.assignmentUrl) {
      var link = el("a", "", "Öppna annonsen");
      link.href = a.assignmentUrl; link.target = "_blank"; link.rel = "noopener noreferrer";
      meta.append(link, " · ");
    }
    meta.append("Analys " + formatDate(a.createdAt) + " · " + a.modelId + " · " + a.promptVersion);
    body.appendChild(meta);
    a.comments.forEach(function (comment) {
      var box = el("div", "fb-comment", comment.text);
      box.appendChild(el("small", "", (comment.writtenBy ? comment.writtenBy + " · " : "") + formatDate(comment.updatedAt)));
      body.appendChild(box);
    });
    a.candidates.forEach(function (c) { body.appendChild(buildCandidate(c)); });
    return body;
  }

  function buildRow(a) {
    var isOpen = !!open[a.analysisId];
    var row = el("div", "fb-row" + (isOpen ? " fb-row--open" : ""));
    var head = el("button", "fb-head");
    head.type = "button";
    head.setAttribute("aria-expanded", isOpen ? "true" : "false");
    head.setAttribute("aria-controls", "fb-body-" + a.analysisId);
    head.appendChild(el("span", "fb-chev", isOpen ? "▾" : "▸"));
    head.appendChild(el("span", "fb-title", a.assignmentTitle || "(uppdraget finns inte längre)"));
    var badges = el("span", "fb-badges");
    if (a.individualConsultantId) badges.appendChild(el("span", "fb-tag", "Enskild"));
    if (a.commentCount) badges.appendChild(count("💬", a.commentCount, "c"));
    if (a.upCount) badges.appendChild(count("👍", a.upCount));
    if (a.downCount) badges.appendChild(count("👎", a.downCount));
    head.appendChild(badges);
    head.appendChild(el("span", "fb-date", formatDate(a.createdAt)));
    head.onclick = function () {
      open[a.analysisId] = !open[a.analysisId];
      var replacement = buildRow(a);
      row.replaceWith(replacement);
      replacement.querySelector(".fb-head").focus();
    };
    row.appendChild(head);
    if (isOpen) row.appendChild(buildBody(a));
    return row;
  }

  function renderList() {
    var test = FILTERS.filter(function (f) { return f.key === filter; })[0].test;
    var shown = analyses.filter(test);
    listEl.replaceChildren.apply(listEl, shown.map(buildRow));
    listEl.hidden = shown.length === 0;
    showStatus(shown.length === 0 ? "Inga uppdrag matchar filtret." : "");
  }

  async function load() {
    var res;
    try {
      res = await fetch("/admin/ai-feedback");
    } catch (err) {
      showStatus("Kunde inte hämta AI-feedbacken. Försök igen.", true);
      return;
    }
    if (res.status === 403) {
      forbiddenEl.hidden = false;
      return;
    }
    if (!res.ok) {
      showStatus("Kunde inte hämta AI-feedbacken (HTTP " + res.status + ").", true);
      return;
    }

    var data = await res.json();
    analyses = data.analyses;
    if (analyses.length === 0) {
      showStatus("Ingen AI-analys har en kommentar eller en tumme ännu.");
      return;
    }
    renderStats(data);
    renderList();
  }

  load();
})();
