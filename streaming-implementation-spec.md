# Implementation spec: streaming message endpoints

Status: draft, not implemented. Written 2026-12-04.

This adds the two OpenAPI operations the SDK is still missing:

| Operation | Route |
|---|---|
| `streamDomainMessages` | `GET /api/v2/domains/{domain}/stream` |
| `streamInboxMessages` | `GET /api/v2/domains/{domain}/stream/{inbox}` |

## Goal

Let callers keep a stream open for a period they choose and receive **every** message that arrives during it. This is a deliberate difference from the JavaScript and Ruby SDKs, which return the first message and close the connection.

## Observed API behavior

The OpenAPI spec describes these operations as returning one `application/json` `MessageSummary`, which does not match what the server does. Everything below comes from live captures against a private test domain on 2026-12-04. Design decisions should follow this section, not the spec.

| Behavior | Evidence |
|---|---|
| Response is `200`, `Content-Type: text/event-stream`, `Transfer-Encoding: chunked`. | All successful captures. |
| The body is one JSON object per line, each terminated by `\r\n`. There are no SSE `data:` or `event:` lines, no array, and no `msgs` wrapper. | Byte-level inspection of the raw body. |
| A keepalive `{"ping" : 1 }` is sent as soon as the stream opens, then after about 45–48 seconds without other data. | Pings at open and on a 48-second cadence while idle; 45 seconds after the last message. |
| The server keeps the stream open until `limit` messages have been delivered, then closes it cleanly (`200`, no error). Without `limit`, it stayed open past 300 seconds and 3 messages. | `limit=2` closed right after the second message; a third email 16 seconds later was not delivered. |
| The inbox route only delivers messages for that inbox. | An email to another inbox, received while the stream was open, did not appear. |
| A summary event has `fromfull`, `subject`, `ip`, `domain`, `from`, `origfrom`, `to`, `id`, `time` (ms), `seconds_ago`, and `source` (`"EMAIL"`). | Three summary events. |
| With `full=true`, each event is a full message: the summary fields plus `headers` (object of strings) and `parts` (list of `{headers, body}`). Events were 9–30 KB on a single line. | Two full events. |
| `full=true` does **not** limit the stream to one message, despite the spec's note. | Two full messages arrived on one stream; it stayed open. |
| `private` works as the domain and covers all of the team's private domains. | Domain-stream captures. |
| Opening a stream often fails with an **empty-body HTTP 500** (no content type) for several minutes after a previous stream closed. Cause is unconfirmed; a one-stream-per-team limit fits the timing. | Repeated 500s for about 5–6 minutes after each stream; successes after 5 min 44 s and 41 min gaps. |
| Only the `Authorization: <token>` header is needed. | All successful captures. |

Not verified: the format and effect of `throttleInterval`, the effect of `delete`, the default `limit` when omitted, whether `*` inbox prefixes work, and whether the API accepts `True`/`False` (how the SDK currently serializes booleans) on these routes. The captures used lowercase `true`.

## Public API

Add four methods to `MessagesClient`:

```csharp
public Task<StreamMessagesResponse> StreamDomainMessagesAsync(
    StreamDomainMessagesRequest request,
    Func<Message, Task> onMessage,
    CancellationToken cancellationToken = default);

public Task<StreamMessagesResponse> StreamInboxMessagesAsync(
    StreamInboxMessagesRequest request,
    Func<Message, Task> onMessage,
    CancellationToken cancellationToken = default);

public Task<CollectStreamMessagesResponse> CollectDomainMessagesAsync(
    StreamDomainMessagesRequest request,
    CancellationToken cancellationToken = default);

public Task<CollectStreamMessagesResponse> CollectInboxMessagesAsync(
    StreamInboxMessagesRequest request,
    CancellationToken cancellationToken = default);
```

- `Stream…Async` calls `onMessage` once per message, in arrival order, and awaits it before reading the next line.
- `Collect…Async` is a convenience for tests: it buffers every message until the stream ends and returns them.
- These are the first SDK methods that accept a `CancellationToken`. Do not add tokens to existing methods in this change.

### Request models (`Models/Messages/Requests`)

`StreamDomainMessagesRequest`:

| Property | Type | Default | Sent as | Notes |
|---|---|---|---|---|
| `Domain` | `string` | `"private"` | path `{domain}` | Matches `ListDomainMessagesRequest`. The public domain is not supported by the API. |
| `Full` | `bool?` | `null` | `full=true`/`false` | Serialize lowercase. Omit when `null`. Do not change `Limit` when set. |
| `Limit` | `int?` | `null` | `limit` | Omit when `null`. The server closes the stream after this many messages. |
| `ThrottleInterval` | `string` | `null` | `throttleInterval` | Pass through unchanged (for example `"1s"`). Format unverified. |
| `Delete` | `string` | `null` | `delete` | Pass through unchanged (for example `"5m"`). |
| `MaxDuration` | `TimeSpan` | 60 seconds | not sent | How long to keep the stream open. Must be positive, or `Timeout.InfiniteTimeSpan` for no limit. |
| `IdleTimeout` | `TimeSpan` | 120 seconds | not sent | Ends the stream if no bytes, including pings, arrive for this long. About 2.5 ping intervals. Must be positive, or `Timeout.InfiniteTimeSpan`. |

`StreamInboxMessagesRequest` has the same properties plus a required `Inbox` (path `{inbox}`).

Validate in the client before any network call. A missing `Domain` or `Inbox`, a non-positive `Limit`, or an invalid `MaxDuration` or `IdleTimeout` throws `ArgumentException`. A null `onMessage` throws `ArgumentNullException`.

### Response models (`Models/Messages/Responses`) and entities

```csharp
public class StreamMessagesResponse
{
    public int MessageCount { get; set; }
    public StreamEndReason EndReason { get; set; }
}

public class CollectStreamMessagesResponse : StreamMessagesResponse
{
    public List<Message> Messages { get; set; } = new List<Message>();
}

// Models/Messages/Entities
public enum StreamEndReason
{
    ServerClosed,     // The server ended the response; observed after `limit` messages.
    DurationElapsed,  // MaxDuration passed.
    IdleTimeout       // No bytes for IdleTimeout; the connection is presumed dead.
}
```

Add `[JsonProperty("ip")] public string Ip;` to `Message`. It's the only streamed field the entity lacks. Fields the stream does not send (`mrid`, `size`, `stream`, `text`, `msg_type`, `is_first_exchange`) keep their default values.

## Behavior

### Building the request

Follow the repository pattern: `httpClient.GetRequest(endpointUrl + "/{domain}/stream", Method.Get)` or `"/{domain}/stream/{inbox}"`, `AddUrlSegment` for path values, and `AddSafeQueryParameter` for the four optional query values. Unit tests assert on this `RestRequest`, as they do for every other operation.

### Transport

`IHttpClient.ExecuteAsync` buffers the whole response and uses a 125-second client timeout, so it cannot carry an open-ended stream. `IHttpClient` is public, and the SDK's target frameworks (`net471`, `netstandard2.0`) do not support default interface methods. Adding a member to it would break existing implementations.

Add a separate public interface in `Clients/HttpClient`:

```csharp
public interface IStreamingHttpClient
{
    /// Sends the request and returns as soon as response headers arrive.
    /// The caller owns and disposes the response.
    Task<HttpResponseMessage> OpenStreamAsync(RestRequest request, CancellationToken cancellationToken);
}
```

- The SDK's `HttpClient` implements both interfaces. `OpenStreamAsync` resolves the URI with the existing `RestClient` (`BuildUri`), so base path, URL segments and query parameters are handled the same way as other calls. It sends the request with a `System.Net.Http.HttpClient` that uses `Timeout = Timeout.InfiniteTimeSpan` and `HttpCompletionOption.ResponseHeadersRead`, and sends the same `Authorization` and `User-Agent` headers as the `RestClient`. Create that client once per SDK `HttpClient` instance, not per call.
- `MessagesClient` checks `httpClient as IStreamingHttpClient`. If the caller supplied an `IHttpClient` that doesn't implement it, the stream methods throw `NotSupportedException` with a message naming the interface. Existing test doubles and custom `IHttpClient` implementations keep compiling.
- RestSharp 114 also exposes `RestRequest.CompletionOption`, `RestRequest.Timeout` and `DownloadStreamAsync`. They were not chosen because `DownloadStreamAsync` does not return the status code needed for `ApiException`. Revisit only if a spike shows a clean way to get status and stream together.

### Reading the stream

1. If the status is not 2xx, read the body (usually empty), dispose the response, and throw `ApiException(status, reasonPhrase, content, errorMessage)`. For an empty-body 500, `errorMessage` should say that the stream could not be opened and that, in testing, this happened while another stream for the team was open or had recently closed.
2. Read the body with a UTF-8 `StreamReader` line by line. Do not cap line length; full events are tens of kilobytes.
3. Reset the idle timer whenever a line arrives.
4. For each line:
   - Skip empty lines.
   - Parse it as a JSON object with Newtonsoft. A line that is not a JSON object throws `ApiException` with the offending line truncated to 200 characters.
   - If it has a `ping` property, skip it.
   - If it has an `id` property, convert it to `Message`, increment the count and deliver it.
   - Otherwise skip it, so new server event types don't break callers.
5. End-of-stream returns `ServerClosed`.

`StreamReader.ReadLineAsync` takes no `CancellationToken` on these target frameworks. Implement cancellation, `MaxDuration` and `IdleTimeout` with one linked `CancellationTokenSource` whose registration disposes the response. Then map the resulting `ObjectDisposedException` or `IOException` according to which source fired:

| Fired | Outcome |
|---|---|
| Caller's token | Throw `OperationCanceledException`. Messages already delivered stay delivered. |
| `MaxDuration` | Return `DurationElapsed`. |
| `IdleTimeout` | Return `IdleTimeout`. |
| None (a real network failure) | Throw `ApiException` with the original exception as `InnerException`. |

If `onMessage` throws, stop reading, dispose the response, and let the exception propagate unchanged.

Do not reconnect automatically. Given the 500 behavior, a quick reconnect is likely to fail, and a silent reconnect could also miss messages.

## Files

New:

- `mailinator-csharp-client/Clients/HttpClient/IStreamingHttpClient.cs`
- `mailinator-csharp-client/Clients/ApiClients/Messages/MessageStreamReader.cs` (internal; line parsing and end-condition handling, so it can be unit tested without HTTP)
- `mailinator-csharp-client/Models/Messages/Requests/StreamDomainMessagesRequest.cs`
- `mailinator-csharp-client/Models/Messages/Requests/StreamInboxMessagesRequest.cs`
- `mailinator-csharp-client/Models/Messages/Responses/StreamMessagesResponse.cs`
- `mailinator-csharp-client/Models/Messages/Responses/CollectStreamMessagesResponse.cs`
- `mailinator-csharp-client/Models/Messages/Entities/StreamEndReason.cs`
- `mailinator-csharp-client-unit-tests/MessageStreamTests.cs`
- `mailinator-csharp-client-tests/MessageStreamEndpointTests.cs`

Changed:

- `mailinator-csharp-client/Clients/HttpClient/HttpClient.cs`: implement `IStreamingHttpClient`.
- `mailinator-csharp-client/Clients/ApiClients/Messages/MessagesClient.cs`: the four methods.
- `mailinator-csharp-client/Models/Messages/Entities/Message.cs`: add `Ip`.
- `.env.example`: add `MAILINATOR_TEST_RUN_STREAM` (opt-in flag only, no secret).
- `README.md`, `EXAMPLES.md`, `CHANGELOG.md`, `ROADMAP.md`, `TESTING.md`.

`InternalsVisibleTo` for the unit-test assembly is needed if `MessageStreamReader` stays internal.

## Tests

Work test-first: write each test, watch it fail, then implement.

### Offline unit tests (`mailinator-csharp-client-unit-tests`, MSTest, net8.0)

The fake implements both `IHttpClient` and `IStreamingHttpClient`. It records the `RestRequest` and returns an `HttpResponseMessage` whose content is a test stream. The test stream can deliver bytes in small chunks, optionally with delays, and can stay open until disposed. Fixtures are inline strings that reproduce the captured framing with made-up values. Do not use real captured data.

Request construction:

1. Domain route: method `GET`, resource `domains/{domain}/stream`, URL segment, and only the query parameters that are set.
2. Inbox route: resource `domains/{domain}/stream/{inbox}`, both URL segments.
3. `Full = true` sends `full=true` in lowercase. `Limit`, `ThrottleInterval` and `Delete` pass through unchanged. `MaxDuration` and `IdleTimeout` are never sent.
4. Defaults: `Domain` is `"private"` and no query parameters are sent.

Parsing and delivery:

5. Pings are skipped, and two summaries separated by `\r\n` produce two `Message` objects with `Id`, `To`, `Domain`, `Time`, `Source` and `Ip` populated.
6. An object split across chunk boundaries, including mid-string, is delivered once and intact.
7. A full-message line over 30 KB maps `Headers` and `Parts` (`Body`, `Headers`).
8. A JSON object with neither `ping` nor `id` is skipped.
9. A non-JSON line throws `ApiException`.

End conditions and errors:

10. The server ends the stream after two messages: the result is `ServerClosed` with `MessageCount == 2`, and `Collect…Async` returns both in order.
11. With a held-open stream and a short `MaxDuration`, the result is `DurationElapsed` with the messages received so far.
12. With a stream that goes silent and a short `IdleTimeout`, the result is `IdleTimeout`.
13. The caller cancels mid-stream: `OperationCanceledException` is thrown, and messages delivered before cancellation stay delivered.
14. An empty-body 500 throws `ApiException` with `HttpStatusCode == 500` and an explanatory `ErrorMessage`.
15. An `onMessage` exception propagates unchanged, and the response is disposed.
16. An `IHttpClient` without `IStreamingHttpClient` throws `NotSupportedException`.
17. Argument validation: null request, missing domain or inbox, `Limit <= 0`, invalid durations, null callback.

Keep timing-based tests fast (durations in the tens of milliseconds) and deterministic. Prefer a test stream that blocks until disposed over real sleeps.

### Live integration test (`mailinator-csharp-client-tests`)

The captures showed that the stream only delivers real email arrivals, and the user reports that injecting messages through the API does not trigger it. The live test therefore needs a person to send an email while it runs.

- Run only when `MAILINATOR_TEST_RUN_STREAM=1`, `MAILINATOR_TEST_API_TOKEN`, `MAILINATOR_TEST_DOMAIN_PRIVATE` and `MAILINATOR_TEST_INBOX` are set. Otherwise it is inconclusive, matching the webhook tests.
- Open an inbox stream with `Limit = 1` and `MaxDuration = 2 minutes`, and write the target address to test output.
- Pass on `ServerClosed` with one message for the configured inbox. Report inconclusive on `DurationElapsed` with zero messages (nobody sent an email). Fail on any exception.
- Document in `TESTING.md` that an empty 500 right after another stream usually clears within several minutes.

### Verification

- `dotnet build mailinator-csharp-client.sln` (both target frameworks).
- `dotnet test mailinator-csharp-client-unit-tests/mailinator-csharp-client-unit-tests.csproj`.
- `dotnet run --project eng/OpenApiCoverageCheck -- --spec <checked-out spec>`. The expected result is no operations missing from the SDK, with 31 exact matches.
- The live test, run once by hand with an email sent during the window.

## Documentation

- `EXAMPLES.md`: a "Stream messages" section with a callback example (log each message, stop after 2 minutes), a `Collect` example for tests, and a short note on the one-stream-at-a-time behavior and the empty 500.
- `README.md`: mention streaming support where features are listed.
- `CHANGELOG.md`: an `Added` entry for the four methods, the request and response models, `IStreamingHttpClient`, and `Message.Ip`. The change is additive, so it fits a minor release (2.1.0). The version bump itself is a release decision.
- `ROADMAP.md`: remove the two spec-to-SDK work items and refresh the gap-analysis numbers from the coverage tool.
- `TESTING.md`: the new unit-test filter and the live-test procedure.

## Out of scope

- Automatic reconnection or resume. The API has no resume token.
- `IAsyncEnumerable<Message>`: it would need `Microsoft.Bcl.AsyncInterfaces` and C# 8 on these target frameworks. Reconsider in a release that already takes that dependency.
- Client-side filtering, deduplication or rate limiting.
- Changing how existing endpoints serialize booleans (`True`/`False`).

## Open questions for Mailinator

1. Is there a limit on concurrent streams per team, and is the empty 500 that limit? If so, could it return a 409 or 429 with an error body?
2. Does `throttleInterval` take a duration string (`"1s"`, per the spec) or milliseconds (`1000`, per the Ruby SDK)? Are throttled messages dropped or delayed?
3. What is the default `limit` when it's omitted?
4. Does the inbox route support `*` prefixes?
