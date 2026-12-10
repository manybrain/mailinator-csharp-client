using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using mailinator_csharp_client.Helpers;
using mailinator_csharp_client.Models.Responses;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;
using RestSharp;
using SdkHttpClient = mailinator_csharp_client.Clients.HttpClient.HttpClient;

namespace mailinator_csharp_client_unit_tests
{
    [TestClass]
    public class ApiExceptionTests
    {
        private const string BaseUri = "https://api.example.test/api/v2";

        [TestMethod]
        public async Task ExecuteAsync_WhenTransportFails_IncludesCauseAsInnerException()
        {
            var cause = new HttpRequestException("Simulated connection failure.");
            var client = new SdkHttpClient(BaseUri, StubHttpMessageHandler.Throwing(cause));

            var exception = await Assert.ThrowsExactlyAsync<ApiException>(
                () => client.ExecuteAsync<GetMessageHeadersResponse>(client.GetRequest("domains/private/messages/1/headers", Method.Get)));

            Assert.AreEqual((HttpStatusCode)0, exception.HttpStatusCode);
            AssertInnerExceptionChainContains(exception, cause);
        }

        [TestMethod]
        public async Task ExecuteAsyncWithCustomDeserializer_WhenTransportFails_IncludesCauseAsInnerException()
        {
            var cause = new HttpRequestException("Simulated connection failure.");
            var client = new SdkHttpClient(BaseUri, StubHttpMessageHandler.Throwing(cause));

            var exception = await Assert.ThrowsExactlyAsync<ApiException>(
                () => client.ExecuteAsync(client.GetRequest("domains/private/messages/1/raw", Method.Get), response => response.Content));

            Assert.AreEqual((HttpStatusCode)0, exception.HttpStatusCode);
            AssertInnerExceptionChainContains(exception, cause);
        }

        [TestMethod]
        public async Task ExecuteAsync_WhenJsonIsInvalid_IncludesDeserializationErrorAsInnerException()
        {
            var client = new SdkHttpClient(BaseUri, StubHttpMessageHandler.Json(HttpStatusCode.OK, "{\"headers\": not-json"));

            var exception = await Assert.ThrowsExactlyAsync<ApiException>(
                () => client.ExecuteAsync<GetMessageHeadersResponse>(client.GetRequest("domains/private/messages/1/headers", Method.Get)));

            Assert.AreEqual(HttpStatusCode.OK, exception.HttpStatusCode);
            Assert.IsInstanceOfType<JsonException>(exception.InnerException);
        }

        [TestMethod]
        public async Task ExecuteAsync_WhenApiReturnsErrorStatus_KeepsStatusContentAndCause()
        {
            const string body = "{\"error\":\"Not found\"}";
            var client = new SdkHttpClient(BaseUri, StubHttpMessageHandler.Json(HttpStatusCode.NotFound, body));

            var exception = await Assert.ThrowsExactlyAsync<ApiException>(
                () => client.ExecuteAsync<GetMessageHeadersResponse>(client.GetRequest("domains/private/messages/1/headers", Method.Get)));

            Assert.AreEqual(HttpStatusCode.NotFound, exception.HttpStatusCode);
            Assert.AreEqual(body, exception.Content);
            // RestSharp reports error statuses as an HttpRequestException, which the SDK now passes through.
            Assert.IsInstanceOfType<HttpRequestException>(exception.InnerException);
        }

        [TestMethod]
        public void Constructor_WithInnerException_SetsResponseDetailsAndInnerException()
        {
            var cause = new TimeoutException("Simulated timeout.");

            var exception = new ApiException(HttpStatusCode.BadGateway, "Bad Gateway", "body", "error", cause);

            Assert.AreEqual(HttpStatusCode.BadGateway, exception.HttpStatusCode);
            Assert.AreEqual("Bad Gateway", exception.StatusDescription);
            Assert.AreEqual("body", exception.Content);
            Assert.AreEqual("error", exception.ErrorMessage);
            Assert.AreSame(cause, exception.InnerException);
            Assert.AreEqual(
                "StatusCode: BadGateway. Status description: Bad Gateway. Content: body. ErrorMessage: error",
                exception.Message);
        }

        [TestMethod]
        public void Constructor_WithoutInnerException_KeepsExistingBehavior()
        {
            var exception = new ApiException(HttpStatusCode.NotFound, "Not Found", "body", "error");

            Assert.AreEqual(HttpStatusCode.NotFound, exception.HttpStatusCode);
            Assert.AreEqual("Not Found", exception.StatusDescription);
            Assert.AreEqual("body", exception.Content);
            Assert.AreEqual("error", exception.ErrorMessage);
            Assert.IsNull(exception.InnerException);
            Assert.AreEqual(
                "StatusCode: NotFound. Status description: Not Found. Content: body. ErrorMessage: error",
                exception.Message);
        }

        private static void AssertInnerExceptionChainContains(Exception exception, Exception expected)
        {
            for (var inner = exception.InnerException; inner != null; inner = inner.InnerException)
            {
                if (ReferenceEquals(inner, expected))
                    return;
            }

            Assert.Fail($"Expected {expected.GetType().Name} in the inner-exception chain, but InnerException was {exception.InnerException?.GetType().Name ?? "null"}.");
        }
    }
}
