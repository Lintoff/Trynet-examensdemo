(function () {
  "use strict";

  var MONTHS = ["jan", "feb", "mar", "apr", "maj", "jun", "jul", "aug", "sep", "okt", "nov", "dec"];

  var SOURCE_LABELS = window.TrynetSources.labels;
  var REFRESHABLE_SOURCES = ["DemoSourceA"];

  var notAssessableText = window.TrynetAi.notAssessableText;
  var renderAiResult = window.TrynetAi.renderResult;

  function formatShortDate(iso, upper) {
    if (!iso) return "—";
    var d = new Date(iso);
    if (isNaN(d.getTime())) return "—";
    var text = d.getDate() + " " + MONTHS[d.getMonth()];
    return upper ? text.toUpperCase() : text;
  }
  function escHtml(s) {
    return (s || "").replace(/[&<>"']/g, function (ch) {
      return { "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;" }[ch];
    });
  }

  var state = {
    assignments: [],

    highlightId: null,
    vocabulary: [],
    activeKeywords: {},
    activeSources: {},

    locations: [],
    locationById: {},
    locationsByAssignment: {},
    activeLocations: {},

    unmatchedMode: "hide",

    topScores: null,
    candidateFilter: "",
    includeSubcontractors: false,
    sort: { column: null, direction: null },

    saved: [],
    savedIds: {},
    showSaved: false,

    rowsStale: false,
  };

  var SORT_KEYS = {
    title: function (a) { return (a.title || "").toLowerCase() || null; },
    location: function (a) { return (a.location || "").toLowerCase() || null; },
    source: function (a) { return (SOURCE_LABELS[a.source] || a.source || "").toLowerCase() || null; },
    publishedAt: function (a) { return a.publishedAt ? new Date(a.publishedAt).getTime() : null; },
    match: function (a) { return topScoreFor(a.id); },
  };
  var DEFAULT_SORT_DIRECTION = { title: "asc", location: "asc", source: "asc", publishedAt: "desc", match: "desc", price: "desc" };

  var CURRENCY_SUFFIX = { SEK: " kr", EUR: " €" };
  var UNIT_SUFFIX = { hour: "/h", day: "/dag", month: "/mån", fixed: " totalt" };
  function formatAmount(value) {
    return Number(value).toLocaleString("sv-SE", { maximumFractionDigits: 2 });
  }

  function priceText(p) {
    if (!p) return { text: "–", muted: true };
    if (p.status === "no_amount") return { text: "Enligt annons", muted: true };
    if (p.status !== "amount" || p.max === null || p.max === undefined) return { text: "–", muted: true };
    var amount = p.min !== null && p.min !== p.max ? formatAmount(p.min) + "–" + formatAmount(p.max) : formatAmount(p.max);
    var prefix = p.kind === "cap" && p.min === p.max ? "max " : p.kind === "approx" ? "ca " : "";
    var currency = CURRENCY_SUFFIX[p.currency] || "";
    return { text: prefix + amount + currency + (UNIT_SUFFIX[p.unit] || ""), muted: false };
  }

  function priceGroup(p) {
    if (p && p.status === "amount" && p.max !== null && p.max !== undefined) {
      return p.currency === "SEK" && p.unit === "hour" ? 0 : 1;
    }
    return p && p.status === "no_amount" ? 2 : 3;
  }
  function comparePrice(direction) {
    var sign = direction === "asc" ? 1 : -1;
    return function (a, b) {
      var ga = priceGroup(a.price), gb = priceGroup(b.price);
      if (ga !== gb) return ga - gb;
      if (ga > 1) return 0;
      return (a.price.max - b.price.max) * sign;
    };
  }

  function topScoreFor(id) {
    if (!state.topScores) return null;
    var top = state.topScores[id];
    return top === undefined ? null : top;
  }

  function compareBy(column, direction) {
    if (column === "price") return comparePrice(direction);
    var getKey = SORT_KEYS[column];
    var sign = direction === "asc" ? 1 : -1;
    return function (a, b) {
      var ka = getKey(a), kb = getKey(b);
      var aMissing = ka === null || ka === undefined;
      var bMissing = kb === null || kb === undefined;
      if (aMissing && bMissing) return 0;
      if (aMissing) return 1;
      if (bMissing) return -1;
      if (ka < kb) return -1 * sign;
      if (ka > kb) return 1 * sign;
      return 0;
    };
  }

  function updateSortIndicators() {
    document.querySelectorAll(".th-sort").forEach(function (btn) {
      btn.classList.remove("sort-asc", "sort-desc");
      if (btn.dataset.sort === state.sort.column) {
        btn.classList.add(state.sort.direction === "asc" ? "sort-asc" : "sort-desc");
      }
    });
  }

  var includeSubcontractorsEl = document.getElementById("includeSubcontractors");
  var subcontractorIds = new Set();
  function candidateScopeQuery() { return "?includeSubcontractors=" + state.includeSubcontractors; }
  var keywordToggleBtn = document.getElementById("keywordToggle");
  var keywordPanelEl = document.getElementById("keywordPanel");
  var keywordSearchEl = document.getElementById("keywordSearch");
  var keywordGroupsEl = document.getElementById("keywordGroups");
  var keywordCountEl = document.getElementById("keywordCount");
  var selectAllKeywordsBtn = document.getElementById("selectAllKeywords");
  var selectNoneKeywordsBtn = document.getElementById("selectNoneKeywords");
  var sourceChipsEl = document.getElementById("sourceChips");
  var sourceToggleBtn = document.getElementById("sourceToggle");
  var sourcePanelEl = document.getElementById("sourcePanel");
  var sourceCountEl = document.getElementById("sourceCount");
  var headerStatsEl = document.getElementById("headerStats");
  var tableBodyEl = document.getElementById("tableBody");
  var statusEl = document.getElementById("statusMessage");
  var assignmentSearchEl = document.getElementById("assignmentSearch");
  var resultCountEl = document.getElementById("resultCount");
  var refreshBtn = document.getElementById("refreshBtn");
  var mailImportBtn = document.getElementById("mailImportBtn");
  var addToggleBtn = document.getElementById("addToggle");
  var addPanelEl = document.getElementById("addPanel");
  var addUrlEl = document.getElementById("addUrl");
  var addPasteEl = document.getElementById("addPaste");
  var addReasonEl = document.getElementById("addReason");
  var addTitleEl = document.getElementById("addTitle");
  var addTextEl = document.getElementById("addText");
  var addErrorEl = document.getElementById("addError");
  var addSubmitBtn = document.getElementById("addSubmit");
  var addCancelBtn = document.getElementById("addCancel");
  var selectAllSourcesBtn = document.getElementById("selectAllSources");
  var selectNoneSourcesBtn = document.getElementById("selectNoneSources");
  var unmatchedModeEl = document.getElementById("unmatchedMode");
  var unmatchedLabelEl = document.getElementById("unmatchedLabel");
  var candidateFilterEl = document.getElementById("candidateFilter");
  var savedToggleBtn = document.getElementById("savedToggle");
  var locationToggleBtn = document.getElementById("locationToggle");
  var locationPanelEl = document.getElementById("locationPanel");
  var locationCountEl = document.getElementById("locationCount");
  var locationSearchEl = document.getElementById("locationSearch");
  var locationGroupsEl = document.getElementById("locationGroups");
  var selectAllLocationsBtn = document.getElementById("selectAllLocations");
  var savedCountEl = document.getElementById("savedCount");

  function showStatus(message, isError) {
    if (!message) {
      statusEl.hidden = true;
      return;
    }
    statusEl.hidden = false;
    statusEl.textContent = message;
    statusEl.className = "status-message" + (isError ? " error" : "");
  }

  function updateKeywordCount() {
    var active = state.vocabulary.filter(function (t) { return state.activeKeywords[t]; }).length;
    keywordCountEl.textContent = "(" + active + "/" + state.vocabulary.length + ")";
  }

  function visibleVocabularyTerms() {
    var query = (keywordSearchEl.value || "").trim().toLowerCase();
    if (!query) return state.vocabulary;
    return state.vocabulary.filter(function (term) { return term.toLowerCase().indexOf(query) !== -1; });
  }

  function renderKeywordChips() {
    keywordGroupsEl.innerHTML = "";
    var row = document.createElement("div");
    row.className = "chip-row";
    visibleVocabularyTerms().forEach(function (term) {
      var btn = document.createElement("button");
      btn.type = "button";
      btn.className = "chip";
      btn.appendChild(document.createTextNode(term + " "));
      btn.appendChild(countSpan("keywords", term));
      btn.setAttribute("aria-pressed", state.activeKeywords[term] ? "true" : "false");
      btn.addEventListener("click", function () {
        state.activeKeywords[term] = !state.activeKeywords[term];
        btn.setAttribute("aria-pressed", state.activeKeywords[term] ? "true" : "false");
        updateKeywordCount();
        runFilter();
      });
      row.appendChild(btn);
    });
    keywordGroupsEl.appendChild(row);
    updateKeywordCount();
  }

  function setKeywordPanelOpen(open) {
    keywordPanelEl.hidden = !open;
    keywordToggleBtn.setAttribute("aria-expanded", open ? "true" : "false");
    if (open) { setSourcePanelOpen(false); setLocationPanelOpen(false); closeSearchesPanel(); }
  }

  function setSourcePanelOpen(open) {
    sourcePanelEl.hidden = !open;
    sourceToggleBtn.setAttribute("aria-expanded", open ? "true" : "false");
    if (open) { setKeywordPanelOpen(false); setLocationPanelOpen(false); closeSearchesPanel(); }
  }

  function setLocationPanelOpen(open) {
    locationPanelEl.hidden = !open;
    locationToggleBtn.setAttribute("aria-expanded", open ? "true" : "false");

    if (open) renderLocationChips();
    if (open) { setKeywordPanelOpen(false); setSourcePanelOpen(false); closeSearchesPanel(); }
  }

  function locationKeysFor(item) {
    var ids = state.locationsByAssignment[item.id] || [];
    var keys = {};
    ids.forEach(function (id) {
      keys[id] = true;
      var loc = state.locationById[id];
      if (loc && loc.countyId) keys[loc.countyId] = true;
    });
    if (ids.length === 0) keys[(item.location || "").trim() ? "other" : "none"] = true;
    return keys;
  }

  function activeLocationKeys() {
    return Object.keys(state.activeLocations).filter(function (k) { return state.activeLocations[k]; });
  }

  function matchesLocation(item) {
    var active = activeLocationKeys();
    if (active.length === 0) return true;
    var keys = locationKeysFor(item);
    return active.some(function (k) { return keys[k]; });
  }

  var LOCATION_SPECIAL = { none: "Ort saknas", other: "Annan ort" };
  function locationName(key) {
    if (LOCATION_SPECIAL[key]) return LOCATION_SPECIAL[key];
    var loc = state.locationById[key];
    return loc ? loc.name : null;
  }

  function updateLocationCount() {
    var n = activeLocationKeys().length;
    locationCountEl.textContent = n ? "(" + n + ")" : "";
  }

  function renderLocationChips() {
    locationGroupsEl.replaceChildren();
    var counts = computePanelCounts().location;
    var query = foldText(locationSearchEl.value.trim());
    function entry(key, name) { return { key: key, name: name, count: counts[key] || 0 }; }
    function keep(e) {
      return (e.count > 0 || state.activeLocations[e.key]) && (!query || foldText(e.name).indexOf(query) !== -1);
    }
    function byCount(a, b) { return b.count - a.count || a.name.localeCompare(b.name, "sv"); }
    var groups = [
      { title: "Distans och hybrid", kinds: ["remote", "hybrid"] },
      { title: "Län", kinds: ["county"] },
      { title: "Orter", kinds: ["place"] },
    ].map(function (g) {
      return { title: g.title, items: state.locations
        .filter(function (l) { return g.kinds.indexOf(l.kind) !== -1; })
        .map(function (l) { return entry(l.id, l.name); }) };
    });
    groups.push({ title: "Övrigt", items: [entry("none", LOCATION_SPECIAL.none), entry("other", LOCATION_SPECIAL.other)] });
    var shown = 0;
    groups.forEach(function (g) {
      var items = g.items.filter(keep).sort(byCount);
      if (!items.length) return;
      shown += items.length;
      var heading = document.createElement("p");
      heading.className = "keyword-group-label";
      heading.textContent = g.title;
      locationGroupsEl.appendChild(heading);
      var row = document.createElement("div");
      row.className = "chip-row";
      items.forEach(function (e) {
        var btn = document.createElement("button");
        btn.type = "button";
        btn.className = "chip";
        btn.appendChild(document.createTextNode(e.name + " "));
        btn.appendChild(countSpan("location", e.key));
        btn.setAttribute("aria-pressed", state.activeLocations[e.key] ? "true" : "false");
        btn.addEventListener("click", function () {
          state.activeLocations[e.key] = !state.activeLocations[e.key];
          btn.setAttribute("aria-pressed", state.activeLocations[e.key] ? "true" : "false");
          updateLocationCount();
          runFilter();
        });
        row.appendChild(btn);
      });
      locationGroupsEl.appendChild(row);
    });
    if (!shown) {
      var none = document.createElement("p");
      none.className = "keyword-group-label";
      none.textContent = query ? "Ingen ort matchar sökningen." : "Inga orter.";
      locationGroupsEl.appendChild(none);
    }
    updateLocationCount();
  }

  async function loadLocations() {
    var response = await fetch("/assignments/locations", { cache: "no-store" });
    if (!response.ok) throw new Error("GET /assignments/locations gav " + response.status);
    var body = await response.json();
    state.locations = body.locations;
    state.locationById = {};
    body.locations.forEach(function (l) { state.locationById[l.id] = l; });
    state.locationsByAssignment = body.byAssignment || {};
  }

  function closeSearchesPanel() {
    if (window.TrynetSavedSearches) window.TrynetSavedSearches.close();
  }

  function updateSourceCount() {
    var sources = sourcesPresent();
    var active = sources.filter(function (s) { return state.activeSources[s]; }).length;
    sourceCountEl.textContent = "(" + active + "/" + sources.length + ")";
  }

  function sourcesPresent() {
    var seen = {};
    var order = [];
    state.assignments.forEach(function (a) {
      if (!seen[a.source]) {
        seen[a.source] = true;
        order.push(a.source);
      }
    });
    return order;
  }

  function renderSourceChips() {
    sourceChipsEl.innerHTML = "";
    var sources = sourcesPresent();
    sources.forEach(function (source) {
      if (!(source in state.activeSources)) {
        state.activeSources[source] = true;
      }
      var btn = document.createElement("button");
      btn.type = "button";
      btn.className = "chip";
      btn.appendChild(document.createTextNode((SOURCE_LABELS[source] || source) + " "));
      btn.appendChild(countSpan("source", source));
      btn.setAttribute("aria-pressed", state.activeSources[source] ? "true" : "false");
      btn.addEventListener("click", function () {
        state.activeSources[source] = !state.activeSources[source];
        btn.setAttribute("aria-pressed", state.activeSources[source] ? "true" : "false");
        updateSourceCount();
        runFilter();
      });
      sourceChipsEl.appendChild(btn);
    });
    updateSourceCount();
  }

  function renderHeaderStats() {
    if (state.assignments.length === 0) {
      headerStatsEl.textContent = "Inga uppdrag hämtade ännu";
      return;
    }
    var sources = sourcesPresent();

    var lastSeenMs = state.assignments.reduce(function (max, a) {
      if (a.source === "Manual") return max;
      var t = new Date(a.lastSeenAt).getTime();
      return t > max ? t : max;
    }, 0);
    var lastSeen = new Date(lastSeenMs);
    function pad(n) { return (n < 10 ? "0" : "") + n; }
    headerStatsEl.textContent =
      (lastSeenMs > 0
        ? "SENAST INLÄST " + formatShortDate(lastSeen.toISOString(), true) +
          " KL. " + pad(lastSeen.getHours()) + "." + pad(lastSeen.getMinutes()) + " · "
        : "") +
      sources.length + (sources.length === 1 ? " KÄLLA" : " KÄLLOR") +
      " · " + state.assignments.length + " UPPDRAG";
  }

  function buildRow(item) {
    var wrapper = document.createElement("div");
    wrapper.dataset.id = item.id;

    var line = document.createElement("div");
    line.className = "row-line";

    var titleCell = document.createElement("div");
    titleCell.className = "row-title";
    titleCell.appendChild(buildStar(item));

    var descriptionEl = null;
    if (item.description) {
      descriptionEl = document.createElement("div");
      descriptionEl.className = "row-description";
      descriptionEl.id = "description-" + item.id;
      descriptionEl.hidden = true;
      if (item.url) {
        var openLink = document.createElement("a");
        openLink.className = "row-description-link";
        openLink.href = item.url;
        openLink.target = "_blank";
        openLink.rel = "noopener";
        openLink.textContent = "Öppna annonsen ↗";
        descriptionEl.appendChild(openLink);
        descriptionEl.appendChild(document.createElement("br"));
      }
      descriptionEl.appendChild(document.createTextNode(item.description));

      var toggle = document.createElement("button");
      toggle.type = "button";
      toggle.className = "row-title-toggle";
      toggle.textContent = item.title;
      toggle.setAttribute("aria-expanded", "false");
      toggle.setAttribute("aria-controls", descriptionEl.id);
      toggle.addEventListener("click", function () {
        descriptionEl.hidden = !descriptionEl.hidden;
        toggle.setAttribute("aria-expanded", String(!descriptionEl.hidden));
      });
      titleCell.appendChild(toggle);
    } else if (item.url) {
      var a = document.createElement("a");
      a.href = item.url;
      a.target = "_blank";
      a.rel = "noopener";
      a.textContent = item.title;
      titleCell.appendChild(a);
    } else {
      titleCell.appendChild(document.createTextNode(item.title));
    }
    if (item.matchedTerms && item.matchedTerms.length > 0) {
      var termsEl = document.createElement("span");
      termsEl.className = "row-terms";
      termsEl.textContent = "(" + item.matchedTerms.join(", ") + ")";
      titleCell.appendChild(termsEl);
    }

    if (item.isHidden) {
      var unseen = document.createElement("span");
      unseen.className = "row-unseen";
      unseen.textContent = "Inte sett sedan " + formatShortDate(item.lastSeenAt, false);
      titleCell.appendChild(unseen);
    }
    line.appendChild(titleCell);

    var locationCell = document.createElement("div");
    locationCell.className = "row-location";
    locationCell.textContent = item.location || "—";
    line.appendChild(locationCell);

    var sourceCell = document.createElement("div");
    sourceCell.className = "row-source";
    sourceCell.textContent = window.TrynetSources.describe(item.source, item.mailBroker);
    line.appendChild(sourceCell);

    var priceCell = document.createElement("div");
    priceCell.className = "row-price";
    var price = priceText(item.price);
    priceCell.textContent = price.text;
    if (price.muted) priceCell.classList.add("row-price--muted");
    if (item.price && item.price.quote) priceCell.title = "I annonsen: " + item.price.quote;
    line.appendChild(priceCell);

    var dateCell = document.createElement("div");
    dateCell.className = "row-date";
    dateCell.textContent = formatShortDate(item.publishedAt, false);
    line.appendChild(dateCell);

    var matchCell = document.createElement("div");
    matchCell.className = "row-match";
    var top = topScoreFor(item.id);
    var matchBtn = null;
    if (top === null) {
      var none = document.createElement("span");
      none.className = "match-none";
      none.textContent = "–";
      matchCell.appendChild(none);
    } else {
      matchBtn = document.createElement("button");
      matchBtn.type = "button";
      matchBtn.className = "btn-match";
      matchBtn.textContent = String(top);
      matchBtn.setAttribute("aria-label", top + (top === 1 ? " matchande kompetens" : " matchande kompetenser") + ", visa kandidaterna");
      matchBtn.setAttribute("aria-expanded", "false");
      matchCell.appendChild(matchBtn);
    }
    line.appendChild(matchCell);

    wrapper.appendChild(line);
    if (descriptionEl) wrapper.appendChild(descriptionEl);

    var expanded = document.createElement("div");
    expanded.className = "row-expanded";
    expanded.hidden = true;
    wrapper.appendChild(expanded);

    var loaded = false;
    function loadMatches() {
      loaded = true;
      expanded.textContent = "Matchar…";
      fetch("/assignments/" + item.id + "/matches" + candidateScopeQuery())
        .then(async function (res) {
          if (!res.ok) throw new Error(("HTTP " + res.status));
          return res.json();
        })
        .then(function (result) {

          if (!result.assessable) {
            expanded.textContent = notAssessableText(result.notAssessableReason);
            return;
          }

          renderMatchResult(expanded, result.candidates, result.zeroScoreCount);
          buildAiSection(expanded, item.id);
        })
        .catch(function (err) {
          loaded = false;
          expanded.textContent = "Kunde inte hämta matchning: " + err.message;
        });
    }

    if (matchBtn) {
      matchBtn.addEventListener("click", function () {
        expanded.hidden = !expanded.hidden;
        matchBtn.setAttribute("aria-expanded", expanded.hidden ? "false" : "true");
        if (!expanded.hidden && !loaded) {
          loadMatches();
        }
      });
    }

    return wrapper;
  }

  function isSaved(id) { return state.savedIds[id] === true; }

  function setStarState(btn, saved) {
    btn.textContent = saved ? "★" : "☆";
    btn.setAttribute("aria-pressed", saved ? "true" : "false");
    btn.setAttribute("aria-label", saved ? "Ta bort från favoriter" : "Lägg till i favoriter");
    btn.title = saved ? "Ta bort från favoriter" : "Lägg till i favoriter";
  }

  function buildStar(item) {
    var btn = document.createElement("button");
    btn.type = "button";
    btn.className = "btn-star";
    setStarState(btn, isSaved(item.id));
    btn.addEventListener("click", async function () {
      var save = !isSaved(item.id);
      btn.disabled = true;
      try {
        var res = await fetch("/saved-assignments/" + item.id, {
          method: save ? "PUT" : "DELETE",
          headers: { "X-Trynet-Request": "1" },
        });
        if (!res.ok) throw new Error("HTTP " + res.status);
        await loadSaved();
        showStatus(null);

        if (state.showSaved) runFilter();
        else setStarState(btn, isSaved(item.id));
      } catch (err) {
        showStatus("Kunde inte " + (save ? "spara" : "ta bort") + " uppdraget: " + err.message, true);
      } finally {
        btn.disabled = false;
      }
    });
    return btn;
  }

  function updateSavedToggle() {
    savedToggleBtn.setAttribute("aria-pressed", state.showSaved ? "true" : "false");
    savedCountEl.textContent = "(" + state.saved.length + ")";
  }

  function runSavedView() {
    var items = state.saved.map(function (s) {
      return Object.assign({}, s.assignment, { isHidden: s.isHidden });
    });
    if (items.length === 0) {
      tableBodyEl.innerHTML = '<div class="empty-state">Inga favoriter än. Tryck på stjärnan ☆ på ett uppdrag.</div>';
      showResultCount(0);
      return;
    }
    var ctx = filterContext();
    items = items.filter(function (item) { return passesFilters(item, ctx, null); });
    if (items.length === 0) {
      tableBodyEl.innerHTML = '<div class="empty-state">' + (state.candidateFilter
        ? "Inga favoriter där den valda kandidaten har en matchande kompetens."
        : activeLocationKeys().length
        ? "Inga favoriter på de valda orterna."
        : "Inga favoriter matchar sökningen.") + '</div>';
      resultCountEl.hidden = false;
      resultCountEl.textContent = "Visar 0 favoriter";
      return;
    }
    if (state.sort.column) {
      items = items.slice().sort(compareBy(state.sort.column, state.sort.direction));
    }
    items.forEach(function (item) {
      tableBodyEl.appendChild(rowFor(item));
    });
    resultCountEl.hidden = false;
    resultCountEl.textContent = "Visar " + items.length + (items.length === 1 ? " favorit" : " favoriter");
  }

  function buildExplanation(breakdown) {
    var box = document.createElement("div");
    box.className = "match-explanation";
    box.hidden = true;
    box.textContent = breakdown && breakdown.length > 0
      ? breakdown.map(function (line) { return line.description; }).join(", ")
      : "Inga matchande kompetenser.";
    return box;
  }

  function competenceText(count) {
    return count + (count === 1 ? " kompetens" : " kompetenser");
  }

  function renderMatchResult(container, ranked, zeroScoreCount) {
    container.innerHTML = "";
    if (ranked.length === 0 && !zeroScoreCount) {
      container.textContent = "Inga kandidater tillgängliga att matcha mot.";
      return;
    }
    var list = document.createElement("ul");
    list.className = "match-result-list";
    ranked.forEach(function (m) {
      var li = document.createElement("li");
      li.className = "match-result-item";

      var row = document.createElement("div");
      row.className = "match-result-row";
      row.tabIndex = 0;
      row.setAttribute("role", "button");
      row.setAttribute("aria-expanded", "false");
      row.title = "Klicka för att se de matchande kompetenserna";

      var name = document.createElement("span");
      name.className = "match-result-name";

      name.textContent = m.candidateName ? m.candidateName + " (" + m.candidateId + ")" : m.candidateId;
      var score = document.createElement("span");
      score.className = "match-result-score";
      score.textContent = competenceText(m.score);
      row.appendChild(name);
      row.appendChild(score);
      li.appendChild(row);

      var explanation = buildExplanation(m.breakdown);
      li.appendChild(explanation);

      function toggleExplanation() {
        explanation.hidden = !explanation.hidden;
        row.setAttribute("aria-expanded", explanation.hidden ? "false" : "true");
      }
      row.addEventListener("click", toggleExplanation);
      row.addEventListener("keydown", function (ev) {
        if (ev.key === "Enter" || ev.key === " ") {
          ev.preventDefault();
          toggleExplanation();
        }
      });

      list.appendChild(li);
    });
    if (ranked.length > 0) container.appendChild(list);
    if (zeroScoreCount > 0) {
      var zeroLine = document.createElement("div");
      zeroLine.className = "match-zero-count";
      zeroLine.textContent = zeroScoreCount + (zeroScoreCount === 1 ? " konsult" : " konsulter") + " utan matchande kompetens visas inte";
      container.appendChild(zeroLine);
    }
  }

  function buildAiSection(container, assignmentId) {
    var section = document.createElement("div");
    section.className = "ai-section";

    var btn = document.createElement("button");
    btn.type = "button";
    btn.className = "btn-ai-analyze";
    btn.textContent = "Analysera med AI";

    var resultEl = document.createElement("div");
    resultEl.className = "ai-result";
    resultEl.hidden = true;

    btn.addEventListener("click", function () {
      btn.disabled = true;
      btn.textContent = "Analyserar…";
      resultEl.hidden = false;
      resultEl.textContent = "Analyserar…";

      fetch("/assignments/" + assignmentId + "/ai-analysis" + candidateScopeQuery(), { method: "POST", headers: { "X-Trynet-Request": "1" } })
        .then(async function (res) {
          if (!res.ok) throw new Error(("HTTP " + res.status));
          return res.json();
        })
        .then(function (result) {

          renderAiResult(resultEl, result);
        })
        .catch(function (err) {
          resultEl.textContent = "Kunde inte hämta AI-analysen: " + err.message;
        })
        .finally(function () {
          btn.disabled = false;
          btn.textContent = "Analysera med AI";
        });
    });

    section.appendChild(btn);
    section.appendChild(resultEl);
    container.appendChild(section);
  }

  function updateUnmatchedCount(count) {
    unmatchedLabelEl.textContent = count === null
      ? "Annonser utan träff:"
      : count + (count === 1 ? " annons" : " annonser") + " utan träff:";
  }

  function showResultCount(count) {
    resultCountEl.hidden = false;
    resultCountEl.textContent = "Visar " + count + " uppdrag";
  }

  function foldText(text) {
    return (text || "").normalize("NFD").replace(/\p{M}/gu, "").toLowerCase();
  }

  function currentSearchWords() {
    return foldText(assignmentSearchEl.value).split(/\s+/).filter(function (w) { return w.length > 0; });
  }

  function matchesSearch(item, words) {
    if (words.length === 0) return true;
    var haystack = item.__searchText || (item.__searchText = foldText([item.title, item.location, item.company, item.description].join(" ")));
    return words.every(function (w) { return haystack.indexOf(w) !== -1; });
  }

  var openRows = {};

  function collectOpenRows() {
    openRows = {};
    if (state.rowsStale) {
      state.rowsStale = false;
      return;
    }
    Array.prototype.forEach.call(tableBodyEl.children, function (row) {
      if (row.dataset.id && row.querySelector(".row-expanded:not([hidden]), .row-description:not([hidden])")) {
        openRows[row.dataset.id] = row;
      }
    });
  }

  function rowFor(item) {
    var row = openRows[item.id];
    if (!row) return buildRow(item);
    row.classList.remove("row-highlight");
    return row;
  }

  function runFilter() {
    renderList();
    updatePanelCounts();
  }

  function renderList() {

    var highlightId = state.highlightId;
    state.highlightId = null;
    collectOpenRows();
    tableBodyEl.innerHTML = "";
    updateUnmatchedCount(null);
    resultCountEl.hidden = true;
    updateSavedToggle();

    if (state.showSaved) {
      runSavedView();
      return;
    }

    var activeSourceList = sourcesPresent().filter(function (s) { return state.activeSources[s]; });
    if (activeSourceList.length === 0) {
      tableBodyEl.innerHTML = '<div class="empty-state">Inga källor är markerade — välj minst en.</div>';
      showResultCount(0);
      return;
    }

    var activeKeywordSelected = state.vocabulary.some(function (t) { return state.activeKeywords[t]; });

    var ctx = filterContext();
    var searching = ctx.searching;
    var matches = state.assignments.filter(function (item) { return passesFilters(item, ctx, null); });

    if (matches.length === 0) {
      var message = state.candidateFilter
        ? "Inga uppdrag där den valda kandidaten har en matchande kompetens."
        : activeLocationKeys().length && !state.assignments.some(function (item) { return state.activeSources[item.source] && matchesLocation(item); })
        ? "Inga uppdrag på de valda orterna."
        : searching
        ? "Inga uppdrag matchar sökningen."
        : state.unmatchedMode === "only"
        ? "Inga annonser utan träff."
        : !activeKeywordSelected && state.unmatchedMode === "hide"
        ? "Inga kompetenser är markerade — välj minst en."
        : "Inga träffar med de markerade kompetenserna.";
      tableBodyEl.innerHTML = '<div class="empty-state">' + message + '</div>';
      showResultCount(0);
      return;
    }

    if (state.sort.column) {
      matches = matches.slice().sort(compareBy(state.sort.column, state.sort.direction));
    }

    matches.forEach(function (item) {
      var row = rowFor(item);
      if (item.id === highlightId) row.classList.add("row-highlight");
      tableBodyEl.appendChild(row);
    });
    showResultCount(matches.length);
  }

  function hasMarkedMatch(item) {
    return (item.matchedTerms || []).some(function (t) { return state.activeKeywords[t]; });
  }

  function filterContext() {
    var words = currentSearchWords();
    return { words: words, searching: words.length > 0 };
  }

  function baseItems() {
    return state.showSaved
      ? state.saved.map(function (s) { return Object.assign({}, s.assignment, { isHidden: s.isHidden }); })
      : state.assignments;
  }

  function passesFilters(item, ctx, except) {
    if (!state.showSaved && except !== "source" && !state.activeSources[item.source]) return false;
    if (except !== "location" && !matchesLocation(item)) return false;
    if (!matchesCandidate(item)) return false;
    if (ctx.searching) return matchesSearch(item, ctx.words);
    if (state.showSaved || except === "keywords") return true;

    if (state.unmatchedMode === "only") return !hasMarkedMatch(item);
    return state.unmatchedMode === "show" || hasMarkedMatch(item);
  }

  function computePanelCounts() {
    var ctx = filterContext();
    var counts = { source: {}, location: {}, keywords: {}, unmatched: 0 };
    function add(map, key) { map[key] = (map[key] || 0) + 1; }
    baseItems().forEach(function (item) {
      if (passesFilters(item, ctx, "source")) add(counts.source, item.source);
      if (passesFilters(item, ctx, "location")) Object.keys(locationKeysFor(item)).forEach(function (k) { add(counts.location, k); });
      if (passesFilters(item, ctx, "keywords")) {
        (item.matchedTerms || []).forEach(function (t) { add(counts.keywords, t); });
        if (!hasMarkedMatch(item)) counts.unmatched++;
      }
    });

    if (ctx.searching || state.showSaved) counts.unmatched = null;
    return counts;
  }

  var panelCounts = null;
  function countSpan(panel, key) {
    var span = document.createElement("span");
    span.className = "chip-count";
    span.dataset.countPanel = panel;
    span.dataset.countKey = key;
    if (!panelCounts) panelCounts = computePanelCounts();
    span.textContent = String(panelCounts[panel][key] || 0);
    return span;
  }

  function updatePanelCounts() {
    panelCounts = computePanelCounts();
    updateUnmatchedCount(panelCounts.unmatched);
    document.querySelectorAll(".chip-count").forEach(function (span) {
      span.textContent = String(panelCounts[span.dataset.countPanel][span.dataset.countKey] || 0);
    });
  }

  function clearHighlight() {
    tableBodyEl.querySelectorAll(".row-highlight").forEach(function (row) { row.classList.remove("row-highlight"); });
  }

  async function showAddedAssignment(id) {
    var item = state.assignments.find(function (a) { return a.id === id; });
    if (!item) return;
    state.showSaved = false;
    assignmentSearchEl.value = "";
    if (!state.activeSources[item.source]) {
      state.activeSources[item.source] = true;
      renderSourceChips();
    }
    var marked = (item.matchedTerms || []).some(function (t) { return state.activeKeywords[t]; });
    if ((!marked && state.unmatchedMode === "hide") || (marked && state.unmatchedMode === "only")) {
      state.unmatchedMode = "show";
      unmatchedModeEl.value = "show";
    }
    if (state.candidateFilter && !matchesCandidate(item)) {
      state.candidateFilter = "";
      candidateFilterEl.value = "";
      try {
        await loadTopScores();
      } catch (err) {
        showStatus("Kunde inte läsa om matchningarna: " + err.message, true);
      }
    }

    if (!matchesLocation(item)) {
      state.activeLocations = {};
      renderLocationChips();
    }

    state.highlightId = id;
    runFilter();
    var row = tableBodyEl.querySelector('[data-id="' + id + '"]');
    if (!row) return;
    row.tabIndex = -1;
    row.focus({ preventScroll: true });
    row.scrollIntoView({ behavior: "smooth", block: "center" });
  }

  async function loadAssignments() {
    var response = await fetch("/assignments");
    if (!response.ok) {
      throw new Error("GET /assignments gav " + response.status);
    }
    state.assignments = await response.json();
    state.rowsStale = true;
  }

  async function loadVocabulary() {
    var response = await fetch("/vocabulary");
    if (!response.ok) {
      throw new Error("GET /vocabulary gav " + response.status);
    }
    state.vocabulary = await response.json();
    state.vocabulary.forEach(function (term) { state.activeKeywords[term] = true; });
  }

  async function loadSaved() {
    var response = await fetch("/saved-assignments", { cache: "no-store" });
    if (!response.ok) {
      throw new Error("GET /saved-assignments gav " + response.status);
    }
    state.saved = await response.json();
    state.savedIds = {};
    state.saved.forEach(function (s) { state.savedIds[s.assignment.id] = true; });
    updateSavedToggle();
  }

  function matchesCandidate(item) {
    if (!state.candidateFilter) return true;
    var top = topScoreFor(item.id);
    return top !== null && top >= 1;
  }

  async function loadTopScores() {
    var url = "/assignments/top-scores" + candidateScopeQuery() +
      (state.candidateFilter ? "&candidate=" + encodeURIComponent(state.candidateFilter) : "");
    var response = await fetch(url);
    if (!response.ok) {
      throw new Error(
        ("GET /assignments/top-scores gav " + response.status));
    }
    var byId = {};
    (await response.json()).forEach(function (s) { byId[s.assignmentId] = s.topScore; });
    state.topScores = byId;
    state.rowsStale = true;
  }

  async function loadCandidateFilter() {
    var session = await fetch("/session").then(function (res) { return res.ok ? res.json() : {}; });
    if (session.isAdmin !== true) return;
    var response = await fetch("/candidates", { cache: "no-store" });
    if (!response.ok) throw new Error("GET /candidates gav " + response.status);
    (await response.json()).filter(function (c) { return c.isActive; }).forEach(function (c) {
      var option = document.createElement("option");
      option.value = c.consultantId;
      option.textContent = (c.isSubcontractor ? "(UK) " : "") + c.name + " (" + c.consultantId + ")";
      if (c.isSubcontractor) subcontractorIds.add(c.consultantId);
      candidateFilterEl.appendChild(option);
    });
  }

  async function refreshFromSources() {
    refreshBtn.disabled = true;
    refreshBtn.textContent = "Läser in…";
    showStatus(null);

    var results = await Promise.allSettled(
      REFRESHABLE_SOURCES.map(function (source) {
        return fetch("/fetch/" + source, { method: "POST", headers: { "X-Trynet-Request": "1" } }).then(function (res) {
          if (!res.ok) throw new Error(source + ": HTTP " + res.status);
          return res.json();
        });
      })
    );

    var failed = [];
    results.forEach(function (r, i) {
      if (r.status === "rejected") {
        failed.push(REFRESHABLE_SOURCES[i]);
      }
    });

    await reloadAfterImport();

    if (failed.length > 0) {
      showStatus("Uppdatering misslyckades för: " + failed.join(", ") + ". Övriga källor uppdaterades ändå.", true);
    }

    refreshBtn.disabled = false;
    refreshBtn.textContent = "Läs in nya uppdrag";
  }

  async function reloadAfterImport() {
    try {
      await loadAssignments();

      await loadSaved();
      await loadTopScores();
      try { await loadLocations(); } catch (err) { /* filtret Ort står kvar som det var */ }
      renderLocationChips();
      renderSourceChips();
      renderHeaderStats();
      runFilter();
      return true;
    } catch (err) {
      showStatus("Kunde inte läsa om uppdragslistan: " + err.message, true);
      return false;
    }
  }

  var RELOGIN_KEY = "trynet-graph-relogin-at";
  var RELOGIN_WINDOW_MS = 2 * 60 * 1000;
  function reloginOnce() {
    try {
      var lastAttempt = Number(window.sessionStorage.getItem(RELOGIN_KEY)) || 0;
      if (Date.now() - lastAttempt <= RELOGIN_WINDOW_MS) return false;
      window.sessionStorage.setItem(RELOGIN_KEY, String(Date.now()));
    } catch (err) {
      return false;
    }
    window.location.href = "/.auth/login/aad?post_login_redirect_uri=" +
      encodeURIComponent(window.location.pathname + window.location.search);
    return true;
  }

  function countText(count, one, many) {
    return count + " " + (count === 1 ? one : many);
  }

  function mailIssueList(subjects, reasons) {
    var list = document.createElement("ul");
    subjects.forEach(function (subject, i) {
      var li = document.createElement("li");
      li.textContent = reasons[i] ? subject + " – " + reasons[i] : subject;
      list.appendChild(li);
    });
    return list;
  }

  function showMailResult(result) {
    var subjects = result.notInterpretedSubjects || [];
    var partialSubjects = result.partialSubjects || [];
    var parts = [];
    if (result.assignmentsCreated > 0) parts.push(countText(result.assignmentsCreated, "nytt uppdrag", "nya uppdrag"));
    if (result.assignmentsUpdated > 0) parts.push(countText(result.assignmentsUpdated, "uppdaterat uppdrag", "uppdaterade uppdrag"));
    if (subjects.length > 0) parts.push(subjects.length + " kunde inte tolkas");
    if (result.ignored > 0) parts.push(result.ignored + " utan uppdrag");
    if (partialSubjects.length > 0) parts.push(partialSubjects.length + " där mejlet inte hade hela annonsen");

    var text = result.newMails === 0
      ? "Inga nya mejl."
      : countText(result.newMails, "nytt mejl", "nya mejl") + ": " + (parts.length > 0 ? parts.join(", ") : "inga uppdrag") + ".";
    if (result.hasMore) text += " Fler mejl väntar – tryck igen.";
    if (result.aiErrors > 0) text += " AI-tolkningen kunde inte slutföras. Redan inlästa uppdrag är sparade. Försök igen om en stund.";

    statusEl.hidden = false;
    statusEl.className = "status-message";
    statusEl.textContent = text;
    if (partialSubjects.length > 0) {
      var partialHeading = document.createElement("p");
      partialHeading.textContent = "Sparade – men mejlet hade inte hela annonsen:";
      statusEl.append(partialHeading, mailIssueList(partialSubjects, result.partialReasons || []));
    }
    if (subjects.length > 0) {
      var heading = document.createElement("p");
      heading.textContent = "Kunde inte tolkas:";
      statusEl.appendChild(heading);
      statusEl.appendChild(mailIssueList(subjects, result.notInterpretedReasons || []));
    }
  }

  async function importMail() {
    mailImportBtn.disabled = true;
    mailImportBtn.textContent = "Läser mejl…";
    showStatus(null);

    var response = null;
    var body = null;
    try {
      response = await fetch("/mail/import", { method: "POST", headers: { "X-Trynet-Request": "1" } });
      body = await response.json().catch(function () { return null; });
    } catch (err) {
      response = null;
    }

    if (response && response.ok && body) {
      if (await reloadAfterImport()) showMailResult(body);
    } else if (response && response.status === 401 && body && body.code === "graph-login-required") {
      if (reloginOnce()) {
        showStatus("Loggar in igen …");
        return;
      }
      showStatus("Trynet fick ingen giltig inloggning mot Microsoft 365. Logga ut och in igen.", true);
    } else if (body && typeof body.message === "string") {
      showStatus(body.message, true);
    } else {
      showStatus("Inläsningen av mejl misslyckades. Försök igen om en stund.", true);
    }

    mailImportBtn.disabled = false;
    mailImportBtn.textContent = "Läs in mejl";
  }

  function showAddPanel(open) {
    addPanelEl.hidden = !open;
    addToggleBtn.setAttribute("aria-expanded", open ? "true" : "false");
    addPasteEl.hidden = true;
    addErrorEl.hidden = true;
    addUrlEl.value = "";
    addTitleEl.value = "";
    addTextEl.value = "";
    addSubmitBtn.textContent = "Lägg till";
    if (open) addUrlEl.focus();
  }

  function showAddError(message) {
    addErrorEl.hidden = !message;
    addErrorEl.textContent = message || "";
  }

  async function addAssignment(event) {
    event.preventDefault();
    var pasting = !addPasteEl.hidden;
    var body = { url: addUrlEl.value };
    if (pasting) {
      body.title = addTitleEl.value;
      body.text = addTextEl.value;
    }
    showAddError(null);
    addSubmitBtn.disabled = true;
    addSubmitBtn.textContent = pasting ? "Sparar…" : "Läser annonsen…";

    var response = null;
    var result = null;
    try {
      response = await fetch("/assignments/manual", {
        method: "POST",
        headers: { "X-Trynet-Request": "1", "Content-Type": "application/json" },
        body: JSON.stringify(body),
      });
      result = await response.json().catch(function () { return null; });
    } catch (err) {
      response = null;
    }
    addSubmitBtn.disabled = false;
    addSubmitBtn.textContent = pasting ? "Spara" : "Lägg till";

    if (response && response.status === 201 && result) {
      showAddPanel(false);
      if (await reloadAfterImport()) {
        showStatus("Uppdraget är tillagt: " + result.title + ". ");
        var link = document.createElement("a");
        link.href = "#";
        link.className = "status-link";
        link.textContent = "Visa uppdrag";
        link.addEventListener("click", function (ev) {
          ev.preventDefault();
          showAddedAssignment(result.id);
        });
        statusEl.appendChild(link);
      }
    } else if (response && response.status === 422 && result) {
      addReasonEl.textContent = result.message;
      if (!addTitleEl.value && result.title) addTitleEl.value = result.title;
      addPasteEl.hidden = false;
      addSubmitBtn.textContent = "Spara";
      (addTitleEl.value ? addTextEl : addTitleEl).focus();
    } else if (response && response.status === 409 && result) {
      showAddError("Uppdraget finns redan: " + result.title + " (" + (SOURCE_LABELS[result.source] || result.source) + ").");
    } else if (result && typeof result.message === "string") {
      showAddError(result.message);
    } else {
      showAddError("Kunde inte lägga till uppdraget. Försök igen om en stund.");
    }
  }

  addToggleBtn.addEventListener("click", function () { showAddPanel(addPanelEl.hidden); });
  addCancelBtn.addEventListener("click", function () { showAddPanel(false); });
  addPanelEl.addEventListener("submit", addAssignment);

  var filterBarEl = document.querySelector(".filter-bar");
  filterBarEl.addEventListener("click", clearHighlight);
  filterBarEl.addEventListener("change", clearHighlight);
  filterBarEl.addEventListener("input", clearHighlight);

  assignmentSearchEl.addEventListener("input", runFilter);
  savedToggleBtn.addEventListener("click", function () {
    state.showSaved = !state.showSaved;
    runFilter();
  });
  refreshBtn.addEventListener("click", refreshFromSources);
  mailImportBtn.addEventListener("click", importMail);
  selectAllSourcesBtn.addEventListener("click", function () {
    sourcesPresent().forEach(function (s) { state.activeSources[s] = true; });
    renderSourceChips();
    runFilter();
  });
  selectNoneSourcesBtn.addEventListener("click", function () {
    sourcesPresent().forEach(function (s) { state.activeSources[s] = false; });
    renderSourceChips();
    runFilter();
  });
  document.querySelectorAll(".th-sort").forEach(function (btn) {
    btn.addEventListener("click", async function () {
      var column = btn.dataset.sort;
      if (state.sort.column === column) {
        state.sort.direction = state.sort.direction === "asc" ? "desc" : "asc";
      } else {
        state.sort.column = column;
        state.sort.direction = DEFAULT_SORT_DIRECTION[column];
      }
      updateSortIndicators();
      runFilter();
    });
  });

  keywordToggleBtn.addEventListener("click", function () {
    setKeywordPanelOpen(keywordPanelEl.hidden);
  });
  sourceToggleBtn.addEventListener("click", function () {
    setSourcePanelOpen(sourcePanelEl.hidden);
  });
  locationToggleBtn.addEventListener("click", function () {
    setLocationPanelOpen(locationPanelEl.hidden);
  });
  locationSearchEl.addEventListener("input", renderLocationChips);
  selectAllLocationsBtn.addEventListener("click", function () {
    state.activeLocations = {};
    renderLocationChips();
    runFilter();
  });

  document.addEventListener("click", function (ev) {
    if (!document.contains(ev.target)) return;
    if (!keywordPanelEl.hidden && !keywordPanelEl.contains(ev.target) && !keywordToggleBtn.contains(ev.target)) {
      setKeywordPanelOpen(false);
    }
    if (!sourcePanelEl.hidden && !sourcePanelEl.contains(ev.target) && !sourceToggleBtn.contains(ev.target)) {
      setSourcePanelOpen(false);
    }
    if (!locationPanelEl.hidden && !locationPanelEl.contains(ev.target) && !locationToggleBtn.contains(ev.target)) {
      setLocationPanelOpen(false);
    }
  });
  document.addEventListener("keydown", function (ev) {
    if (ev.key !== "Escape") return;
    if (!keywordPanelEl.hidden) { setKeywordPanelOpen(false); keywordToggleBtn.focus(); }
    if (!sourcePanelEl.hidden) { setSourcePanelOpen(false); sourceToggleBtn.focus(); }
    if (!locationPanelEl.hidden) { setLocationPanelOpen(false); locationToggleBtn.focus(); }
  });
  keywordSearchEl.addEventListener("input", renderKeywordChips);
  selectAllKeywordsBtn.addEventListener("click", function () {
    visibleVocabularyTerms().forEach(function (t) { state.activeKeywords[t] = true; });
    renderKeywordChips();
    runFilter();
  });
  selectNoneKeywordsBtn.addEventListener("click", function () {
    visibleVocabularyTerms().forEach(function (t) { state.activeKeywords[t] = false; });
    renderKeywordChips();
    runFilter();
  });
  unmatchedModeEl.addEventListener("change", function () {
    state.unmatchedMode = unmatchedModeEl.value;
    runFilter();
  });
  async function changeCandidateScope(fromCheckbox) {
    var previousCandidate = state.candidateFilter, previousInclude = state.includeSubcontractors;
    var previousScores = state.topScores;
    state.candidateFilter = candidateFilterEl.value;
    state.includeSubcontractors = includeSubcontractorsEl.checked;
    if (fromCheckbox && !state.includeSubcontractors && subcontractorIds.has(state.candidateFilter)) {
      state.candidateFilter = ""; candidateFilterEl.value = "";
    } else if (subcontractorIds.has(state.candidateFilter)) {
      state.includeSubcontractors = true;
    }
    includeSubcontractorsEl.checked = state.includeSubcontractors;
    candidateFilterEl.disabled = true; includeSubcontractorsEl.disabled = true;

    state.topScores = null; state.rowsStale = true; runFilter();
    try { await loadTopScores(); showStatus(null); }
    catch (err) {
      state.candidateFilter = previousCandidate; state.includeSubcontractors = previousInclude;
      state.topScores = previousScores;
      candidateFilterEl.value = previousCandidate; includeSubcontractorsEl.checked = previousInclude;
      showStatus("Kunde inte hämta matchningarna: " + err.message, true);
    } finally {
      candidateFilterEl.disabled = false; includeSubcontractorsEl.disabled = false; state.rowsStale = true; runFilter();
    }
  }

  var SORT_LABELS = { title: "Uppdrag", location: "Ort", source: "Källa", price: "Pris", publishedAt: "Datum", match: "Bäst match" };
  var UNMATCHED_MODES = ["hide", "show", "only"];

  function captureSearch() {
    var activeKeywords = state.vocabulary.filter(function (t) { return state.activeKeywords[t]; });
    var present = sourcesPresent();
    var activeSources = present.filter(function (s) { return state.activeSources[s]; });
    var query = {
      v: 1,
      text: assignmentSearchEl.value.trim(),
      keywords: activeKeywords.length === state.vocabulary.length ? "all" : activeKeywords,
      sources: activeSources.length === present.length ? "all" : activeSources,
      unmatched: state.unmatchedMode,
      sort: state.sort.column ? { column: state.sort.column, direction: state.sort.direction } : null,
    };
    var locations = activeLocationKeys();
    if (locations.length) query.locations = locations;
    if (state.candidateFilter) query.candidate = state.candidateFilter;
    if (state.includeSubcontractors) query.includeSubcontractors = true;
    return query;
  }

  function describeSearch(q) {
    var parts = [];
    if (q.text) parts.push("”" + q.text + "”");
    if (Array.isArray(q.keywords)) {
      parts.push(q.keywords.length === 1 ? q.keywords[0] : q.keywords.length + " kompetenser");
    }
    if (Array.isArray(q.sources)) {
      parts.push(q.sources.length === 1 ? (SOURCE_LABELS[q.sources[0]] || q.sources[0]) : q.sources.length + " källor");
    }
    if (Array.isArray(q.locations) && q.locations.length) {
      var names = q.locations.map(locationName).filter(Boolean);
      if (names.length) parts.push(names.length <= 2 ? names.join(", ") : names.length + " orter");
    }
    if (q.unmatched === "show") parts.push("med annonser utan träff");
    if (q.unmatched === "only") parts.push("bara annonser utan träff");
    if (q.candidate) {
      var option = Array.prototype.find.call(candidateFilterEl.options, function (o) { return o.value === q.candidate; });
      parts.push(option ? option.textContent : "kandidat " + q.candidate);
    }
    if (q.sort && SORT_LABELS[q.sort.column]) parts.push("sorterad på " + SORT_LABELS[q.sort.column]);
    return parts.length ? parts.join(" · ") : "Alla uppdrag";
  }

  async function applySearch(q) {
    var notes = [];
    state.showSaved = false;
    assignmentSearchEl.value = typeof q.text === "string" ? q.text : "";

    if (Array.isArray(q.keywords)) {
      var wanted = new Set(q.keywords);
      state.vocabulary.forEach(function (t) { state.activeKeywords[t] = wanted.has(t); });
      var gone = q.keywords.filter(function (t) { return state.vocabulary.indexOf(t) === -1; }).length;
      if (gone) notes.push(gone + (gone === 1 ? " kompetens" : " kompetenser") + " i sökningen finns inte längre.");
    } else {
      state.vocabulary.forEach(function (t) { state.activeKeywords[t] = true; });
    }

    var present = sourcesPresent();
    if (Array.isArray(q.sources)) {
      var sources = new Set(q.sources);
      present.forEach(function (s) { state.activeSources[s] = sources.has(s); });
    } else {
      present.forEach(function (s) { state.activeSources[s] = true; });
    }

    state.activeLocations = {};
    if (Array.isArray(q.locations)) {
      var goneLocations = 0;
      q.locations.forEach(function (k) {
        if (locationName(k)) state.activeLocations[k] = true; else goneLocations++;
      });
      if (goneLocations) notes.push(goneLocations + (goneLocations === 1 ? " ort" : " orter") + " i sökningen finns inte längre.");
    }
    locationSearchEl.value = "";
    renderLocationChips();
    state.unmatchedMode = UNMATCHED_MODES.indexOf(q.unmatched) !== -1 ? q.unmatched : "hide";
    unmatchedModeEl.value = state.unmatchedMode;
    state.sort = q.sort && (SORT_KEYS[q.sort.column] || q.sort.column === "price") && (q.sort.direction === "asc" || q.sort.direction === "desc")
      ? { column: q.sort.column, direction: q.sort.direction }
      : { column: null, direction: null };
    updateSortIndicators();
    keywordSearchEl.value = "";
    renderKeywordChips();
    renderSourceChips();

    var candidate = typeof q.candidate === "string" ? q.candidate : "";
    if (candidate && !Array.prototype.some.call(candidateFilterEl.options, function (o) { return o.value === candidate; })) {
      candidate = "";
      notes.push("Kandidaten i sökningen finns inte längre i listan.");
    }
    var include = q.includeSubcontractors === true && !includeSubcontractorsEl.closest("[hidden]");
    showStatus(notes.length ? notes.join(" ") : null);
    if (candidate !== state.candidateFilter || include !== state.includeSubcontractors) {
      candidateFilterEl.value = candidate;
      includeSubcontractorsEl.checked = include;
      await changeCandidateScope(false);
    } else {
      runFilter();
    }
  }

  async function openAssignmentFromHash() {
    var m = /^#uppdrag-([0-9a-f-]{36})$/i.exec(location.hash);
    if (!m) return;
    var id = m[1].toLowerCase();
    if (!state.assignments.some(function (a) { return a.id === id; })) {
      showStatus("Uppdraget finns inte i listan längre. Det kan vara dolt för att det inte har setts på ett tag.", true);
      return;
    }
    await showAddedAssignment(id);
    var toggle = tableBodyEl.querySelector('[data-id="' + id + '"] .row-title-toggle');
    if (toggle && toggle.getAttribute("aria-expanded") !== "true") toggle.click();
  }

  window.addEventListener("hashchange", function () { openAssignmentFromHash(); });

  candidateFilterEl.addEventListener("change", function () { changeCandidateScope(false); });
  includeSubcontractorsEl.addEventListener("change", function () { changeCandidateScope(true); });

  Promise.all([loadVocabulary(), loadAssignments()])
    .then(async function () {

      try { await loadSaved(); }
      catch (err) { showStatus("Kunde inte läsa dina favoriter: " + err.message, true); }

      try { await loadTopScores(); }
      catch (err) { showStatus("Kunde inte hämta matchningarna: " + err.message, true); }

      try { await loadLocations(); }
      catch (err) { showStatus("Kunde inte läsa orterna till filtret: " + err.message, true); }
      try { await loadCandidateFilter(); }
      catch (err) { showStatus("Kunde inte läsa kandidaterna till filtret: " + err.message, true); }
      renderKeywordChips();
      renderSourceChips();
      renderLocationChips();
      renderHeaderStats();
      runFilter();
      await openAssignmentFromHash();
      if (window.TrynetSavedSearches) {
        window.TrynetSavedSearches.init({
          capture: captureSearch,
          apply: applySearch,
          describe: describeSearch,
          onOpen: function () { setKeywordPanelOpen(false); setSourcePanelOpen(false); setLocationPanelOpen(false); },
        }).catch(function (err) { showStatus("Kunde inte läsa dina sparade sökningar: " + err.message, true); });
      }
    })
    .catch(function (err) {
      showStatus("Kunde inte läsa uppdragslistan: " + err.message, true);
      headerStatsEl.textContent = "Kunde inte läsa data";
    });
})();
