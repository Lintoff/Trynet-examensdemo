(function () {
  "use strict";
  var el = function (id) { return document.getElementById(id); };
  var profiles = [], terms = [], selected = new Set(), current = null;
  var dirty = false, busy = false, conflict = false;
  var suggestions = [], suggestionVersion = null;

  var pending = [], pendingSeq = 0;

  var selectedId = null, details = {};

  var topLists = {};
  var MONTHS = ["jan", "feb", "mar", "apr", "maj", "jun", "jul", "aug", "sep", "okt", "nov", "dec"];

  var isAdmin = false, subcontractorTab = false;

  var editMode = "admin";

  var accounts = [];
  function vocabularyUrl() { return isAdmin ? "/admin/vocabulary" : "/candidates/me/vocabulary"; }
  function ownProfile() { return profiles.find(function (p) { return p.isOwn; }) || null; }

  function markDirty() { dirty = true; }
  var lists = {
    work: CandidateLists.create(el("workRows"), "work", "Arbetslivserfarenhet", markDirty),
    educations: CandidateLists.create(el("educationRows"), "text", "Utbildning", markDirty),
    certificates: CandidateLists.create(el("certificateRows"), "text", "Certifikat", markDirty),
  };

  function status(message, error) {
    el("candidateStatus").hidden = !message; el("candidateStatus").textContent = message;
    el("candidateStatus").className = "status-message" + (error ? " error" : "");
  }
  function lock(value) {
    busy = value;
    el("candidateFields").disabled = value;
    el("suggestionControls").disabled = value;
    el("newCandidate").disabled = value;
    el("ownProfile").disabled = value;
    el("saveAccount").disabled = value;
    el("candidateList").querySelectorAll("button").forEach(function (b) { b.disabled = value; });
    el("profileDetail").querySelectorAll(".profile-head button").forEach(function (b) { b.disabled = value; });
    el("saveCandidate").disabled = conflict;
  }
  async function request(url, options) {
    var res; try { res = await fetch(url, Object.assign({ cache: "no-store" }, options)); } catch (_) { throw new Error("Kunde inte nå servern. Dina ändringar finns kvar i formuläret. Kontrollera anslutningen och försök igen."); }
    if (res.status === 401 || res.status === 403) {
      el("candidateContent").hidden = true;
      profiles = []; terms = []; selected.clear(); pending = []; current = null; dirty = false;
      el("candidateForm").reset(); el("candidateList").replaceChildren(); el("profileDetail").replaceChildren(); el("candidateSkills").replaceChildren();
      lists.work.set([]); lists.educations.set([]); lists.certificates.set([]);
      throw new Error("Du saknar åtkomst eller behöver logga in igen.");
    }
    var body = await res.json().catch(function () { return null; });
    if (!res.ok) {
      var error = new Error(typeof body === "string" ? body : body && body.message || "Åtgärden kunde inte genomföras. Försök igen.");
      error.code = body && body.code; error.key = body && body.key; error.status = res.status;
      throw error;
    }
    return body;
  }

  var pendingLeave = null;
  function guard(action) {
    if (busy) return;
    if (!dirty || el("candidateEditor").hidden) { action(); return; }
    pendingLeave = action;
    el("leaveWarning").hidden = false;
    el("leaveWarning").scrollIntoView({ block: "nearest" });
    el("leaveStay").focus();
  }
  function hideLeaveWarning() { pendingLeave = null; el("leaveWarning").hidden = true; }
  el("leaveConfirm").onclick = function () {
    var action = pendingLeave; hideLeaveWarning(); dirty = false;
    if (action) action();
  };
  el("leaveStay").onclick = function () { hideLeaveWarning(); el("candidateName").focus(); };

  function summaryById(id) { return profiles.find(function (p) { return p.id === id; }) || null; }
  function personLabel(p) { return (p.isSubcontractor ? "(UK) " : "") + p.name; }

  function canSeeTop(p) { return p.isActive && (isAdmin || p.isOwn); }
  function canEdit(p) { return isAdmin || (p.isOwn && p.isActive); }

  function renderAll() { renderList(); renderDetail(); }
  function renderList() {
    var list = el("candidateList"); list.replaceChildren();
    var query = el("candidateSearch").value.trim().toLocaleLowerCase("sv");
    var visible = profiles.filter(function (p) {

      return (!!p.isSubcontractor === (isAdmin && subcontractorTab)) && (p.isActive || p.isOwn || el("showInactive").checked) && (p.name + " " + p.consultantId).toLocaleLowerCase("sv").includes(query);
    }).sort(function (a, b) { return a.name.localeCompare(b.name, "sv"); });
    el("headerStats").textContent = profiles.filter(function (p) { return !!p.isSubcontractor === (isAdmin && subcontractorTab); }).length + " PROFILER";
    renderOwnButton();
    if (!visible.length) {
      var empty = document.createElement("p"); empty.className = "profile-list-empty";
      empty.textContent = profiles.length ? "Inga profiler matchar sökningen." : "Inga profiler ännu.";
      list.appendChild(empty);
    }
    visible.forEach(function (p) {
      var row = document.createElement("button"); row.type = "button"; row.className = "profile-row";
      row.setAttribute("role", "listitem"); row.disabled = busy;
      row.setAttribute("aria-current", p.id === selectedId ? "true" : "false");
      var name = document.createElement("span"); name.className = "profile-row-name"; name.textContent = personLabel(p);
      row.appendChild(name);

      if (!p.isActive) { var off = document.createElement("span"); off.className = "profile-inactive"; off.textContent = "Inaktiv"; row.appendChild(off); }
      var id = document.createElement("span"); id.className = "candidate-id"; id.textContent = p.consultantId;
      row.appendChild(id);
      row.onclick = function () { selectProfile(p.id); };
      list.appendChild(row);
    });
    el("profileLayout").classList.toggle("showing-detail", !!selectedId);
  }

  function selectProfile(id, options) {
    selectedId = id;
    if (id) { delete details[id]; delete topLists[id]; }

    topForcedOpen = !!(options && options.expandTop);
    renderAll();
    var p = id && summaryById(id);
    try { history.replaceState(null, "", location.pathname + location.search + (p ? "#profil-" + encodeURIComponent(p.consultantId) : "")); } catch (_) { /* adressen är bara en bekvämlighet */ }
    if (!p) return;
    var row = el("candidateList").querySelector(".profile-row[aria-current='true']");
    if (row) row.scrollIntoView({ block: "nearest" });

    if (window.matchMedia("(max-width: 820px)").matches) el("profileDetail").scrollIntoView({ block: "start" });
  }

  function profileIdFromHash() {
    var m = /^#profil-([^/?#]+)$/.exec(location.hash);
    if (!m) return null;
    try { return decodeURIComponent(m[1]); } catch (_) { return null; }
  }
  function openProfileFromHash() {
    var consultantId = profileIdFromHash();
    if (!consultantId || busy) return;
    var p = profiles.find(function (x) { return x.consultantId === consultantId; });
    if (!p || (p.isSubcontractor && !isAdmin)) return;
    guard(function () {
      closeEditor();
      if (isAdmin && subcontractorTab !== !!p.isSubcontractor) { subcontractorTab = !!p.isSubcontractor; updateTabs(); }

      var query = el("candidateSearch").value.trim().toLocaleLowerCase("sv");
      if (query && !(p.name + " " + p.consultantId).toLocaleLowerCase("sv").includes(query)) el("candidateSearch").value = "";
      if (!p.isActive && !p.isOwn) el("showInactive").checked = true;
      selectProfile(p.id, { expandTop: true });
    });
  }
  window.addEventListener("hashchange", openProfileFromHash);

  function renderOwnButton() {
    var own = ownProfile();
    el("ownProfile").hidden = subcontractorTab || (isAdmin && !!own);
    el("ownProfile").textContent = own ? "Min profil" : "Skapa min profil";
  }

  function renderDetail() {
    var box = el("profileDetail"); box.replaceChildren();
    var summary = selectedId && summaryById(selectedId);
    if (!summary) {
      var placeholder = document.createElement("p"); placeholder.className = "profile-placeholder";
      placeholder.textContent = "Välj en profil i listan."; box.appendChild(placeholder);
      return;
    }
    var back = document.createElement("button"); back.type = "button"; back.className = "link-btn profile-back";
    back.textContent = "← Tillbaka till listan";
    back.onclick = function () { selectProfile(null); el("candidateList").focus(); };
    box.appendChild(back);

    var head = document.createElement("div"); head.className = "profile-head";
    var title = document.createElement("h2"); title.textContent = personLabel(summary);
    var meta = document.createElement("span"); meta.className = "candidate-id"; meta.textContent = summary.consultantId;
    var naming = document.createElement("div"); naming.className = "profile-head-name"; naming.append(title, meta);
    if (!summary.isActive) { var off = document.createElement("span"); off.className = "profile-inactive"; off.textContent = "Inaktiv"; naming.appendChild(off); }
    head.appendChild(naming);
    if (canEdit(summary)) {
      var edit = document.createElement("button"); edit.type = "button"; edit.className = "btn-refresh"; edit.textContent = "Redigera";
      edit.disabled = busy;
      edit.onclick = function () { if (isAdmin) openProfile(summary.id); else openOwn(); };
      head.appendChild(edit);
    }
    box.appendChild(head);
    if (canSeeTop(summary)) renderTopAssignments(box, summary);
    else if (summary.isOwn && !summary.isActive) {
      var inactive = document.createElement("p"); inactive.className = "profile-note"; inactive.textContent = "Din profil är inaktiv."; box.appendChild(inactive);
    }
    var content = document.createElement("div"); content.className = "profile-content";
    box.appendChild(content);
    renderProfileContent(content, summary.id);
  }

  function renderProfileContent(box, id) {
    var profile = details[id];
    if (!profile) {
      box.textContent = "Läser in…";
      request("/candidates/" + id).then(function (loaded) {
        details[id] = loaded;
        if (selectedId === id && box.isConnected) { box.textContent = ""; renderProfileContent(box, id); }
      }).catch(function (error) {
        if (selectedId === id && box.isConnected) box.textContent = error.message;
      });
      return;
    }
    function part(title, fillPart) {
      var section = document.createElement("section"); section.className = "profile-part";
      var heading = document.createElement("h3"); heading.textContent = title; section.appendChild(heading);
      fillPart(section); return section;
    }
    function list(section, items) {
      if (!items.length) { var none = document.createElement("p"); none.textContent = "—"; section.appendChild(none); return; }
      var ul = document.createElement("ul"); ul.className = "profile-lines";
      items.forEach(function (text) { var li = document.createElement("li"); li.textContent = text; ul.appendChild(li); });
      section.appendChild(ul);
    }
    box.append(
      part("Bostadsort", function (section) {
        var home = document.createElement("p"); home.textContent = profile.homeLocation || "—"; section.appendChild(home);
        var skills = document.createElement("h3"); skills.textContent = "Kompetenser"; section.appendChild(skills);
        if (!profile.skills.length) { list(section, []); return; }
        var chips = document.createElement("div"); chips.className = "profile-chips";
        profile.skills.forEach(function (name) { var chip = document.createElement("span"); chip.textContent = name; chips.appendChild(chip); });
        section.appendChild(chips);
      }),
      part("Fritext", function (section) {
        var free = document.createElement("p"); free.className = "candidate-details-free"; free.textContent = profile.description || "—";
        section.appendChild(free);
      }),
      part("Arbetslivserfarenhet", function (section) { list(section, (profile.workExperiences || []).map(CandidateLists.describeWork)); }),
      part("Utbildning", function (section) {
        list(section, profile.educations || []);
        var certificates = document.createElement("h3"); certificates.textContent = "Certifikat"; section.appendChild(certificates);
        list(section, profile.certificates || []);
      }));
  }

  var TOP_PARALLEL = 3, TOP_COLLAPSED_KEY = "trynet-top10-collapsed", topForcedOpen = false;
  function savedTopCollapsed() { try { return localStorage.getItem(TOP_COLLAPSED_KEY) === "1"; } catch (_) { return false; } }
  function topCollapsed() { return !topForcedOpen && savedTopCollapsed(); }
  function setTopCollapsed(value) { try { localStorage.setItem(TOP_COLLAPSED_KEY, value ? "1" : "0"); } catch (_) { /* bara en bekvämlighet */ } }

  function renderTopAssignments(container, summary) {
    var section = document.createElement("section"); section.className = "top10";
    var head = document.createElement("div"); head.className = "top10-head";
    var toggle = document.createElement("button"); toggle.type = "button"; toggle.className = "top10-toggle";
    toggle.setAttribute("aria-controls", "top10-body");
    var chevron = document.createElement("span"); chevron.className = "top10-chevron"; chevron.setAttribute("aria-hidden", "true"); chevron.textContent = "▾";
    toggle.append(chevron, document.createTextNode("Topp 10 uppdrag"));
    var note = document.createElement("span"); note.className = "top10-note"; note.id = "top10-note";
    var analyze = document.createElement("button"); analyze.type = "button"; analyze.className = "btn-ai-analyze top10-analyze";
    analyze.id = "top10-analyze"; analyze.hidden = true;
    analyze.onclick = function () { runTopAnalysis(summary, topLists[summary.id]); };
    head.append(toggle, note, analyze);
    var body = document.createElement("div"); body.className = "top10-body"; body.id = "top10-body";
    section.append(head, body); container.appendChild(section);

    function showCollapsed() {
      var collapsed = topCollapsed();
      toggle.setAttribute("aria-expanded", collapsed ? "false" : "true");
      body.hidden = collapsed;
      updateTopHead(summary, topLists[summary.id]);
    }
    toggle.onclick = function () { var collapse = !topCollapsed(); topForcedOpen = false; setTopCollapsed(collapse); showCollapsed(); };
    showCollapsed();

    var loaded = topLists[summary.id];
    if (!loaded) {
      body.textContent = "Läser in…";
      request("/candidates/" + summary.id + "/top-assignments").then(function (result) {
        topLists[summary.id] = result;
      }).catch(function (error) {
        topLists[summary.id] = { error: error.message };
      }).then(function () {
        if (selectedId === summary.id && body.isConnected) { body.textContent = ""; fillTopAssignments(body, summary, topLists[summary.id]); }
      });
      return;
    }
    fillTopAssignments(body, summary, loaded);
  }

  function fillTopAssignments(body, summary, state) {
    updateTopHead(summary, state);
    if (state.error) { body.textContent = state.error; return; }
    if (!state.assignments.length) {
      body.textContent = "Inga uppdrag från de senaste 30 dagarna matchar profilens kompetenser.";
      return;
    }
    var list = document.createElement("ul"); list.className = "top10-list";
    state.assignments.forEach(function (row) { list.appendChild(buildTopRow(summary, row)); });
    body.appendChild(list);
  }

  function verdictOf(row) { return row.analysis && row.analysis.candidates[0] || null; }
  function isRecommended(row) { var verdict = verdictOf(row); return !!verdict && verdict.recommendation === "Recommended"; }

  function updateTopHead(summary, state) {
    var note = el("top10-note"), button = el("top10-analyze");
    if (!note || !button) return;
    var ready = state && !state.error && state.assignments;
    note.textContent = ready ? state.assignments.filter(isRecommended).length + " rekommenderas" : "";
    var missing = ready ? state.assignments.filter(function (row) { return !row.analysis; }).length : 0;
    button.hidden = topCollapsed() || !ready || (!missing && !state.running);
    button.disabled = !!(state && state.running);
    button.textContent = state && state.running ? "Analyserar…" : "Analysera med AI (" + missing + ")";
  }

  function topRowId(summary, row) { return "top-row-" + summary.id + "-" + row.assignmentId; }

  function refreshTopRow(summary, row) {
    var existing = el(topRowId(summary, row));
    if (existing) existing.replaceWith(buildTopRow(summary, row));
    updateTopHead(summary, topLists[summary.id]);
  }

  function runTopAnalysis(summary, state) {
    if (!state || state.running || state.error) return;
    var queue = state.assignments.filter(function (row) { return !row.analysis; });
    if (!queue.length) return;
    state.running = true;
    updateTopHead(summary, state);
    function next() {
      var row = queue.shift();
      if (!row) return Promise.resolve();
      row.pending = true; row.aiError = false;
      refreshTopRow(summary, row);
      return request("/candidates/" + summary.id + "/top-assignments/" + row.assignmentId + "/ai-analysis",
        { method: "POST", headers: { "X-Trynet-Request": "1" } })
        .then(function (result) { row.analysis = result; })
        .catch(function () { row.aiError = true; })
        .then(function () { row.pending = false; refreshTopRow(summary, row); return next(); });
    }
    var workers = [];
    for (var i = 0; i < TOP_PARALLEL; i++) workers.push(next());
    Promise.all(workers).then(function () { state.running = false; updateTopHead(summary, state); });
  }

  function span(className, text) { var s = document.createElement("span"); s.className = className; s.textContent = text; return s; }
  function shortDate(value) { var d = new Date(value); return d.getDate() + " " + MONTHS[d.getMonth()]; }

  function topTag(row) {
    var verdict = verdictOf(row);
    if (row.pending) return span("t10-tag t10-tag--busy", "Analyserar…");
    if (!row.analysis) { var none = span("t10-tag t10-tag--none", "–"); none.title = "Ingen analys"; return none; }
    if (!verdict) return span("t10-tag t10-tag--abstain", "AI:n avstår");
    var kind = { Recommended: "rec", Possible: "possible", Abstain: "abstain" }[verdict.recommendation] || "possible";
    return span("t10-tag t10-tag--" + kind, TrynetAi.labels[verdict.recommendation] || verdict.recommendation);
  }

  function buildTopRow(summary, row) {
    var item = document.createElement("li");
    item.className = "t10-row" + (isRecommended(row) && !row.pending ? " is-rec" : "") + (row.open ? " open" : "");
    item.id = topRowId(summary, row);
    var bodyId = topRowId(summary, row) + "-body";
    var head = document.createElement("button"); head.type = "button"; head.className = "t10-head";
    head.setAttribute("aria-expanded", row.open ? "true" : "false"); head.setAttribute("aria-controls", bodyId);
    var chevron = span("t10-chevron", "▶"); chevron.setAttribute("aria-hidden", "true");
    head.append(chevron, span("t10-title", row.title), topTag(row),
      span("t10-count", row.matchCount + (row.matchCount === 1 ? " kompetens" : " kompetenser")),
      span("t10-source", window.TrynetSources.describe(row.source, row.mailBroker) + " · " + shortDate(row.date)));
    item.appendChild(head);
    if (row.aiError) {
      var failed = document.createElement("div"); failed.className = "t10-error ai-rating-error"; failed.setAttribute("role", "status");
      failed.textContent = "Kunde inte hämta AI-analysen. Försök igen."; item.appendChild(failed);
    }
    var body = document.createElement("div"); body.className = "t10-body"; body.id = bodyId; body.hidden = !row.open;
    fillTopRowBody(body, row);
    item.appendChild(body);
    head.onclick = function () {
      row.open = !row.open;
      item.classList.toggle("open", row.open); head.setAttribute("aria-expanded", row.open ? "true" : "false"); body.hidden = !row.open;
    };
    return item;
  }

  function fillTopRowBody(body, row) {
    var analysis = row.pending ? null : row.analysis, verdict = analysis && verdictOf(row);
    if (analysis && analysis.abstainAll) {
      body.appendChild(paragraph("t10-rationale", "AI:n avstår: " + (analysis.abstainReason || "otillräckligt underlag.")
        + (analysis.listingGaps && analysis.listingGaps.length ? " Saknas: " + analysis.listingGaps.join(", ") + "." : "")));
    }
    if (verdict && verdict.rationale) body.appendChild(paragraph("t10-rationale", verdict.rationale));

    var foot = document.createElement("div"); foot.className = "t10-foot";
    foot.appendChild(span("t10-skills", row.matchedCompetences.join(", ")));
    if (row.url) {
      var link = document.createElement("a"); link.href = row.url; link.target = "_blank"; link.rel = "noopener";
      link.textContent = "Annonsen ↗"; foot.appendChild(link);
    }
    var commentBox = null;
    if (analysis) {
      var date = span("t10-date", shortDate(analysis.createdAt));
      date.title = TrynetAi.analysisDateText(analysis.createdAt) + " · Modell " + (analysis.modelId || "okänd") + " · Prompt " + (analysis.promptVersion || "okänd");
      foot.appendChild(date);
      if (analysis.analysisId) {
        var icons = document.createElement("span"); icons.className = "t10-icons";
        if (verdict) {
          var rating = TrynetAi.buildRatingButtons(analysis.analysisId, verdict.candidateId, verdict.myRating || null);

          var thumbs = rating.querySelectorAll(".ai-rating-btn");
          new MutationObserver(function () {
            verdict.myRating = thumbs[0].getAttribute("aria-pressed") === "true" ? "up"
              : thumbs[1].getAttribute("aria-pressed") === "true" ? "down" : null;
          }).observe(rating, { attributes: true, subtree: true, attributeFilter: ["aria-pressed"] });
          icons.appendChild(rating);
        }
        var comment = document.createElement("button"); comment.type = "button"; comment.className = "ai-rating-btn t10-comment-btn";
        comment.textContent = "💬"; comment.title = "Kommentera analysen"; comment.setAttribute("aria-label", "Kommentera analysen");
        commentBox = TrynetAi.buildCommentBox(analysis.analysisId);
        function showComment() { comment.setAttribute("aria-pressed", row.commenting ? "true" : "false"); commentBox.hidden = !row.commenting; }
        comment.onclick = function () {
          row.commenting = !row.commenting; showComment();
          if (row.commenting) commentBox.querySelector("textarea").focus();
        };
        showComment();
        icons.appendChild(comment);
        foot.appendChild(icons);
      } else {
        foot.appendChild(span("ai-feedback-status", "Analysen kunde inte sparas, så feedback går inte att lämna på den."));
      }
    }
    body.appendChild(foot);
    if (commentBox) body.appendChild(commentBox);
    if (analysis && analysis.isFake) body.appendChild(paragraph("ai-fake-notice", "Testsvar från fejkad klient — ingen riktig AI-bedömning."));
  }
  function paragraph(className, text) { var p = document.createElement("p"); p.className = className; p.textContent = text; return p; }

  function availableTerms() {
    var available = terms.slice();
    selected.forEach(function (id) {
      if (!terms.some(function (t) { return t.id === id; }))
        available.push({ id: id, name: "Borttagen kompetens – avmarkera före sparande", synonyms: [] });
    });
    return available;
  }

  function renderSkills() {
    var container = el("candidateSkills"); container.replaceChildren();
    pending.forEach(function (item) { container.appendChild(renderPending(item)); });
    availableTerms().forEach(function (term) {
      var label = document.createElement("label"), checkbox = document.createElement("input");
      label.dataset.search = (term.name + " " + term.synonyms.map(function (s) { return s.name; }).join(" ")).toLocaleLowerCase("sv");
      checkbox.type = "checkbox"; checkbox.checked = selected.has(term.id);
      checkbox.onchange = function () { if (checkbox.checked) selected.add(term.id); else selected.delete(term.id); dirty = true; };
      label.append(checkbox, document.createTextNode(" " + term.name)); container.appendChild(label);
    });
    if (!container.childNodes.length) container.textContent = "Kompetenslistan är tom.";
    jumpToMatch(0);
  }

  function renderPending(item) {
    var box = document.createElement("div"); box.className = "skill-pending"; box.dataset.key = item.key;
    var label = document.createElement("label"), checkbox = document.createElement("input");
    label.dataset.search = item.name.toLocaleLowerCase("sv");
    checkbox.type = "checkbox"; checkbox.checked = true;
    checkbox.onchange = function () {
      pending = pending.filter(function (p) { return p !== item; }); dirty = true;
      renderSkills(); el("skillAddStatus").textContent = item.name + " är borttagen. Ingenting har skapats.";
    };
    var tag = document.createElement("span"); tag.className = "skill-pending-tag";
    tag.textContent = item.kind === "new" ? "Ny – skapas när du sparar" : "Flyttas från " + item.term.name + " när du sparar";
    label.append(checkbox, document.createTextNode(" " + item.name + " "), tag);
    box.appendChild(label);
    if (item.error) {
      var error = document.createElement("div"); error.className = "skill-pending-error"; error.setAttribute("role", "alert");
      var text = document.createElement("p"); text.textContent = item.error; error.appendChild(text);
      if (item.suggestion) {
        var s = item.suggestion;
        error.appendChild(button("Välj " + s.name + " i stället", function () {
          pending = pending.filter(function (p) { return p !== item; });
          chooseTerm(s.id, s.name + " är vald i stället för den nya.");
        }));
      }
      box.appendChild(error);
    }
    return box;
  }
  var matchIndex = 0;
  function jumpToMatch(step) {
    var container = el("candidateSkills");
    var query = el("skillSearch").value.trim().toLocaleLowerCase("sv");
    var labels = Array.from(container.querySelectorAll("label"));
    var hits = labels.filter(function (l) { return query && l.dataset.search.includes(query); });
    labels.forEach(function (l) { l.classList.toggle("skill-match", hits.indexOf(l) !== -1); l.classList.remove("skill-current"); });
    renderAddArea();
    if (!query) { el("skillJumpStatus").textContent = ""; return; }
    if (!hits.length) { el("skillJumpStatus").textContent = "Inga kompetenser matchar sökningen."; return; }
    matchIndex = step ? (matchIndex + step) % hits.length : 0;
    var hit = hits[matchIndex]; hit.classList.add("skill-current");
    container.scrollTop = hit.offsetTop - container.clientHeight / 3;
    el("skillJumpStatus").textContent = hits.length === 1 ? "1 träff." : "Träff " + (matchIndex + 1) + " av " + hits.length + ". Tryck Enter för nästa.";
  }

  function normalizeName(name) { return name.trim().toUpperCase(); }

  function capitalizeFirst(name) { return name.charAt(0).toLocaleUpperCase("sv") + name.slice(1); }
  function findPending(name) {
    var key = normalizeName(name);
    return pending.find(function (p) { return normalizeName(p.name) === key; });
  }
  function findExact(name) {
    var key = normalizeName(name), found = null;
    terms.some(function (t) {
      if (normalizeName(t.name) === key) { found = { term: t }; return true; }
      var synonym = t.synonyms.find(function (s) { return normalizeName(s.name) === key; });
      if (synonym) { found = { term: t, synonym: synonym }; return true; }
      return false;
    });
    return found;
  }
  function button(text, onclick) {
    var b = document.createElement("button"); b.type = "button"; b.className = "btn-refresh";
    b.textContent = text; b.onclick = onclick; return b;
  }
  function renderAddArea() {
    var area = el("skillAddArea"), typed = el("skillSearch").value.trim();
    area.replaceChildren();
    var found = typed ? findExact(typed) : null;

    if (!typed || findPending(typed) || (found && !found.synonym)) { area.hidden = true; return; }
    area.hidden = false;
    if (!found) {
      area.appendChild(button("Lägg till ”" + typed + "”", function () { addTerm(typed); }));
      return;
    }
    var x = found.synonym.name, y = found.term.name;
    var box = document.createElement("div"); box.className = "skill-synonym-choice"; box.setAttribute("role", "group");
    var text = document.createElement("p");
    var actions = document.createElement("div"); actions.className = "skill-synonym-actions";
    actions.append(button("Välj " + y, function () { chooseTerm(found.term.id, y + " är vald."); }));

    if (isAdmin) {
      text.textContent = x + " finns redan som synonym till " + y + ". Välj " + y + ", eller gör " + x +
        " till en egen kompetens. Den tas då bort som synonym från " + y + ".";
      actions.append(button("Gör " + x + " till egen kompetens", function () { promoteSynonym(found.term, found.synonym); }));
    } else {
      text.textContent = x + " finns redan som synonym till " + y + ". Välj " + y + ".";
    }
    box.append(text, actions); area.appendChild(box);
  }
  function chooseTerm(id, message) {
    selected.add(id); dirty = true;
    renderSkills(); el("skillAddStatus").textContent = message;
  }
  function markPending(item, message) {
    pending.push(item); dirty = true;
    renderSkills(); el("skillAddStatus").textContent = message; el("skillSearch").focus();
  }
  function addTerm(typed) {
    var name = capitalizeFirst(typed);
    markPending({ key: "n" + (++pendingSeq), kind: "new", name: name },
      name + " läggs till i kompetenslistan när du sparar kandidaten.");
  }

  function promoteSynonym(term, synonym) {
    markPending({ key: "p" + (++pendingSeq), kind: "promote", name: synonym.name, term: term, synonym: synonym },
      synonym.name + " blir en egen kompetens när du sparar kandidaten. Den tas då bort som synonym från " + term.name + ".");
  }

  async function showPendingError(error) {
    var item = pending.find(function (p) { return p.key === error.key; });
    if (!item) return null;
    try { terms = await request(vocabularyUrl()); el("reloadSkills").hidden = true; }
    catch (_) { el("reloadSkills").hidden = false; }
    var found = findExact(item.name);
    var ownSynonym = found && found.synonym && item.synonym && found.synonym.id === item.synonym.id;
    item.error = error.message;
    item.suggestion = found && !ownSynonym ? { id: found.term.id, name: found.term.name } : null;
    setSkillPanelOpen(true); el("skillSearch").value = ""; el("skillAddStatus").textContent = "";
    renderSkills();
    var box = el("candidateSkills").querySelector('[data-key="' + item.key + '"]');
    if (box) el("candidateSkills").scrollTop = box.offsetTop - 8;
    return item;
  }
  function renderSelectedSkills() {
    var box = el("selectedSkills"); box.replaceChildren();
    var chosen = availableTerms().filter(function (t) { return selected.has(t.id); })
      .concat(pending.map(function (p) { return { name: p.name + " (ny)" }; }))
      .sort(function (a, b) { return a.name.localeCompare(b.name, "sv"); });
    var heading = document.createElement("p"); heading.className = "selected-skills-heading";
    heading.textContent = chosen.length ? "Valda kompetenser (" + chosen.length + ")" : "Inga kompetenser valda.";
    box.appendChild(heading);
    if (!chosen.length) return;
    var list = document.createElement("ul");
    chosen.forEach(function (t) { var li = document.createElement("li"); li.textContent = t.name; list.appendChild(li); });
    box.appendChild(list);
  }
  function setSkillPanelOpen(open) {
    el("skillPanel").hidden = !open; el("selectedSkills").hidden = open;
    el("skillSearch").setAttribute("aria-expanded", open ? "true" : "false");
    if (!open) renderSelectedSkills();
  }

  function changedDate(value) {
    var d = new Date(value), months = ["jan", "feb", "mar", "apr", "maj", "jun", "jul", "aug", "sep", "okt", "nov", "dec"];
    if (isNaN(d.getTime())) return "";
    return d.getDate() + " " + months[d.getMonth()] + (d.getFullYear() === new Date().getFullYear() ? "" : " " + d.getFullYear());
  }
  function fill(profile, mode) {
    current = profile; conflict = false; dirty = false; editMode = mode || "admin";
    var own = editMode === "own";

    hideLeaveWarning();
    el("profileBrowser").hidden = true;
    el("candidateEditor").hidden = false;

    var modeText = own ? (profile ? "Min profil" : "Skapa min profil") : profile ? "Redigera profil" : "Ny profil";
    el("editorHeading").textContent = profile ? profile.name + " (" + profile.consultantId + ")" : modeText;
    el("candidateIdentity").textContent = profile ? modeText + " · ändrad " + changedDate(profile.updatedAt) : "Konsult-ID skapas när du sparar och ändras aldrig.";
    el("candidateIdentity").title = profile ? "Senast ändrad " + new Date(profile.updatedAt).toLocaleString("sv-SE") : "";
    el("suggestionDetails").open = false;

    el("cvImport").hidden = !!profile; el("aiBubble").hidden = true;
    el("suggestionControls").hidden = !profile || (own && !profile.isActive);
    clearSuggestions(); el("additionText").value = ""; el("additionFile").value = ""; el("additionInput").open = false;
    el("candidateTypeArea").hidden = own;
    el("candidateType").value = !own && (profile ? profile.isSubcontractor : subcontractorTab) ? "subcontractor" : "internal";
    el("candidateName").value = profile ? profile.name : "";
    el("candidateHomeLocation").value = profile ? profile.homeLocation || "" : "";
    loadHomeLocationOptions();
    el("candidateDescription").value = profile ? profile.description : "";
    lists.work.set(profile ? profile.workExperiences : []);
    lists.educations.set(profile ? profile.educations : []);
    lists.certificates.set(profile ? profile.certificates : []);
    el("candidateActive").checked = profile ? profile.isActive : true;

    el("candidateActiveArea").hidden = own;
    if (!own && el("candidateType").value === "subcontractor") {
      if (profile) el("candidateIdentity").textContent = "Redigera underkonsult · ändrad " + changedDate(profile.updatedAt);
      else el("editorHeading").textContent = "Ny underkonsult";
    }
    el("accountArea").hidden = own || !profile || profile.isSubcontractor;
    if (!own && profile) renderAccounts(profile);
    selected = new Set(profile ? profile.termIds : []); pending = [];
    el("skillSearch").value = ""; el("skillAddStatus").textContent = "";
    el("reloadCandidate").hidden = true; el("reloadSkills").hidden = true;
    el("saveCandidate").disabled = false;
    renderSkills(); setSkillPanelOpen(false);
    window.scrollTo(0, 0);
  }

  var homeLocationOptionsLoaded = false;
  function loadHomeLocationOptions() {
    if (homeLocationOptionsLoaded) return;
    homeLocationOptionsLoaded = true;
    request("/assignments/locations").then(function (result) {
      var names = result.locations.filter(function (l) { return l.kind === "place"; })
        .map(function (l) { return l.name; }).sort(function (a, b) { return a.localeCompare(b, "sv"); });
      el("homeLocationOptions").replaceChildren.apply(el("homeLocationOptions"), names.map(function (name) {
        var option = document.createElement("option"); option.value = name; return option;
      }));
    }).catch(function () { homeLocationOptionsLoaded = false; });
  }

  function closeEditor() {
    dirty = false; current = null; pending = [];
    hideLeaveWarning();
    el("candidateEditor").hidden = true;
    el("profileBrowser").hidden = false;
    renderAll();
  }
  async function openProfile(id) {
    if (busy) return;
    if (dirty && !el("candidateEditor").hidden) { guard(function () { openProfile(id); }); return; }
    lock(true);
    try {

      var result = await Promise.all([request("/admin/candidates/" + id), request("/admin/vocabulary"), request("/admin/accounts")]);
      terms = result[1]; accounts = result[2]; fill(result[0], "admin"); status("");
    } catch (error) { status(error.message, true); }
    finally { lock(false); }
  }

  async function openOwn() {
    if (busy) return;
    if (dirty && !el("candidateEditor").hidden) { guard(openOwn); return; }
    var own = ownProfile();
    lock(true);
    try {
      var result = await Promise.all([own ? request("/candidates/me") : null, request(vocabularyUrl())]);
      terms = result[1]; fill(result[0], "own"); status("");
    } catch (error) { status(error.message, true); }
    finally { lock(false); }
    if (!current && !el("candidateEditor").hidden) el("candidateName").focus();
  }

  function renderAccounts(profile) {
    var select = el("candidateAccount"); select.replaceChildren();
    var none = document.createElement("option"); none.value = ""; none.textContent = "Inget konto"; select.appendChild(none);
    accounts.forEach(function (a) {
      var option = document.createElement("option"); option.value = a.key;
      var elsewhere = a.consultantId && a.consultantId !== profile.consultantId;
      option.textContent = a.name + (elsewhere ? " (kopplad till " + a.consultantId + ")" : "");
      option.disabled = !!elsewhere;
      select.appendChild(option);
    });
    select.value = profile.accountKey || "";
  }
  el("saveAccount").onclick = async function () {
    if (busy || !current || editMode !== "admin") return;
    var key = el("candidateAccount").value || null, profileId = current.id;
    lock(true);
    try {
      var linked = await request("/admin/candidates/" + profileId + "/account", {
        method: "PUT", headers: { "Content-Type": "application/json", "X-Trynet-Request": "1" }, body: JSON.stringify({ accountKey: key })
      });
      if (current && current.id === profileId) current.accountKey = linked.accountKey;

      var result = await Promise.all([request("/candidates"), request("/admin/accounts")]);
      profiles = result[0]; accounts = result[1]; renderAll();
      if (current && current.id === profileId) renderAccounts(current);
      status(linked.accountName ? "Profilen är kopplad till " + linked.accountName + "." : "Profilen är inte kopplad till något konto.");
    } catch (error) { status(error.message, true); }
    finally { lock(false); }
  };
  el("candidateForm").addEventListener("input", function (event) {
    if (event.target.id !== "skillSearch" && event.target.id !== "candidateAccount") dirty = true;
  });
  el("candidateForm").addEventListener("submit", async function (event) {
    event.preventDefault(); if (busy || conflict) return;

    var work = lists.work.collect(), educations = lists.educations.collect(), certificates = lists.certificates.collect();
    var listError = work.error || educations.error || certificates.error;
    if (listError) { status("Kandidaten är inte sparad. " + listError, true); return; }
    var payload = { name: el("candidateName").value, homeLocation: el("candidateHomeLocation").value,
      description: el("candidateDescription").value,
      workExperiences: work.values, educations: educations.values, certificates: certificates.values,

      termIds: Array.from(selected), isActive: editMode === "own" || el("candidateActive").checked,
      isSubcontractor: editMode !== "own" && el("candidateType").value === "subcontractor",
      version: current ? current.version : null,

      newTerms: pending.filter(function (p) { return p.kind === "new"; }).map(function (p) { return { key: p.key, name: p.name }; }),
      promotions: pending.filter(function (p) { return p.kind === "promote"; })
        .map(function (p) { return { key: p.key, termId: p.term.id, synonymId: p.synonym.id }; }) };
    status("Sparar kandidatprofilen…");
    lock(true);
    try {
      var url = editMode === "own" ? "/candidates/me" : "/admin/candidates" + (current ? "/" + current.id : "");
      var saved = await request(url, {
        method: current ? "PUT" : "POST", headers: { "Content-Type": "application/json", "X-Trynet-Request": "1" }, body: JSON.stringify(payload)
      });
      var created = !current, newTerms = saved.createdTerms || [];
      if (newTerms.length) {

        try { terms = await request(vocabularyUrl()); }
        catch (_) { newTerms.forEach(function (t) { terms.push({ id: t.id, name: t.name, synonyms: [] }); }); }
      }
      var also = newTerms.length ? " Nya kompetenser: " + newTerms.map(function (t) { return t.name; }).join(", ") + "." : "";
      var before = profiles.find(function (p) { return p.id === saved.id; });
      subcontractorTab = !!saved.isSubcontractor;
      updateTabs();
      saved.isOwn = editMode === "own" || !!(before && before.isOwn);
      profiles = profiles.filter(function (p) { return p.id !== saved.id; }); profiles.push(saved);

      if (!saved.isActive && !saved.isOwn) el("showInactive").checked = true;
      closeEditor();
      selectProfile(saved.id);
      status(editMode === "own"
        ? (created ? "Din profil är sparad med konsult-ID " + saved.consultantId + "." : "Din profil är sparad.") + also
        : created ? "Kandidaten är sparad med konsult-ID " + saved.consultantId + "." + also : "Kandidatprofilen är sparad." + also);
    } catch (error) {
      if (error.code === "candidate-version-conflict") { conflict = true; el("reloadCandidate").hidden = false; }
      if (error.code === "vocabulary-conflict") el("reloadSkills").hidden = false;

      var failed = error.code === "competence-change-error" ? await showPendingError(error) : null;
      status(failed ? "Kandidaten är inte sparad, och ingen kompetens har skapats. Se felet vid " + failed.name + "." : error.message, true);
    } finally { lock(false); if (!current && !dirty && !el("candidateEditor").hidden) el("candidateName").focus(); }
  });
  function updateTabs() {
    ["internalTab", "subcontractorTab"].forEach(function (id, i) {
      var active = subcontractorTab === (i === 1);
      el(id).classList.toggle("active", active); el(id).setAttribute("aria-pressed", String(active));
    });
  }
  function switchTab(subcontractor) {
    if (!isAdmin || busy) return;
    guard(function () {
      subcontractorTab = subcontractor;
      updateTabs(); closeEditor(); selectProfile(null); status("");
    });
  }
  el("internalTab").onclick = function () { switchTab(false); };
  el("subcontractorTab").onclick = function () { switchTab(true); };
  el("newCandidate").onclick = function () { guard(function () { fill(null, "admin"); status(""); el("candidateName").focus(); }); };

  el("ownProfile").onclick = function () {
    var own = ownProfile();
    if (own) guard(function () { closeEditor(); selectProfile(own.id); }); else openOwn();
  };
  function leaveEditor() { guard(function () { closeEditor(); status(""); }); }
  el("cancelCandidate").onclick = leaveEditor;
  el("editorBack").onclick = leaveEditor;
  el("reloadCandidate").onclick = function () {
    if (!current) return;
    if (editMode === "own") { dirty = false; openOwn(); } else openProfile(current.id);
  };
  el("reloadSkills").onclick = async function () {
    if (busy) return; lock(true);
    try { terms = await request(vocabularyUrl()); renderSkills(); if (el("skillPanel").hidden) renderSelectedSkills(); status("Kompetenslistan är uppdaterad. Kontrollera dina val och spara igen."); }
    catch (error) { status(error.message, true); } finally { lock(false); }
  };

  function clearSuggestions() {
    suggestions = []; suggestionVersion = null;
    el("suggestionReview").hidden = true; el("suggestionList").replaceChildren(); el("suggestionNotes").replaceChildren();
    el("suggestionStatus").textContent = ""; el("applySuggestions").disabled = true;
  }
  function updateSuggestionButton() {
    el("applySuggestions").disabled = !el("suggestionList").querySelector("input:checked");
  }
  function renderSuggestions(result) {
    suggestions = result.suggestions || []; suggestionVersion = result.profileVersion;
    el("suggestionList").replaceChildren(); el("suggestionNotes").replaceChildren();
    var names = { competence: "Kompetens", work: "Arbetslivserfarenhet", education: "Utbildning", certificate: "Certifikat", text: "Tillägg till fritext" };
    suggestions.forEach(function (s, i) {
      var card = document.createElement("div"); card.className = "profile-suggestion";
      var label = document.createElement("label"), check = document.createElement("input");
      check.type = "checkbox"; check.value = String(i); check.onchange = updateSuggestionButton;
      var value = s.kind === "work" ? CandidateLists.describeWork(s.work) : s.value;
      var title = document.createElement("strong"); title.textContent = (names[s.kind] || "Tillägg") + ": " + value;
      label.append(check, title);
      var support = document.createElement("p"); support.className = "profile-suggestion-support";
      support.textContent = s.support + (s.kind === "competence" && !s.termId ? " · Ny kompetens i listan" : "");
      var reason = document.createElement("p"); reason.textContent = s.reason;
      card.append(label, support, reason); el("suggestionList").appendChild(card);
    });
    (result.reviewNotes || []).forEach(function (note) { var li = document.createElement("li"); li.textContent = note; el("suggestionNotes").appendChild(li); });
    el("suggestionNotes").hidden = !(result.reviewNotes || []).length;
    el("suggestionReview").hidden = false; updateSuggestionButton();
    el("suggestionStatus").textContent = suggestions.length ? suggestions.length + " förslag att granska. Inget är tillagt eller sparat." : "Inga nya tillägg hittades. Profilen är oförändrad.";
  }
  async function suggest(mode) {
    if (busy || !current || conflict) return;
    var profileId = current.id, version = current.version;
    var body = new FormData(); body.append("mode", mode); body.append("version", version);
    if (mode === "augment") {
      var file = el("additionFile").files[0], text = el("additionText").value.trim();
      if ((!file && !text) || (file && text)) { el("suggestionStatus").textContent = "Välj antingen ett CV eller klistra in text."; return; }
      if (file) {
        if (!/\.(pdf|docx)$/i.test(file.name) || file.size > 10 * 1024 * 1024) { el("suggestionStatus").textContent = "Välj en PDF eller Word-fil (.docx), högst 10 MB."; return; }
        body.append("cv", file);
      } else body.append("text", text);
    }
    clearSuggestions(); el("suggestionStatus").textContent = "Trynet tar fram förslag…"; lock(true);
    try {
      var url = editMode === "own" ? "/candidates/me/suggestions" : "/admin/candidates/" + profileId + "/suggestions";
      var result = await request(url, { method: "POST", headers: { "X-Trynet-Request": "1" }, body: body });
      if (!current || current.id !== profileId || current.version !== version) return;

      terms = await request(vocabularyUrl()); renderSkills(); if (el("skillPanel").hidden) renderSelectedSkills();
      renderSuggestions(result);
    } catch (error) { el("suggestionStatus").textContent = error.message; }
    finally { lock(false); }
  }
  el("suggestSkills").onclick = function () { suggest("skills"); };
  el("suggestFromMaterial").onclick = function () { suggest("augment"); };
  el("dismissSuggestions").onclick = clearSuggestions;
  el("applySuggestions").onclick = function () {
    if (busy || !current) return;
    if (suggestionVersion !== current.version) { el("suggestionStatus").textContent = "Profilen har ändrats. Hämta nya förslag."; return; }
    var chosen = Array.from(el("suggestionList").querySelectorAll("input:checked")).map(function (c) { return suggestions[Number(c.value)]; });
    if (!chosen.length) return;
    var work = lists.work.collect(), education = lists.educations.collect(), certificates = lists.certificates.collect();
    var error = work.error || education.error || certificates.error;
    if (error) { el("suggestionStatus").textContent = "Kontrollera raderna i formuläret först: " + error; return; }
    try {
      var merged = CandidateAdditions.merge({ termIds: Array.from(selected), newTerms: pending,
        workExperiences: work.values, educations: education.values, certificates: certificates.values,
        description: el("candidateDescription").value }, chosen, terms);

      var result = merged.profile;
      selected = new Set(result.termIds);
      pending = result.newTerms.map(function (p) { return p.key ? p : { key: "n" + (++pendingSeq), kind: "new", name: p.name }; });
      lists.work.set(result.workExperiences); lists.educations.set(result.educations); lists.certificates.set(result.certificates);
      el("candidateDescription").value = result.description;
      renderSkills(); setSkillPanelOpen(false);
      if (merged.added) dirty = true;
      clearSuggestions(); el("additionText").value = ""; el("additionFile").value = "";
      el("suggestionStatus").textContent = merged.added ? merged.added + " tillägg finns nu i formuläret. Granska och tryck på Spara." : "De valda uppgifterna finns redan i formuläret. Inget lades till.";
    } catch (error) { el("suggestionStatus").textContent = error.message; }
  };

  el("cvImportButton").onclick = function () {
    if (busy) return;
    if (dirty && !window.confirm("Fälten i formuläret ersätts med det AI:n läser ur CV:t. Vill du fortsätta?")) return;
    el("cvFile").click();
  };
  el("cvFile").onchange = async function () {
    var file = el("cvFile").files[0];
    el("cvFile").value = "";
    if (!file) return;
    if (!/\.(pdf|docx)$/i.test(file.name)) { status("Bara PDF och Word (.docx) går att läsa.", true); return; }
    if (file.size > 10 * 1024 * 1024) { status("Filen är för stor. Högst 10 MB.", true); return; }
    var body = new FormData(); body.append("cv", file);
    status("");
    showBubble({ working: true, text: "Vänta medan Trynet läser in CV…" });
    lock(true);
    try {
      var draft = await request(editMode === "own" ? "/candidates/me/from-cv" : "/admin/candidates/from-cv", { method: "POST", headers: { "X-Trynet-Request": "1" }, body: body });
      applyDraft(draft);
      status("Fälten är ifyllda från CV:t. Granska dem och tryck på Spara.");
    } catch (error) {
      var message = error.status === 413 ? "Filen är för stor. Högst 10 MB." : error.message;
      showBubble({ text: "Det gick inte att läsa CV:t. " + message });
      status(message, true);
    } finally { lock(false); }
  };

  function showBubble(options) {
    el("aiBubble").classList.toggle("ai-bubble--working", !!options.working);
    el("aiBubbleHeading").hidden = !options.done;
    el("aiBubbleSummary").textContent = options.text;
    var list = el("aiBubbleUncertain"); list.replaceChildren();
    (options.uncertain || []).forEach(function (text) { var li = document.createElement("li"); li.textContent = text; list.appendChild(li); });
    list.hidden = list.childNodes.length === 0;
    el("aiBubbleNote").textContent = options.note || "";
    el("aiBubbleNote").hidden = !options.note;
    el("aiBubble").hidden = false;
  }
  function applyDraft(draft) {
    el("candidateName").value = draft.name;
    el("candidateHomeLocation").value = draft.homeLocation || "";
    el("candidateDescription").value = draft.description;
    lists.work.set(draft.workExperiences);
    lists.educations.set(draft.educations);
    lists.certificates.set(draft.certificates);
    selected = new Set(draft.termIds);

    pending = draft.newTerms.map(function (name) { return { key: "n" + (++pendingSeq), kind: "new", name: name }; });
    renderSkills(); setSkillPanelOpen(false);
    dirty = true;
    showBubble({
      done: true, text: draft.summary, uncertain: draft.uncertain,
      note: (draft.newTerms.length ? "Nya kompetenser (" + draft.newTerms.join(", ") + ") skapas först när du sparar. " : "")
        + (draft.isFake ? "Testsvar från fejkad klient – ingen riktig AI-bedömning." : "Granska fälten innan du sparar."),
    });
  }
  el("freeTextHelpToggle").onclick = function () {
    var help = el("freeTextHelp"); help.hidden = !help.hidden;
    el("freeTextHelpToggle").setAttribute("aria-expanded", help.hidden ? "false" : "true");
  };
  el("candidateSearch").oninput = renderList; el("showInactive").onchange = renderList;
  el("skillSearch").oninput = function () { el("skillAddStatus").textContent = ""; setSkillPanelOpen(true); jumpToMatch(0); };
  el("skillSearch").onclick = function () { if (el("skillPanel").hidden) { setSkillPanelOpen(true); jumpToMatch(0); } };

  el("skillSearch").onkeydown = function (event) {
    if (event.key === "Enter") { event.preventDefault(); setSkillPanelOpen(true); jumpToMatch(1); }
    if (event.key === "Escape" && !el("skillPanel").hidden) { event.preventDefault(); setSkillPanelOpen(false); }
  };
  el("skillsDone").onclick = function () { setSkillPanelOpen(false); el("skillSearch").focus(); };
  window.addEventListener("beforeunload", function (event) { if (dirty || busy) { event.preventDefault(); event.returnValue = ""; } });
  (async function () {
    lock(true);
    try {
      var session = await fetch("/session").then(function (res) { return res.ok ? res.json() : {}; }).catch(function () { return {}; });
      isAdmin = session.isAdmin === true;
      var result = await Promise.all([request("/candidates"), isAdmin ? request("/admin/vocabulary") : []]);
      profiles = result[0]; terms = result[1]; renderAll(); el("candidateContent").hidden = false; status("");
    } catch (error) { status(error.message, true); } finally { lock(false); }
    openProfileFromHash();
  })();
})();
