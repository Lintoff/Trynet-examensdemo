

(function () {
  "use strict";

  var MONTHS = ["jan", "feb", "mar", "apr", "maj", "jun", "jul", "aug", "sep", "okt", "nov", "dec"];
  var SVG_NS = "http://www.w3.org/2000/svg";

  function formatVersionDate(iso) {
    var m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(iso || "");
    return m ? Number(m[3]) + " " + MONTHS[Number(m[2]) - 1] + " " + m[1] : "";
  }

  function formatDay(value) {
    var d = new Date(value);
    if (isNaN(d.getTime())) return "";
    return d.getDate() + " " + MONTHS[d.getMonth()] + (d.getFullYear() === new Date().getFullYear() ? "" : " " + d.getFullYear());
  }

  function el(tag, className, text) {
    var e = document.createElement(tag);
    if (className) e.className = className;
    if (text !== undefined) e.textContent = text;
    return e;
  }

  function versionHeading(n, isNew) {
    return (isNew ? "Ny version ute: " : "Version ") + n.version + (n.versionDate ? " · " + formatVersionDate(n.versionDate) : "");
  }

  function buildItem(n) {
    var li = el("li", "notice-item" + (n.isNew ? " notice-item--new" : ""));
    var date = formatDay(n.publishAt);
    if (n.kind === "comment") {
      var title = n.assignmentTitle ? "”" + n.assignmentTitle + "”" : "ett uppdrag";
      li.appendChild(el("p", "notice-item-head", date));
      var p = el("p", "", (n.actorName ? n.actorName + " kommenterade " : "Ny kommentar på ") + title + ". ");
      var link = el("a", "", "Visa i AI-feedback");
      link.href = "admin.html#superadmin/ai-feedback";
      p.appendChild(link);
      li.appendChild(p);
    } else if (n.kind === "trynet-feedback") {
      li.appendChild(el("p", "notice-item-head", date));
      var grunt = el("p", "", n.actorName ? n.actorName + " grymtade till Trynet. " : "Nytt meddelande till Trynet. ");
      var gruntLink = el("a", "", "Visa i Grymtningar");
      gruntLink.href = "admin.html#superadmin/grymtningar";
      grunt.appendChild(gruntLink);
      li.appendChild(grunt);
    } else if (n.kind === "event") {

      li.appendChild(el("p", "notice-item-head", date));
      var more = n.eventMore ? " Och " + n.eventMore + (n.eventMore === 1 ? " till av samma slag." : " till av samma slag.") : "";
      var ev = el("p", "", "Ny händelse: " + (n.eventTitle || "") + more + " ");
      var evLink = el("a", "", "Visa i Händelser");
      evLink.href = "admin.html#superadmin/handelser";
      ev.appendChild(evLink);
      li.appendChild(ev);
    } else if (n.kind === "own-profile") {
      li.appendChild(el("p", "notice-item-head", date));
      var who = n.profileName ? n.profileName + (n.consultantId ? " (" + n.consultantId + ")" : "") : "En kandidat";
      li.appendChild(el("p", "", who + (n.profileCreated ? " skapade sin profil." : " uppdaterade sin profil.")));
    } else if (n.kind === "recommended") {

      li.appendChild(el("p", "notice-item-head", date));
      var count = n.assignmentCount || 0;
      var person = n.profileName
        ? (n.isSubcontractor ? "(UK) " : "") + n.profileName + (n.consultantId ? " (" + n.consultantId + ")" : "")
        : "en kandidat";
      var rec = el("p", "", count + (count === 1 ? " nytt uppdrag rekommenderas för " : " nya uppdrag rekommenderas för ") + person + ". ");
      if (n.consultantId) {

        var recLink = el("a", "", "Visa i Profiler");
        recLink.href = "candidates.html#profil-" + encodeURIComponent(n.consultantId);
        rec.appendChild(recLink);
      }
      li.appendChild(rec);
    } else {
      li.appendChild(el("p", "notice-item-head", "Notis · " + date));
      li.appendChild(el("p", "", n.text || ""));
    }
    return li;
  }

  function svg(tag, attrs, parent) {
    var e = document.createElementNS(SVG_NS, tag);
    Object.keys(attrs).forEach(function (k) { e.setAttribute(k, attrs[k]); });
    if (parent) parent.appendChild(e);
    return e;
  }

  function buildMark() {
    var mark = svg("svg", { "class": "version-mark", viewBox: "0 0 200 200", "aria-hidden": "true" });
    var clip = svg("clipPath", { id: "noticeClip" }, svg("defs", {}, mark));
    svg("rect", { x: "122", y: "0", width: "78", height: "100" }, clip);
    svg("circle", { cx: "100", cy: "100", r: "92", fill: "#103F2C", stroke: "#F3FBF6", "stroke-width": "9" }, mark);
    var waves = svg("g", { "clip-path": "url(#noticeClip)" }, svg("g", { "class": "version-waves" }, mark));
    [["18", "0.75"], ["30", "0.45"], ["42", "0.22"]].forEach(function (w) {
      svg("circle", { cx: "122", cy: "100", r: w[0], fill: "none", stroke: "#8FE3B8", "stroke-width": "9", opacity: w[1] }, waves);
    });
    svg("ellipse", { cx: "94", cy: "122", rx: "50", ry: "36", fill: "#F3FBF6" }, mark);
    svg("ellipse", { cx: "75", cy: "124", rx: "8.5", ry: "13", fill: "#103F2C" }, mark);
    svg("ellipse", { cx: "113", cy: "124", rx: "8.5", ry: "13", fill: "#103F2C" }, mark);
    return mark;
  }

  function mount(data) {
    var right = document.querySelector(".app-header-right");
    if (!right || (!data.currentVersion && data.items.length === 0)) return;

    var wrap = el("div", "version-wrap");
    var button = el("button", "version-btn");
    button.type = "button";
    button.id = "noticeBtn";
    button.setAttribute("aria-expanded", "false");
    button.setAttribute("aria-controls", "noticePanel");
    button.appendChild(buildMark());
    var panel = el("div", "version-panel");
    panel.id = "noticePanel";
    panel.hidden = true;
    wrap.appendChild(button);
    wrap.appendChild(panel);
    right.insertBefore(wrap, right.firstChild);

    panel.addEventListener("click", function (ev) {
      var link = ev.target.closest ? ev.target.closest("a[href]") : null;
      if (!link) return;
      var target = new URL(link.href, location.href);
      if (target.origin !== location.origin || target.pathname !== location.pathname || !target.hash) return;
      setOpen(false);
      if (target.hash === location.hash) {
        ev.preventDefault();
        window.dispatchEvent(new HashChangeEvent("hashchange", { oldURL: location.href, newURL: target.href }));
      }
    });

    var hasUnread = data.hasUnread;
    function refresh() {
      button.classList.toggle("version-btn--new", hasUnread);
      button.setAttribute("aria-label", hasUnread ? "Nyheter i Trynet (ny notis)" : "Nyheter i Trynet");
    }

    function render() {
      panel.replaceChildren();

      if (data.currentVersion) {
        var toggle = el("button", "version-toggle");
        toggle.type = "button";
        toggle.setAttribute("aria-expanded", "false");
        toggle.setAttribute("aria-controls", "noticeVersionBody");
        var chevron = el("span", "version-toggle-chevron", "▶");
        chevron.setAttribute("aria-hidden", "true");
        toggle.appendChild(chevron);
        toggle.appendChild(el("span", "version-heading", versionHeading(data.currentVersion, data.currentVersion.isNew)));
        var body = el("div", "version-body");
        body.id = "noticeVersionBody";
        body.hidden = true;
        body.appendChild(el("p", "", data.currentVersion.text || ""));
        var previous = data.previousVersions || [];
        if (previous.length) {
          body.appendChild(el("p", "version-previous-title", "Tidigare versioner"));
          var older = el("ul", "version-previous");
          previous.forEach(function (v) {
            var li = el("li", "");
            li.appendChild(el("p", "notice-item-head", versionHeading(v, false)));
            li.appendChild(el("p", "", v.text || ""));
            older.appendChild(li);
          });
          body.appendChild(older);
        }
        toggle.addEventListener("click", function () {
          body.hidden = !body.hidden;
          toggle.setAttribute("aria-expanded", body.hidden ? "false" : "true");
        });
        panel.appendChild(toggle);
        panel.appendChild(body);
      }
      if (data.items.length) {

        var list = el("ul", "notice-list");
        list.tabIndex = 0;
        list.setAttribute("aria-label", "Notiser");
        data.items.forEach(function (n) { list.appendChild(buildItem(n)); });
        panel.appendChild(list);
      }
    }

    function place() {
      var r = button.getBoundingClientRect();
      var top = r.bottom + 8;
      panel.style.top = top + "px";
      panel.style.maxHeight = Math.max(160, window.innerHeight - top - 16) + "px";
      if (window.innerWidth <= 720) { panel.style.left = "16px"; panel.style.right = "auto"; }
      else { panel.style.right = Math.max(16, window.innerWidth - r.right) + "px"; panel.style.left = "auto"; }
    }

    function setOpen(open) {
      if (open) {
        place();

        render();
        if (hasUnread) {
          hasUnread = false;
          refresh();
          fetch("/notices/read", { method: "POST", headers: { "X-Trynet-Request": "1" } }).catch(function () { /* lyser igen vid nästa sida */ });
        }
      }
      panel.hidden = !open;
      button.setAttribute("aria-expanded", open ? "true" : "false");
    }

    button.addEventListener("click", function () { setOpen(panel.hidden); });
    document.addEventListener("click", function (ev) {
      if (!panel.hidden && !wrap.contains(ev.target)) setOpen(false);
    });
    window.addEventListener("resize", function () { if (!panel.hidden) place(); });

    window.addEventListener("scroll", function () { if (!panel.hidden) setOpen(false); }, { passive: true });
    document.addEventListener("keydown", function (ev) {
      if (ev.key === "Escape" && !panel.hidden) { setOpen(false); button.focus(); }
    });
    refresh();
  }

  fetch("/notices", { cache: "no-store" })
    .then(function (res) { if (!res.ok) throw new Error("status " + res.status); return res.json(); })
    .then(mount)
    .catch(function () { /* utan notiser visas ingen logga */ });
})();
