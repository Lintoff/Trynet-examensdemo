

window.TrynetAi = (function () {
  "use strict";

  var RECOMMENDATION_LABELS = { Recommended: "Rekommenderas", Possible: "Kanske", Abstain: "Ej lämplig" };
  var RECOMMENDATION_ORDER = { Recommended: 0, Possible: 1, Abstain: 2 };
  var RECOMMENDATION_CLASSES = {
    Recommended: "ai-tag-recommended",
    Possible: "ai-tag-possible",
    Abstain: "ai-tag-abstain",
  };

  function notAssessableText(reason) {
    return reason === "annonsen finns hos källan"
      ? "Kan inte bedömas – annonsen finns hos källan"
      : "Kan inte bedömas (" + reason + ")";
  }

  var MONTHS = ["jan", "feb", "mar", "apr", "maj", "jun", "jul", "aug", "sep", "okt", "nov", "dec"];

  function analysisDateText(value) {
    var d = new Date(value);
    function pad(n) { return (n < 10 ? "0" : "") + n; }
    return "Analys från " + d.getDate() + " " + MONTHS[d.getMonth()] + " kl. " + pad(d.getHours()) + "." + pad(d.getMinutes());
  }

  function renderAiResult(container, result) {
    container.innerHTML = "";

    if (!result.assessable) {
      container.textContent = notAssessableText(result.notAssessableReason);
      return;
    }

    if (result.reused && result.createdAt) {
      var when = document.createElement("div");
      when.className = "ai-feedback-status";
      when.textContent = analysisDateText(result.createdAt);
      container.appendChild(when);
    }

    if (result.abstainAll) {
      var banner = document.createElement("div");
      banner.className = "ai-abstain-banner";
      var bannerText = "AI:n avstår: " + (result.abstainReason || "otillräckligt underlag.");
      if (result.listingGaps && result.listingGaps.length > 0) {
        bannerText += " Saknas: " + result.listingGaps.join(", ") + ".";
      }
      banner.textContent = bannerText;
      container.appendChild(banner);
    }

    var sorted = result.candidates.slice().sort(function (a, b) {
      var ga = RECOMMENDATION_ORDER[a.recommendation], gb = RECOMMENDATION_ORDER[b.recommendation];
      if (ga === undefined) ga = 3;
      if (gb === undefined) gb = 3;
      if (ga !== gb) return ga - gb;
      return b.keywordScore - a.keywordScore;
    });
    var shown = sorted.filter(function (c) { return c.recommendation !== "Abstain"; });
    var rejected = sorted.filter(function (c) { return c.recommendation === "Abstain"; });

    if (result.candidates.length === 0) {
      var empty = document.createElement("div");
      empty.textContent = "Inga kandidater att visa.";
      container.appendChild(empty);
    } else {
      var list = document.createElement("ul");
      list.className = "ai-candidate-list";
      var rejectedList = document.createElement("ul");
      rejectedList.className = "ai-candidate-list";
      rejectedList.hidden = true;
      sorted.forEach(function (c) {
        var li = document.createElement("li");
        li.className = "ai-candidate-item";

        var head = document.createElement("div");
        head.className = "ai-candidate-head";
        var name = document.createElement("span");
        name.className = "ai-candidate-name";
        name.textContent = c.candidateName;
        var tag = document.createElement("span");
        tag.className = "ai-tag " + (RECOMMENDATION_CLASSES[c.recommendation] || "");
        tag.textContent = RECOMMENDATION_LABELS[c.recommendation] || c.recommendation;
        head.appendChild(name);
        var headRight = document.createElement("span");
        headRight.className = "ai-candidate-head-right";
        headRight.appendChild(tag);
        if (result.analysisId) headRight.appendChild(buildRatingButtons(result.analysisId, c.candidateId, c.myRating || null));
        head.appendChild(headRight);
        li.appendChild(head);

        var rationale = document.createElement("p");
        rationale.className = "ai-candidate-rationale";
        rationale.textContent = c.rationale;
        li.appendChild(rationale);

        if (c.supportingSkills && c.supportingSkills.length > 0) {
          var supporting = document.createElement("div");
          supporting.className = "ai-candidate-detail";
          supporting.textContent = "Stödjer: " + c.supportingSkills.join(", ");
          li.appendChild(supporting);
        }
        if (c.gaps && c.gaps.length > 0) {
          var gaps = document.createElement("div");
          gaps.className = "ai-candidate-detail";
          gaps.textContent = "Luckor: " + c.gaps.join(", ");
          li.appendChild(gaps);
        }

        (c.recommendation === "Abstain" ? rejectedList : list).appendChild(li);
      });
      if (shown.length > 0) container.appendChild(list);
      if (rejected.length > 0) {
        var toggle = document.createElement("button");
        toggle.type = "button";
        toggle.className = "link-btn ai-rejected-toggle";
        toggle.textContent = "Visa bortvalda kandidater (" + rejected.length + ")";
        toggle.setAttribute("aria-expanded", "false");
        toggle.addEventListener("click", function () {
          rejectedList.hidden = !rejectedList.hidden;
          toggle.setAttribute("aria-expanded", rejectedList.hidden ? "false" : "true");
          toggle.textContent = (rejectedList.hidden ? "Visa" : "Dölj") + " bortvalda kandidater (" + rejected.length + ")";
        });
        container.appendChild(toggle);
        container.appendChild(rejectedList);
      }
    }

    if (result.analysisId) {
      container.appendChild(buildCommentBox(result.analysisId));
    } else {
      var unsaved = document.createElement("div");
      unsaved.className = "ai-feedback-status";
      unsaved.textContent = "Analysen kunde inte sparas, så feedback går inte att lämna på den.";
      container.appendChild(unsaved);
    }

    var footer = document.createElement("div");
    footer.className = "ai-footer";
    if (result.analyzedCandidateCount < result.rankedCandidateCount) {
      var capLine = document.createElement("div");
      capLine.textContent = "AI:n bedömde de " + result.analyzedCandidateCount + " högst rankade av " + result.rankedCandidateCount + ".";
      footer.appendChild(capLine);
    }
    var modelLine = document.createElement("div");
    modelLine.textContent = "Modell " + (result.modelId || "okänd") + " · Prompt " + (result.promptVersion || "okänd");
    footer.appendChild(modelLine);
    if (result.isFake) {
      var fakeLine = document.createElement("div");
      fakeLine.className = "ai-fake-notice";
      fakeLine.textContent = "Testsvar från fejkad klient — ingen riktig AI-bedömning.";
      footer.appendChild(fakeLine);
    }
    container.appendChild(footer);
  }

  function sendFeedback(method, url, body) {
    var headers = { "X-Trynet-Request": "1" };
    if (body !== undefined) headers["Content-Type"] = "application/json";
    return fetch(url, { method: method, headers: headers, body: body === undefined ? undefined : JSON.stringify(body) })
      .then(function (res) {
        if (!res.ok) throw new Error("HTTP " + res.status);
        return res.status === 204 ? null : res.json();
      });
  }

  function buildRatingButtons(analysisId, consultantId, saved) {
    var wrap = document.createElement("span");
    wrap.className = "ai-rating";

    var current = saved;
    var url = "/ai-analyses/" + encodeURIComponent(analysisId) + "/ratings/" + encodeURIComponent(consultantId);
    var error = document.createElement("span");
    error.className = "ai-rating-error";
    error.setAttribute("role", "status");
    var buttons = {};
    [["up", "👍", "Håller med AI:n"], ["down", "👎", "Håller inte med AI:n"]].forEach(function (def) {
      var b = document.createElement("button");
      b.type = "button";
      b.className = "ai-rating-btn";
      b.textContent = def[1];
      b.title = def[2];
      b.setAttribute("aria-label", def[2]);
      b.setAttribute("aria-pressed", "false");
      b.addEventListener("click", function () {
        var next = current === def[0] ? null : def[0];
        setBusy(true);
        error.textContent = "";
        (next ? sendFeedback("PUT", url, { rating: next }) : sendFeedback("DELETE", url))
          .then(function () { current = next; show(); })
          .catch(function () { error.textContent = "Kunde inte spara. Försök igen."; show(); })
          .finally(function () { setBusy(false); });
      });
      buttons[def[0]] = b;
      wrap.appendChild(b);
    });
    wrap.appendChild(error);
    show();
    function show() {
      Object.keys(buttons).forEach(function (k) {
        buttons[k].setAttribute("aria-pressed", current === k ? "true" : "false");
      });
    }
    function setBusy(busy) {
      Object.keys(buttons).forEach(function (k) { buttons[k].disabled = busy; });
    }
    return wrap;
  }

  function buildCommentBox(analysisId) {
    var box = document.createElement("div");
    box.className = "ai-comment";
    var fieldId = "aiComment-" + analysisId;
    var label = document.createElement("label");
    label.setAttribute("for", fieldId);
    label.textContent = "Lämna gärna synpunkter på Trynets analys";
    var field = document.createElement("textarea");
    field.id = fieldId;
    field.rows = 3;
    field.maxLength = 4000;
    var actions = document.createElement("div");
    actions.className = "ai-comment-actions";
    var save = document.createElement("button");
    save.type = "button";
    save.className = "btn-ai-analyze";
    save.textContent = "Spara kommentar";
    var status = document.createElement("span");
    status.className = "ai-feedback-status";
    status.setAttribute("role", "status");
    save.addEventListener("click", function () {
      if (!field.value.trim()) {
        status.textContent = "Skriv en kommentar.";
        return;
      }
      save.disabled = true;
      status.textContent = "Sparar…";
      sendFeedback("PUT", "/ai-analyses/" + encodeURIComponent(analysisId) + "/comment", { text: field.value })
        .then(function () {
          field.value = "";
          status.textContent = "Kommentaren är sparad.";
        })
        .catch(function () { status.textContent = "Kunde inte spara kommentaren. Försök igen."; })
        .finally(function () { save.disabled = false; });
    });
    actions.appendChild(save);
    actions.appendChild(status);
    box.appendChild(label);
    box.appendChild(field);
    box.appendChild(actions);
    return box;
  }

  return {
    labels: RECOMMENDATION_LABELS,
    classes: RECOMMENDATION_CLASSES,
    notAssessableText: notAssessableText,
    analysisDateText: analysisDateText,
    renderResult: renderAiResult,
    buildRatingButtons: buildRatingButtons,
    buildCommentBox: buildCommentBox,
  };
})();
