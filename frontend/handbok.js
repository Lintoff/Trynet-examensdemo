

(function () {
  "use strict";

  var content = document.querySelector(".hb-content");
  if (!content) return;

  /* ---------- Hoppa till avsnitt ---------- */
  var lockSpy = 0;
  function flash(el) {
    if (!el) return;
    var target = el.matches("section") ? el.querySelector("h2") : el;
    target.classList.remove("hb-flash");
    void target.offsetWidth;
    target.classList.add("hb-flash");
  }
  function visible(el) { return !!(el && el.offsetParent !== null); }
  function go(id, push) {
    var el = document.getElementById(id);
    if (!el || !visible(el)) return false;
    lockSpy = Date.now() + 1200;
    el.scrollIntoView({ block: "start" });
    flash(el);
    if (push && location.hash !== "#" + id) {
      try { history.replaceState(null, "", "#" + id); } catch (e) { /* bara adressfältet */ }
    }
    setActive(id);
    return true;
  }
  document.addEventListener("click", function (ev) {
    var a = ev.target.closest('.handbook a[href^="#"]');
    if (!a) return;
    var id = a.getAttribute("href").slice(1);
    if (!document.getElementById(id)) return;
    ev.preventDefault();
    go(id, true);
  });
  window.addEventListener("hashchange", function () { var id = location.hash.slice(1); if (id) go(id, false); });

  /* ---------- Innehållsförteckningen följer med ---------- */
  var tocLinks = Array.prototype.slice.call(document.querySelectorAll(".hb-toc a"));
  function setActive(id) {
    var el = document.getElementById(id);
    if (!el) return;
    var section = el.closest("section");
    var direct = tocLinks.some(function (b) { return b.getAttribute("href") === "#" + id; });
    tocLinks.forEach(function (a) {
      var t = a.getAttribute("href").slice(1);
      a.classList.toggle("active", t === id || (!direct && !!section && t === section.id));
    });
  }
  var heads = Array.prototype.slice.call(content.querySelectorAll("section, h3[id]"));

  function spy() {
    var current = null, first = null;
    for (var i = 0; i < heads.length; i++) {
      if (!visible(heads[i])) continue;
      if (!first) first = heads[i];
      if (heads[i].getBoundingClientRect().top < 120) current = heads[i];
    }
    current = current || first;
    if (current) setActive(current.id);
  }
  var ticking = false;
  window.addEventListener("scroll", function () {
    if (ticking || Date.now() < lockSpy) return;
    ticking = true;
    requestAnimationFrame(function () {
      ticking = false;
      spy();
    });
  }, { passive: true });

  /* ---------- Märkena: den egna rollen får grön kant ---------- */
  function markOwnRole(roles) {
    var role = roles.isSuperAdmin ? "superadmin" : roles.isAdmin ? "admin" : "user";
    content.querySelectorAll(".role-legend .role").forEach(function (card) {
      card.classList.toggle("me", card.getAttribute("data-role-card") === role);
    });
  }

  /* ---------- Sök (bara det som syns för den inloggade) ---------- */
  var search = document.getElementById("hbSearch");
  var results = document.getElementById("hbResults");
  function norm(s) { return s.toLocaleLowerCase("sv").normalize("NFC"); }
  var items = [];
  content.querySelectorAll("tbody tr, li, p, h3, .task").forEach(function (el) {
    if (el.tagName === "P" && el.closest("li")) return;
    var section = el.closest("section");
    if (!section) return;
    var h3 = null, walker = el;
    while (walker && walker !== section) {
      var prev = walker.previousElementSibling;
      while (prev && prev.tagName !== "H3") prev = prev.previousElementSibling;
      if (prev) { h3 = prev; break; }
      walker = walker.parentElement;
    }
    var where = section.querySelector("h2").textContent.trim() + (h3 && el !== h3 ? " › " + h3.textContent.trim() : "");
    items.push({ el: el, where: where });
  });

  function textOf(el) {
    var raw = el.tagName === "TR"
      ? Array.prototype.map.call(el.cells, function (c) { return c.innerText; }).join(" · ")
      : el.innerText;
    return raw.replace(/\s+/g, " ").trim();
  }
  function esc(s) {
    return s.replace(/[&<>"]/g, function (c) { return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]; });
  }
  function snippet(text, q) {
    var i = norm(text).indexOf(q);
    var start = Math.max(0, i - 50);
    var part = (start > 0 ? "…" : "") + text.slice(start, start + 160) + (text.length > start + 160 ? "…" : "");
    var j = norm(part).indexOf(q);
    if (j < 0) return esc(part);
    return esc(part.slice(0, j)) + "<mark>" + esc(part.slice(j, j + q.length)) + "</mark>" + esc(part.slice(j + q.length));
  }
  function runSearch() {
    var q = norm(search.value.trim());
    if (q.length < 2) { results.hidden = true; results.innerHTML = ""; return; }
    var hits = items.filter(function (it) {
      if (!visible(it.el)) return false;
      it.text = textOf(it.el);
      return norm(it.text).indexOf(q) >= 0;
    });
    var html = '<div class="hb-count">' + (hits.length === 0
      ? "Inga träffar. Prova ett annat ord."
      : hits.length + (hits.length === 1 ? " träff" : " träffar")) + "</div>";
    hits.slice(0, 30).forEach(function (h) {
      html += '<button type="button" role="option" data-i="' + items.indexOf(h) + '"><span class="hb-where">' +
        esc(h.where) + '</span><span class="hb-snip">' + snippet(h.text, q) + "</span></button>";
    });
    results.innerHTML = html;
    results.hidden = false;
  }
  search.addEventListener("input", runSearch);
  search.addEventListener("keydown", function (ev) {
    if (ev.key === "Escape") { search.value = ""; runSearch(); }
    if (ev.key === "ArrowDown") { var f = results.querySelector("button"); if (f) { ev.preventDefault(); f.focus(); } }
  });
  results.addEventListener("keydown", function (ev) {
    var b = ev.target.closest("button"); if (!b) return;
    if (ev.key === "ArrowDown" && b.nextElementSibling) { ev.preventDefault(); b.nextElementSibling.focus(); }
    if (ev.key === "ArrowUp") {
      ev.preventDefault();
      (b.previousElementSibling && b.previousElementSibling.tagName === "BUTTON" ? b.previousElementSibling : search).focus();
    }
    if (ev.key === "Escape") { search.focus(); search.value = ""; runSearch(); }
  });
  results.addEventListener("click", function (ev) {
    var b = ev.target.closest("button"); if (!b) return;
    var it = items[Number(b.dataset.i)];
    results.hidden = true;
    it.el.scrollIntoView({ block: "center" });
    flash(it.el);
    var sec = it.el.closest("section"); if (sec) setActive(sec.id);
  });
  document.addEventListener("click", function (ev) { if (!ev.target.closest(".hb-search")) results.hidden = true; });
  search.addEventListener("focus", function () { if (search.value.trim().length >= 2) runSearch(); });

  /* ---------- Start ---------- */

  var start = location.hash.slice(1);
  var startDone = false;
  function tryStart() {
    if (startDone || !start || !document.getElementById(start)) return;
    startDone = go(start, false);
  }
  spy();
  setTimeout(tryStart, 50);
  document.addEventListener("trynet:session", function (ev) {
    markOwnRole(ev.detail || {});
    tryStart();
    if (!startDone) spy();
    if (search.value.trim().length >= 2 && !results.hidden) runSearch();
  });
})();
