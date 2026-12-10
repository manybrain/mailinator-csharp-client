using mailinator_csharp_client.Models.Stats.Responses;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Threading;

namespace mailinator_csharp_client_tests
{
    /// <summary>
    /// Runs the net471 build on .NET Framework against the live API: a UI thread or classic ASP.NET
    /// request that blocks on an SDK call with .Result must not hang. Read-only.
    /// </summary>
    [TestClass]
    public class SynchronizationContextEndpointTests : TestBase
    {
        private static readonly TimeSpan HangTimeout = TimeSpan.FromSeconds(30);

        [TestMethod, TestCategory("SynchronizationContext.BlockingCallDoesNotHang")]
        public void BlockingOnSdkCallFromThreadWithSynchronizationContextDoesNotHang()
        {
            var context = new BlockedThreadSynchronizationContext();
            GetTeamInfoResponse response = null;
            Exception failure = null;

            var thread = new Thread(() =>
            {
                SynchronizationContext.SetSynchronizationContext(context);
                try
                {
                    response = mailinatorClient.StatsClient.GetTeamInfoAsync().Result;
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
            Assert.IsNull(failure, failure?.GetType().Name);
            Assert.IsNotNull(response);
        }

        /// <summary>Stands in for a UI or ASP.NET context whose only thread is blocked: posted work never runs.</summary>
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
