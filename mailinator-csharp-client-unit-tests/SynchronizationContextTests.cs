using System;
using System.Net;
using System.Threading;
using mailinator_csharp_client.Clients.ApiClients.Messages;
using mailinator_csharp_client.Models.Messages.Requests;
using mailinator_csharp_client.Models.Responses;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SdkHttpClient = mailinator_csharp_client.Clients.HttpClient.HttpClient;

namespace mailinator_csharp_client_unit_tests
{
    /// <summary>
    /// A UI thread or classic ASP.NET request that blocks on an SDK call with .Result must not hang.
    /// </summary>
    [TestClass]
    public class SynchronizationContextTests
    {
        private const string BaseUri = "https://api.example.test/api/v2";
        private static readonly TimeSpan HangTimeout = TimeSpan.FromSeconds(10);

        [TestMethod]
        public void BlockingOnSdkCall_FromThreadWithSynchronizationContext_DoesNotHang()
        {
            var handler = StubHttpMessageHandler.JsonAfterDelay(HttpStatusCode.OK, "{\"headers\":{\"subject\":\"Hello\"}}");
            var client = new MessagesClient(new SdkHttpClient(BaseUri, handler), "domains");
            var context = new BlockedThreadSynchronizationContext();
            GetMessageHeadersResponse response = null;
            Exception failure = null;

            var thread = new Thread(() =>
            {
                SynchronizationContext.SetSynchronizationContext(context);
                try
                {
                    response = client.GetMessageHeadersAsync(new GetMessageHeadersRequest { Domain = "private", MessageId = "1" })
                        .GetAwaiter().GetResult();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            })
            { IsBackground = true };

            thread.Start();
            var finished = thread.Join(HangTimeout);

            Assert.IsTrue(finished,
                $"The call hung: {context.PostCount} continuation(s) were queued for the blocked thread instead of running elsewhere.");
            Assert.IsNull(failure, failure?.ToString());
            Assert.AreEqual("Hello", response.Headers["subject"]);
        }

        /// <summary>
        /// Stands in for a UI or ASP.NET context whose only thread is blocked waiting for the result:
        /// work posted to it never runs.
        /// </summary>
        private sealed class BlockedThreadSynchronizationContext : SynchronizationContext
        {
            private int postCount;

            public int PostCount => Volatile.Read(ref postCount);

            public override void Post(SendOrPostCallback callback, object state)
            {
                Interlocked.Increment(ref postCount);
            }

            public override void Send(SendOrPostCallback callback, object state)
            {
                throw new NotSupportedException("The owning thread is blocked.");
            }
        }
    }
}
