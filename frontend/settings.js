

(function () {
  "use strict";

  var SIGN_OUT_URL = "/.auth/logout?post_logout_redirect_uri=" + encodeURIComponent("/");

  function el(id) { return document.getElementById(id); }

  function showAccount(session) {
    el("accountName").textContent = session.displayName || "Okänd användare";

    el("accountEmail").textContent = session.email && session.email !== session.displayName ? " (" + session.email + ")" : "";
    el("accountRole").textContent = session.isSuperAdmin ? "Superadmin" : session.isAdmin ? "Admin" : "Användare";

    el("signOutLink").hidden = !session.signOutAvailable;
    if (session.signOutAvailable) {
      el("signOutLink").setAttribute("href", SIGN_OUT_URL);
    }
    el("signOutUnavailable").hidden = !!session.signOutAvailable;

    el("accountCard").hidden = false;
    el("settingsStatus").hidden = true;
  }

  fetch("/session")
    .then(function (res) {
      if (!res.ok) {
        throw new Error("status " + res.status);
      }
      return res.json();
    })
    .then(showAccount)
    .catch(function () {
      el("settingsStatus").textContent = "Kunde inte läsa dina uppgifter. Ladda om sidan och försök igen.";
    });
})();
