

(function () {
  "use strict";

  var SDK = "vendor/faro/faro-web-sdk-2.13.0.iife.js";

  var TRACING = "vendor/faro/faro-web-tracing-2.13.0.iife.js";

  var GUID = /[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/gi;
  var EMAIL = /[^\s@"'<>(),;:]+@[^\s@"'<>(),;:]+\.[a-z]{2,}/gi;
  var PERSONNUMMER = /\b(?:19|20)?\d{6}[-+]?\d{4}\b/g;
  var PHONE = /(?:\+46|\b0)\d{1,3}[\s-]?\d{2,4}[\s-]?\d{2,3}[\s-]?\d{2,3}\b/g;
  var URL_WITH_REST = /((?:https?:\/\/[^\s?#"'<>]+)|(?:^|[\s"'(])\/[^\s?#"'<>]*)[?#][^\s"'<>)]*/g;
  var USER_ACTION_ATTRIBUTE = /^data-faro/;

  var KEEP = { traceId: 1, spanId: 1, parentSpanId: 1, trace_id: 1, span_id: 1, id: 1, sessionId: 1, pageId: 1 };

  var DROP = {
    userAgent: 1, user_agent: 1, "user_agent.original": 1, "http.user_agent": 1, brands: 1, "browser.brands": 1, user: 1,
    "enduser.id": 1, "user.id": 1, "user.email": 1, "user.name": 1,

    "process.runtime.version": 1, "process.runtime.description": 1,
  };

  function scrubText(value) {
    return value
      .replace(URL_WITH_REST, "$1")
      .replace(GUID, "{id}")
      .replace(EMAIL, "[e-post]")
      .replace(PERSONNUMMER, "[personnummer]")
      .replace(PHONE, "[telefon]");
  }

  function scrub(node, key) {
    if (typeof node === "string") return KEEP[key] ? node : scrubText(node);
    if (Array.isArray(node)) {
      var out = [];
      for (var i = 0; i < node.length; i++) {
        var item = node[i];
        if (item && typeof item === "object" && typeof item.key === "string" && (DROP[item.key] || USER_ACTION_ATTRIBUTE.test(item.key))) continue;
        out.push(scrub(item, key));
      }
      return out;
    }
    if (node && typeof node === "object") {
      var copy = {};
      for (var k in node) {
        if (!Object.prototype.hasOwnProperty.call(node, k) || DROP[k]) continue;
        copy[k] = scrub(node[k], k);
      }
      return copy;
    }
    return node;
  }

  window.TrynetFaroScrub = scrub;

  function loadScript(src) {
    return new Promise(function (resolve, reject) {
      var s = document.createElement("script");
      s.src = src;
      s.async = true;
      s.onload = resolve;
      s.onerror = reject;
      document.head.appendChild(s);
    });
  }

  function start(config) {
    var sdk = window.GrafanaFaroWebSdk;
    if (!sdk || !config || !config.collectorUrl) return;
    var instrumentations = [
      new sdk.ErrorsInstrumentation(),
      new sdk.WebVitalsInstrumentation(),
      new sdk.SessionInstrumentation(),
      new sdk.ViewInstrumentation(),
      new sdk.PerformanceInstrumentation(),
    ];
    var tracing = window.GrafanaFaroWebTracing;
    if (tracing) {
      instrumentations.push(new tracing.TracingInstrumentation({
        instrumentationOptions: { propagateTraceHeaderCorsUrls: [] },
      }));
    }
    sdk.initializeFaro({
      url: config.collectorUrl,
      app: { name: "trynet", version: config.version, environment: config.environment },

      instrumentations: instrumentations,
      sessionTracking: { enabled: true, persistent: false },
      trackGeolocation: false,
      beforeSend: function (item) { return scrub(item); },
    });
  }

  fetch("/telemetry/frontend-config", { cache: "no-store" })
    .then(function (res) { return res.status === 200 ? res.json() : null; })
    .then(function (config) {
      if (!config || !config.collectorUrl) return;
      return loadScript(SDK)

        .then(function () { return loadScript(TRACING).catch(function () { }); })
        .then(function () { start(config); });
    })
    .catch(function () { /* Utan Faro fungerar Trynet som vanligt. */ });
})();
