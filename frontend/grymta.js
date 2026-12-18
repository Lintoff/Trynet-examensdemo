

(function () {
  "use strict";

  var MAX_LENGTH = 2000;
  var button = document.getElementById("feedbackBtn");
  if (!button) return;

  function el(tag, className, text) {
    var e = document.createElement(tag);
    if (className) e.className = className;
    if (text !== undefined) e.textContent = text;
    return e;
  }

  function open() {
    var dialog = el("dialog", "message-dialog grymta-dialog");
    var form = el("form");
    form.noValidate = true;
    var label = el("label", "", "Åsikter, förbättringsförslag eller bara ett grymt? Lämna ett meddelande till Trynet här:");
    label.htmlFor = "grymtaText";
    var text = el("textarea");
    text.id = "grymtaText";
    text.rows = 6;
    text.maxLength = MAX_LENGTH;
    var error = el("p", "grymta-error");
    error.setAttribute("role", "alert");
    error.hidden = true;
    var actions = el("div", "grymta-actions");
    var send = el("button", "btn-run", "Skicka");
    send.type = "submit";
    var cancel = el("button", "btn-refresh", "Avbryt");
    cancel.type = "button";
    actions.append(send, cancel);
    form.append(label, text, error, actions);
    dialog.appendChild(form);

    function fail(message) {
      error.textContent = message;
      error.hidden = false;
      send.disabled = false;
    }

    function thanks() {
      var message = el("p", "", "Tack! Trynet har tagit emot ditt meddelande.");
      var ok = el("button", "btn-run", "OK");
      ok.type = "button";
      ok.addEventListener("click", function () { dialog.close(); });
      dialog.replaceChildren(message, ok);
      ok.focus();
    }

    form.addEventListener("submit", async function (ev) {
      ev.preventDefault();
      var value = text.value.trim();
      if (!value) { fail("Skriv ett meddelande."); text.focus(); return; }
      send.disabled = true;
      error.hidden = true;
      try {
        var res = await fetch("/trynet-feedback", {
          method: "POST",
          headers: { "Content-Type": "application/json", "X-Trynet-Request": "1" },
          body: JSON.stringify({ text: value }),
        });
        if (res.ok) { thanks(); return; }
        var body = null;
        try { body = await res.json(); } catch (err) { /* inget läsbart svar */ }
        fail(typeof body === "string" ? body : "Kunde inte skicka meddelandet (HTTP " + res.status + "). Försök igen.");
      } catch (err) {
        fail("Kunde inte skicka meddelandet. Försök igen.");
      }
    });
    cancel.addEventListener("click", function () { dialog.close(); });
    dialog.addEventListener("close", function () { dialog.remove(); button.focus(); });

    document.body.appendChild(dialog);
    dialog.showModal();
    text.focus();
  }

  button.addEventListener("click", open);
})();
