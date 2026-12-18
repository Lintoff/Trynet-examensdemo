

window.TrynetSources = (function () {
  "use strict";
  var labels = {
    DemoSourceA: "DemoSourceA",
    DemoSourceB: "DemoSourceB",
    DemoSourceC: "DemoSourceC",
    DemoSourceD: "DemoSourceD",
    DemoSourceJ: "DemoSourceJ",
    DemoSourceK: "DemoSourceK",
    Mail: "Mejl",
    DemoSourceE: "DemoSourceE",
    Manual: "Manuellt",
    DemoSourceF: "DemoSourceF",
    DemoSourceG: "DemoSourceG",
    DemoSourceH: "DemoSourceH",
    DemoSourceI: "DemoSourceI",
  };
  return {
    labels: labels,

    describe: function (source, mailBroker) {
      return source === "Mail" && mailBroker ? "Mejl · " + mailBroker : labels[source] || source;
    },
  };
})();
