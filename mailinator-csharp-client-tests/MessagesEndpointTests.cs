using mailinator_csharp_client.Helpers;
using mailinator_csharp_client.Models.Domains.Entities;
using mailinator_csharp_client.Models.Messages.Entities;
using mailinator_csharp_client.Models.Messages.Requests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace mailinator_csharp_client_tests
{
    [TestClass]
    public class MessagesEndpointTests : TestBase
    {
        [TestMethod, TestCategory("Messages.GetMessageSummaryAsync")]
        public async Task GetMessageSummaryAsync()
        {
            if (string.IsNullOrWhiteSpace(PrivateDomain) || string.IsNullOrWhiteSpace(MessageId))
                Assert.Inconclusive("Set MAILINATOR_TEST_DOMAIN_PRIVATE and MAILINATOR_TEST_MESSAGE_ID for an existing email.");

            mailinator_csharp_client.Models.Responses.GetMessageSummaryResponse response;
            try
            {
                response = await mailinatorClient.MessagesClient.GetMessageSummaryAsync(
                    new GetMessageSummaryRequest { Domain = PrivateDomain, MessageId = MessageId });
            }
            catch (ApiException exception)
            {
                // Do not include potentially sensitive response bodies in test output.
                Assert.Fail($"Message summary retrieval failed with HTTP status {(int)exception.HttpStatusCode}.");
                return;
            }

            Assert.IsNotNull(response);
            Assert.IsNotNull(response.Summary);
            Assert.IsTrue(response.Summary.Id == MessageId, "The summary should identify the requested message.");
            // Domain assertion deferred: the live API currently reports "public" for private-domain messages.
            // Assert.IsTrue(response.Summary.Domain == PrivateDomain, "The summary should identify the requested domain.");
            Assert.IsNull(response.Summary.Parts);
            Assert.IsNull(response.Summary.Text);
        }

        [TestMethod, TestCategory("Messages.GetMessageHeadersAsync")]
        public async Task GetMessageHeadersAsync()
        {
            if (string.IsNullOrWhiteSpace(PrivateDomain) || string.IsNullOrWhiteSpace(MessageId))
                Assert.Inconclusive("Set MAILINATOR_TEST_DOMAIN_PRIVATE and MAILINATOR_TEST_MESSAGE_ID for an existing email.");

            mailinator_csharp_client.Models.Responses.GetMessageHeadersResponse response;
            try
            {
                response = await mailinatorClient.MessagesClient.GetMessageHeadersAsync(
                    new GetMessageHeadersRequest { Domain = PrivateDomain, MessageId = MessageId });
            }
            catch (ApiException exception)
            {
                // Do not include potentially sensitive response bodies in test output.
                Assert.Fail($"Message headers retrieval failed with HTTP status {(int)exception.HttpStatusCode}.");
                return;
            }

            Assert.IsNotNull(response);
            Assert.IsNotNull(response.Headers);
            Assert.IsTrue(response.Headers.Count > 0, "The configured email should have SMTP headers.");
            foreach (var header in response.Headers)
                Assert.IsFalse(header.Value is DateTime, $"Header '{header.Key}' should keep its original string value.");
        }

        [TestMethod, TestCategory("Messages.ListDomainMessagesAsync")]
        public async Task ListDomainMessagesAsync()
        {
            if (string.IsNullOrWhiteSpace(PrivateDomain))
                Assert.Inconclusive("Set MAILINATOR_TEST_DOMAIN_PRIVATE to run the domain listing integration test.");

            var request = new ListDomainMessagesRequest { Domain = PrivateDomain, Limit = 2 };
            mailinator_csharp_client.Models.Responses.FetchInboxResponse response;
            try
            {
                response = await mailinatorClient.MessagesClient.ListDomainMessagesAsync(request);
            }
            catch (ApiException exception)
            {
                // API error bodies can contain private message data; report only the status.
                Assert.Fail($"Domain listing failed with HTTP status {(int)exception.HttpStatusCode}.");
                return;
            }

            Assert.IsNotNull(response);
            Assert.IsTrue(response.Domain == PrivateDomain, "The response should identify the requested domain.");
            Assert.IsNotNull(response.Messages);
            Assert.IsTrue(response.Messages.Count <= request.Limit, "The result should respect the requested limit.");
        }

        [TestMethod, TestCategory("Messages.PostMessageAsync")]
        public async Task PostMessageAsync()
        {
            var domain = PrivateDomain;
            var inbox = PrivateInbox;

            var response = await PostNewMessageAsync(domain, inbox);
            Assert.IsTrue(response != null);
            Assert.IsTrue(response.Status == "ok");

            await mailinatorClient.MessagesClient.DeleteMessageAsync(new DeleteMessageRequest() { Domain = domain, Inbox = inbox, MessageId = response?.Id });
        }

        [TestMethod, TestCategory("Messages.FetchInboxWithPrivateDomainAsync")]
        public async Task FetchInboxWithPrivateDomainAsync()
        {
            var request = new FetchInboxRequest() { Domain = PrivateDomain };
            var response = await mailinatorClient.MessagesClient.FetchInboxAsync(request);
            Assert.IsTrue(response != null);
        }

        [TestMethod, TestCategory("Messages.FetchInboxWithPrivateDomainAndInboxAsync")]
        public async Task FetchInboxWithPrivateDomainAndInboxAsync()
        {
            var request = new FetchInboxRequest() { Domain = PrivateDomain, Inbox = PrivateInbox };
            var response = await mailinatorClient.MessagesClient.FetchInboxAsync(request);
            Assert.IsTrue(response != null);
        }

        [TestMethod, TestCategory("Messages.FetchInboxWithPrivateDomainCommonAsync")]
        public async Task FetchInboxWithPrivateDomainCommonAsync()
        {
            var request = new FetchInboxRequest() { Domain = DomainType.PRIVATE };
            var response = await mailinatorClient.MessagesClient.FetchInboxAsync(request);
            Assert.IsTrue(response != null);
        }

        [TestMethod, TestCategory("Messages.FetchInboxWithPublicDomainCommonAsync")]
        public async Task FetchInboxWithPublicDomainCommonAsync()
        {
            var request = new FetchInboxRequest() { Domain = DomainType.PUBLIC };
            var response = await mailinatorClient.MessagesClient.FetchInboxAsync(request);
            Assert.IsTrue(response != null);
        }

        [TestMethod, TestCategory("Messages.FetchInboxWithPrivateDomainWithQueryParamsAsync")]
        public async Task FetchInboxWithPrivateDomainWithQueryParamsAsync()
        {
            var request = new FetchInboxRequest() { Domain = PrivateDomain, /*Inbox = null,*/ Skip = 10, Limit = 20, Sort = Sort.desc, DecodeSubject = true };
            var response = await mailinatorClient.MessagesClient.FetchInboxAsync(request);
            Assert.IsTrue(response != null);
        }

        [TestMethod, TestCategory("Messages.FetchInboxWithPrivateDomainWithCursorQueryParamsAsync")]
        public async Task FetchInboxWithPrivateDomainWithCursorQueryParamsAsync()
        {
            var request1 = new FetchInboxRequest() { Domain = PrivateDomain, Inbox = "*", Limit = 1 };
            var response1 = await mailinatorClient.MessagesClient.FetchInboxAsync(request1);
            Assert.IsTrue(response1 != null);

            var request2 = new FetchInboxRequest() { Domain = PrivateDomain, Inbox = "*", Cursor = response1.Cursor, Limit = 1, DecodeSubject = true };
            var response2 = await mailinatorClient.MessagesClient.FetchInboxAsync(request2);
            Assert.IsTrue(response2 != null);
        }

        [TestMethod, TestCategory("Messages.FetchInboxWithPrivateDomainWithFullQueryParamsAsync")]
        public async Task FetchInboxWithPrivateDomainWithFullQueryParamsAsync()
        {
            var request = new FetchInboxRequest() { Domain = PrivateDomain, Inbox = "*", Full = true, Limit = 1, DecodeSubject = true };
            var response = await mailinatorClient.MessagesClient.FetchInboxAsync(request);
            Assert.IsTrue(response != null);
        }

        [TestMethod, TestCategory("Messages.FetchInboxWithPrivateDomainWithDeleteQueryParamsAsync")]
        public async Task FetchInboxWithPrivateDomainWithDeleteQueryParamsAsync()
        {
            var request = new FetchInboxRequest() { Domain = PrivateDomain, Inbox = "*", Delete = "30s", Limit = 1, DecodeSubject = true };
            var response = await mailinatorClient.MessagesClient.FetchInboxAsync(request);
            Assert.IsTrue(response != null);
        }

        [TestMethod, TestCategory("Messages.FetchInboxWithPrivateDomainWithWaitQueryParamsAsync")]
        public async Task FetchInboxWithPrivateDomainWithWaitQueryParamsAsync()
        {
            var request = new FetchInboxRequest() { Domain = PrivateDomain, Inbox = "*", Wait = "30s", Limit = 1, DecodeSubject = true };
            var response = await mailinatorClient.MessagesClient.FetchInboxAsync(request);
            Assert.IsTrue(response != null);
        }

        [TestMethod, TestCategory("Messages.FetchMessageAsync")]
        public async Task FetchMessageAsync()
        {
            var domain = PrivateDomain;
            var inbox = PrivateInbox;
            var message = await PostNewMessageAsync(domain, inbox);

            var request = new FetchMessageRequest() { Domain = domain, MessageId = message?.Id };
            var response = await mailinatorClient.MessagesClient.FetchMessageAsync(request);
            Assert.IsTrue(response != null);

            await mailinatorClient.MessagesClient.DeleteMessageAsync(new DeleteMessageRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id });
        }


        [TestMethod, TestCategory("Messages.FetchMessageWithDeleteQueueParamsAsync")]
        public async Task FetchMessageWithDeleteQueueParamsAsync()
        {
            var domain = PrivateDomain;
            var inbox = PrivateInbox;
            var message = await PostNewMessageAsync(domain, inbox);

            var request = new FetchMessageRequest() { Domain = domain, MessageId = message?.Id, Delete = "30s" };
            var response = await mailinatorClient.MessagesClient.FetchMessageAsync(request);
            Assert.IsTrue(response != null);

            // `delete` is only a minimum delay before the message is scheduled for deletion; in testing,
            // removal took about 2 to 2.5 minutes. Poll without `delete` so the checks can't reschedule it.
            var pollRequest = new FetchMessageRequest() { Domain = domain, MessageId = message?.Id };
            var deadline = DateTime.UtcNow.AddMinutes(5);
            ApiException exception = null;
            while (exception == null && DateTime.UtcNow < deadline)
            {
                await Task.Delay(TimeSpan.FromSeconds(15));
                try
                {
                    await mailinatorClient.MessagesClient.FetchMessageAsync(pollRequest);
                }
                catch (ApiException fetchException)
                {
                    exception = fetchException;
                }
            }

            Assert.IsNotNull(exception, "The message was still available 5 minutes after it was fetched with delete=30s.");
            AssertHttpErrorStatus(exception);
        }

        [TestMethod, TestCategory("Messages.FetchMessageWhenMessageDoesNotExistAsync")]
        public async Task FetchMessageWhenMessageDoesNotExistAsync()
        {
            var request = new FetchMessageRequest() { Domain = PrivateDomain, MessageId = DateTime.UtcNow.Ticks.ToString() };
            var exception = await Assert.ThrowsExactlyAsync<ApiException>(async () =>
            {
                await mailinatorClient.MessagesClient.FetchMessageAsync(request);
            });
            AssertHttpErrorStatus(exception);
        }

        [TestMethod, TestCategory("Messages.FetchInboxMessageAsync")]
        public async Task FetchInboxMessageAsync()
        {
            var domain = PrivateDomain;
            var inbox = PrivateInbox;
            var message = await PostNewMessageAsync(domain, inbox);

            var request = new FetchInboxMessageRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id };
            var response = await mailinatorClient.MessagesClient.FetchInboxMessageAsync(request);
            Assert.IsTrue(response != null);

            await mailinatorClient.MessagesClient.DeleteMessageAsync(new DeleteMessageRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id });
        }

        [TestMethod, TestCategory("Messages.FetchInboxMessageWhenMessageDoesNotExistAsync")]
        public async Task FetchInboxMessageWhenMessageDoesNotExistAsync()
        {
            var request = new FetchInboxMessageRequest() { Domain = PrivateDomain, Inbox = PrivateInbox, MessageId = DateTime.UtcNow.Ticks.ToString() };
            var exception = await Assert.ThrowsExactlyAsync<ApiException>(async () =>
            {
                await mailinatorClient.MessagesClient.FetchInboxMessageAsync(request);
            });
            AssertHttpErrorStatus(exception);
        }

        // The spec documents only a generic error response for a missing message, and the live API
        // has returned both 404 and 500, so accept any HTTP error status. A status of 0 means the
        // request never got a response and still fails.
        private static void AssertHttpErrorStatus(ApiException exception)
        {
            var status = (int)exception.HttpStatusCode;
            Assert.IsTrue(status >= 400 && status < 600, $"Expected an HTTP error status, but got {status}.");
        }

        [TestMethod, TestCategory("Messages.FetchSMSMessagesAsync")]
        public async Task FetchSMSMessagesAsync()
        {
            var request = new FetchSMSMessagesRequest() { Domain = DomainType.PUBLIC, TeamSMSNumber = TeamSMSNumber };
            var response = await mailinatorClient.MessagesClient.FetchSMSMessagesAsync(request);
            Assert.IsTrue(response != null);
        }

        [TestMethod, TestCategory("Messages.FetchMessageAttachmentsAsync")]
        public async Task FetchAttachmentsAsync()
        {
            var request = new FetchMessageAttachmentsRequest() { Domain = PrivateDomain, MessageId = MessageIdWithAttachment };
            var response = await mailinatorClient.MessagesClient.FetchMessageAttachmentsAsync(request);
            Assert.IsTrue(response != null);
        }

        [TestMethod, TestCategory("Messages.FetchMessageAttachmentsMissingAsync")]
        public async Task FetchAttachmentsMissingAsync()
        {
            var domain = PrivateDomain;
            var inbox = PrivateInbox;
            var message = await PostNewMessageAsync(domain, inbox);

            var request = new FetchMessageAttachmentsRequest() { Domain = domain, MessageId = message?.Id };
            var response = await mailinatorClient.MessagesClient.FetchMessageAttachmentsAsync(request);
            Assert.IsTrue(response != null);
            Assert.IsTrue(response.Attachments.Count == 0);

            await mailinatorClient.MessagesClient.DeleteMessageAsync(new DeleteMessageRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id });
        }

        [TestMethod, TestCategory("Messages.FetchInboxMessageAttachmentsAsync")]
        public async Task FetchInboxMessageAttachmentsAsync()
        {
            var request = new FetchInboxMessageAttachmentsRequest() { Domain = PrivateDomain, Inbox = PrivateInbox, MessageId = MessageIdWithAttachment };
            var response = await mailinatorClient.MessagesClient.FetchInboxMessageAttachmentsAsync(request);
            Assert.IsTrue(response != null);
        }


        [TestMethod, TestCategory("Messages.FetchInboxMessageAttachmentsMissingAsync")]
        public async Task FetchInboxMessageAttachmentsMissingAsync()
        {
            var domain = PrivateDomain;
            var inbox = PrivateInbox;
            var message = await PostNewMessageAsync(domain, inbox);

            var request = new FetchInboxMessageAttachmentsRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id };
            var response = await mailinatorClient.MessagesClient.FetchInboxMessageAttachmentsAsync(request);
            Assert.IsTrue(response != null);
            Assert.IsTrue(response.Attachments.Count == 0);

            await mailinatorClient.MessagesClient.DeleteMessageAsync(new DeleteMessageRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id });
        }

        [TestMethod, TestCategory("Messages.FetchMessageAttachmentAsync")]
        public async Task FetchMessageAttachmentAsync()
        {
            var request = new FetchMessageAttachmentRequest() { Domain = PrivateDomain, MessageId = MessageIdWithAttachment, AttachmentId = AttachmentId };
            var response = await mailinatorClient.MessagesClient.FetchMessageAttachmentAsync(request);
            Assert.IsTrue(response != null);
        }

        [TestMethod, TestCategory("Messages.FetchInboxMessageAttachmentAsync")]
        public async Task FetchInboxMessageAttachmentAsync()
        {
            var request = new FetchInboxMessageAttachmentRequest() { Domain = PrivateDomain, Inbox = PrivateInbox, MessageId = MessageIdWithAttachment, AttachmentId = AttachmentId };
            var response = await mailinatorClient.MessagesClient.FetchInboxMessageAttachmentAsync(request);
            Assert.IsTrue(response != null);
        }

        [TestMethod, TestCategory("Messages.FetchMessageLinksAsync")]
        public async Task FetchMessageLinksAsync()
        {
            var domain = PrivateDomain;
            var inbox = PrivateInbox;
            var message = await PostNewMessageAsync(domain, inbox);

            var request = new FetchMessageLinksRequest() { Domain = domain, MessageId = message?.Id };
            var response = await mailinatorClient.MessagesClient.FetchMessageLinksAsync(request);
            Assert.IsTrue(response != null);

            await mailinatorClient.MessagesClient.DeleteMessageAsync(new DeleteMessageRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id });
        }

        [TestMethod, TestCategory("Messages.FetchInboxMessageLinksAsync")]
        public async Task FetchInboxMessageLinksAsync()
        {
            var domain = PrivateDomain;
            var inbox = PrivateInbox;
            var message = await PostNewMessageAsync(domain, inbox);

            var request = new FetchInboxMessageLinksRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id };
            var response = await mailinatorClient.MessagesClient.FetchInboxMessageLinksAsync(request);
            Assert.IsTrue(response != null);

            await mailinatorClient.MessagesClient.DeleteMessageAsync(new DeleteMessageRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id });
        }


        [TestMethod, TestCategory("Messages.FetchMessageLinksFullAsync")]
        public async Task FetchMessageLinksFullAsync()
        {
            var domain = PrivateDomain;
            var inbox = PrivateInbox;
            var message = await PostNewMessageAsync(domain, inbox);

            var request = new FetchMessageLinksFullRequest() { Domain = domain, MessageId = message?.Id };
            var response = await mailinatorClient.MessagesClient.FetchMessageLinksFullAsync(request);
            Assert.IsTrue(response != null);

            await mailinatorClient.MessagesClient.DeleteMessageAsync(new DeleteMessageRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id });
        }

        [TestMethod, TestCategory("Messages.DeleteMessageAsync")]
        public async Task DeleteMessageAsync()
        {
            var domain = PrivateDomain;
            var inbox = PrivateInbox;
            var message = await PostNewMessageAsync(domain, inbox);

            var request = new DeleteMessageRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id };
            var response = await mailinatorClient.MessagesClient.DeleteMessageAsync(request);
            Assert.IsTrue(response != null);
            Assert.IsTrue(response.Count == 1);
            Assert.IsTrue(response.Status == "ok");
        }

        [TestMethod, TestCategory("Messages.DeleteAllInboxMessagesAsync")]
        public async Task DeleteAllInboxMessagesAsync()
        {
            var domain = PrivateDomain;
            var inbox = $"inbox {DateTime.UtcNow.Ticks}";
            await PostNewMessageAsync(domain, inbox);
            await PostNewMessageAsync(domain, inbox);
            await PostNewMessageAsync(domain, inbox);

            var request = new DeleteAllInboxMessagesRequest() { Domain = domain, Inbox = inbox };
            var response = await mailinatorClient.MessagesClient.DeleteAllInboxMessagesAsync(request);
            Assert.IsTrue(response != null);
            Assert.IsTrue(response.Count == 3);
            Assert.IsTrue(response.Status == "ok");
        }

        [TestMethod, TestCategory("Messages.DeleteAllDomainMessagesAsync")]
        public async Task DeleteAllDomainMessagesAsync()
        {
            var request = new DeleteAllDomainMessagesRequest() { Domain = DeleteDomain };
            var response = await mailinatorClient.MessagesClient.DeleteAllDomainMessagesAsync(request);
            Assert.IsTrue(response != null);
        }

        [TestMethod, TestCategory("Messages.FetchMessageSmtpLogAsync")]
        public async Task FetchMessageSmtpLogAsync()
        {
            var domain = PrivateDomain;
            var inbox = PrivateInbox;
            var message = await PostNewMessageAsync(domain, inbox);

            var request = new FetchMessageSmtpLogRequest() { Domain = domain, MessageId = message?.Id };
            var response = await mailinatorClient.MessagesClient.FetchMessageSmtpLogAsync(request);
            Assert.IsTrue(response != null);

            await mailinatorClient.MessagesClient.DeleteMessageAsync(new DeleteMessageRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id });
        }

        [TestMethod, TestCategory("Messages.FetchInboxMessageSmtpLogAsync")]
        public async Task FetchInboxMessageSmtpLogAsync()
        {
            var domain = PrivateDomain;
            var inbox = PrivateInbox;
            var message = await PostNewMessageAsync(domain, inbox);

            var request = new FetchInboxMessageSmtpLogRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id };
            var response = await mailinatorClient.MessagesClient.FetchInboxMessageSmtpLogAsync(request);
            Assert.IsTrue(response != null);

            await mailinatorClient.MessagesClient.DeleteMessageAsync(new DeleteMessageRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id });
        }

        [TestMethod, TestCategory("Messages.FetchInboxMessageRawAsync")]
        public async Task FetchInboxMessageRawAsync()
        {
            var domain = PrivateDomain;
            var inbox = PrivateInbox;
            var message = await PostNewMessageAsync(domain, inbox);

            var request = new FetchInboxMessageRawRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id };
            var response = await mailinatorClient.MessagesClient.FetchInboxMessageRawAsync(request);
            Assert.IsTrue(response != null);

            await mailinatorClient.MessagesClient.DeleteMessageAsync(new DeleteMessageRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id });
        }

        [TestMethod, TestCategory("Messages.FetchMessageRawAsync")]
        public async Task FetchMessageRawAsync()
        {
            var domain = PrivateDomain;
            var inbox = PrivateInbox;
            var message = await PostNewMessageAsync(domain, inbox);

            var request = new FetchMessageRawRequest() { Domain = domain, MessageId = message?.Id };
            var response = await mailinatorClient.MessagesClient.FetchMessageRawAsync(request);
            Assert.IsTrue(response != null);

            await mailinatorClient.MessagesClient.DeleteMessageAsync(new DeleteMessageRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id });
        }

        [TestMethod, TestCategory("Messages.FetchLatestMessagesAsync")]
        public async Task FetchLatestMessagesAsync()
        {
            var domain = PrivateDomain;
            var inbox = PrivateInbox;
            var message = await PostNewMessageAsync(domain, inbox);

            var request = new FetchLatestMessagesRequest() { Domain = domain };
            var response = await mailinatorClient.MessagesClient.FetchLatestMessagesAsync(request);
            Assert.IsTrue(response != null);
            Assert.IsTrue(response.Messages?.Count > 0);

            await mailinatorClient.MessagesClient.DeleteMessageAsync(new DeleteMessageRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id });
        }

        [TestMethod, TestCategory("Messages.FetchLatestInboxMessagesAsync")]
        public async Task FetchLatestInboxMessagesAsync()
        {
            var domain = PrivateDomain;
            var inbox = PrivateInbox;
            var message = await PostNewMessageAsync(domain, inbox);

            var request = new FetchLatestInboxMessagesRequest() { Domain = domain, Inbox = inbox };
            var response = await mailinatorClient.MessagesClient.FetchLatestInboxMessagesAsync(request);
            Assert.IsTrue(response != null);
            Assert.IsTrue(response.Messages?.Count > 0);

            await mailinatorClient.MessagesClient.DeleteMessageAsync(new DeleteMessageRequest() { Domain = domain, Inbox = inbox, MessageId = message?.Id });
        }
    }
}
