using mailinator_csharp_client.Clients.ApiClients.Messages;
using mailinator_csharp_client.Helpers;
using mailinator_csharp_client.Models.Messages.Requests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Net;
using System.Threading.Tasks;
using SdkHttpClient = mailinator_csharp_client.Clients.HttpClient.HttpClient;

namespace mailinator_csharp_client_tests
{
    /// <summary>
    /// Exercises the real .NET Framework network stack against the net471 build. Needs no API token:
    /// the .invalid top-level domain never resolves (RFC 2606), so no request reaches Mailinator.
    /// </summary>
    [TestClass]
    public class ApiExceptionTransportTests
    {
        [TestMethod, TestCategory("ApiException.TransportFailure")]
        public async Task TransportFailureIncludesCauseAsInnerExceptionAsync()
        {
            var httpClient = new SdkHttpClient("unused-token", "https://api.mailinator.invalid/api/v2");
            var messagesClient = new MessagesClient(httpClient, "domains");

            var exception = await Assert.ThrowsExactlyAsync<ApiException>(async () =>
            {
                await messagesClient.GetMessageHeadersAsync(new GetMessageHeadersRequest { Domain = "private", MessageId = "1" });
            });

            Assert.AreEqual((HttpStatusCode)0, exception.HttpStatusCode);
            Assert.IsNotNull(exception.InnerException, "The DNS failure should be kept as the inner exception.");
        }
    }
}
