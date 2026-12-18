

(function () {
  "use strict";

  function applySession(session) {
    var banner = document.getElementById("testBanner");
    if (banner) {
      banner.hidden = !session.isTestEnvironment;
    }

    var feedbackBtn = document.getElementById("feedbackBtn");
    if (feedbackBtn) {
      feedbackBtn.hidden = false;
    }

    document.querySelectorAll("[data-admin-only]").forEach(function (el) {
      el.hidden = !session.isAdmin;
    });

    document.querySelectorAll("[data-matching-group-only]").forEach(function (el) {
      el.hidden = !session.isInMatchingGroup;
    });

    document.querySelectorAll("[data-superadmin-only]").forEach(function (el) {
      el.hidden = !session.isSuperAdmin;
    });

    document.querySelectorAll("[data-user-only]").forEach(function (el) {
      el.hidden = session.isAdmin || session.isSuperAdmin;
    });

    document.dispatchEvent(new CustomEvent("trynet:session", {
      detail: { isAdmin: !!session.isAdmin, isSuperAdmin: !!session.isSuperAdmin }
    }));
  }

  fetch("/session")
    .then(function (res) {
      if (!res.ok) {
        throw new Error("status " + res.status);
      }
      return res.json();
    })
    .then(applySession)
    .catch(function () {

    });
})();
