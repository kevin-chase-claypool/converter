# Converter V2 Test Support

Dependency-free fixtures shared by Converter V2 integration tests. This project
is test-only and is not published or deployed to the Pi.

## Loopback TCP server

`LoopbackTcpServer` owns the shared ephemeral listener, connection lifecycle,
active/seen counters, wait helpers, cancellation, and deterministic shutdown.
Protocol-specific fakes provide only their connection handler.

`FakeGrblHalController` uses this base, and a future ESP32-P4 HTTP camera fake
can reuse it without duplicating socket management.

## Fake grblHAL controller

`FakeGrblHalController` starts a loopback TCP listener that models the current
read-only grblHAL path:

- configurable connection banner;
- real-time `?` status queries;
- cyclic configured status responses;
- line-based command requests ending in `\r`, `\n`, or `\r\n`, with `ok`;
- custom request handlers for alarm, error, malformed, delayed, or disconnect
  scenarios;
- connection, status-query, and request-history counters;
- deterministic asynchronous shutdown.

Basic status sequence:

```csharp
await using var controller = new FakeGrblHalController(
    new FakeGrblHalControllerOptions
    {
        Banner = "GrblHAL test",
        StatusResponses = new[]
        {
            "<Idle|MPos:1.000,2.000,0.000,3.000>"
        }
    });
```

Custom response and disconnect:

```csharp
await using var controller = new FakeGrblHalController(
    new FakeGrblHalControllerOptions
    {
        RequestHandler = (request, cancellationToken) =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(
                request.Kind == FakeGrblHalRequestKind.StatusQuery
                    ? FakeGrblHalResponse.Line(
                        "<Alarm|MPos:0.000,0.000,0.000,0.000>",
                        closeAfterResponse: true)
                    : FakeGrblHalResponse.Line("ok"));
        }
    });
```

The listener binds only to `127.0.0.1` on an ephemeral port. It never contacts
RP23CNC or any external device.
