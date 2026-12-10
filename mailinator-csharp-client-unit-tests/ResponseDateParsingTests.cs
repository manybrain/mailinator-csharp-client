using System;
using System.Net;
using System.Threading.Tasks;
using mailinator_csharp_client.Clients.ApiClients.Messages;
using mailinator_csharp_client.Clients.ApiClients.Stats;
using mailinator_csharp_client.Models.Messages.Requests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SdkHttpClient = mailinator_csharp_client.Clients.HttpClient.HttpClient;

namespace mailinator_csharp_client_unit_tests
{
    /// <summary>
    /// Runs JSON through the SDK's own deserializer, which the JsonConvert-based model tests do not cover.
    /// </summary>
    [TestClass]
    public class ResponseDateParsingTests
    {
        private const string BaseUri = "https://api.example.test/api/v2";
        private const string IsoTimestamp = "2026-12-04T10:00:00Z";
        private const string Rfc1123Date = "Fri, 04 Dec 2026 10:00:00 +0000";

        [TestMethod]
        public async Task GetMessageHeadersAsync_KeepsIsoFormattedHeaderValuesAsStrings()
        {
            var json = "{\"headers\":{\"x-sent-at\":\"" + IsoTimestamp + "\",\"date\":\"" + Rfc1123Date + "\"}}";
            var client = new MessagesClient(new SdkHttpClient(BaseUri, StubHttpMessageHandler.Json(HttpStatusCode.OK, json)), "domains");

            var response = await client.GetMessageHeadersAsync(new GetMessageHeadersRequest { Domain = "private", MessageId = "1" });

            Assert.AreEqual(IsoTimestamp, response.Headers["x-sent-at"]);
            Assert.AreEqual(Rfc1123Date, response.Headers["date"]);
        }

        [TestMethod]
        public async Task FetchMessageAsync_KeepsIsoFormattedHeaderValuesAsStrings()
        {
            var json = "{\"id\":\"1\",\"headers\":{\"x-sent-at\":\"" + IsoTimestamp + "\"}}";
            var client = new MessagesClient(new SdkHttpClient(BaseUri, StubHttpMessageHandler.Json(HttpStatusCode.OK, json)), "domains");

            var response = await client.FetchMessageAsync(new FetchMessageRequest { Domain = "private", MessageId = "1" });

            Assert.AreEqual(IsoTimestamp, response.Headers["x-sent-at"]);
        }

        [TestMethod]
        public async Task GetTeamInfoAsync_StillParsesServerTimeAsDateTime()
        {
            var json = "{\"server_time\":\"" + IsoTimestamp + "\",\"domains\":[\"example.com\"]}";
            var client = new StatsClient(new SdkHttpClient(BaseUri, StubHttpMessageHandler.Json(HttpStatusCode.OK, json)), string.Empty);

            var response = await client.GetTeamInfoAsync();

            Assert.AreEqual(new DateTime(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc), response.ServerTime);
            Assert.AreEqual(DateTimeKind.Utc, response.ServerTime.Kind);
        }
    }
}
