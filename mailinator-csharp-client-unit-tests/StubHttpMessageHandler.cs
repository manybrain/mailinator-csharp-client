using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace mailinator_csharp_client_unit_tests
{
    /// <summary>Answers every request without touching the network.</summary>
    internal sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> respond;
        private readonly bool completeAsynchronously;

        private StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> respond, bool completeAsynchronously = false)
        {
            this.respond = respond;
            this.completeAsynchronously = completeAsynchronously;
        }

        public static StubHttpMessageHandler Throwing(Exception exception)
        {
            return new StubHttpMessageHandler(_ => throw exception);
        }

        public static StubHttpMessageHandler Json(HttpStatusCode statusCode, string body)
        {
            return new StubHttpMessageHandler(request => JsonResponse(statusCode, body));
        }

        /// <summary>
        /// Like <see cref="Json"/>, but responds later on a thread-pool thread, as a real network response does.
        /// Awaits on the response then resume through the caller's SynchronizationContext unless they opt out.
        /// </summary>
        public static StubHttpMessageHandler JsonAfterDelay(HttpStatusCode statusCode, string body)
        {
            return new StubHttpMessageHandler(request => JsonResponse(statusCode, body), completeAsynchronously: true);
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (completeAsynchronously)
                await Task.Delay(10, cancellationToken).ConfigureAwait(false);

            return respond(request);
        }

        private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string body)
        {
            return new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        }
    }
}
