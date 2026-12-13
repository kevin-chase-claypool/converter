/* Read-only sender monitor transport. The bearer token stays in the Pi proxy. */
(function (global) {
  "use strict";

  function create(options) {
    var settings = options || {};
    var endpoint = settings.endpoint || "/api/sender/events";
    var source = null;
    var closed = false;

    function notifyConnection(state, error) {
      if (typeof settings.onConnection === "function") {
        settings.onConnection(state, error || null);
      }
    }

    function parse(event) {
      try {
        var snapshot = JSON.parse(event.data);
        if (!snapshot || !snapshot.status ||
            typeof snapshot.sequence !== "number" ||
            typeof snapshot.streamId !== "string") {
          throw new Error("Malformed sender monitor snapshot");
        }
        if (typeof settings.onSnapshot === "function") {
          settings.onSnapshot(snapshot, event.lastEventId || "");
        }
      } catch (error) {
        notifyConnection("degraded", error.message || "Invalid sender event");
      }
    }

    function connect() {
      if (closed) return;
      if (typeof global.EventSource !== "function") {
        notifyConnection("unavailable", "EventSource is not supported");
        return;
      }

      notifyConnection("connecting");
      source = new global.EventSource(endpoint, {withCredentials: false});
      source.addEventListener("open", function () {
        notifyConnection("connected");
      });
      source.addEventListener("sender-state", parse);
      source.addEventListener("error", function () {
        notifyConnection(
          source && source.readyState === 2 ? "unavailable" : "reconnecting",
          "Sender monitor connection interrupted"
        );
      });
    }

    function close() {
      closed = true;
      if (source) source.close();
      source = null;
    }

    connect();
    return {close: close, source: function () { return source; }};
  }

  global.XYThetaSenderMonitor = {create: create};
})(window);
