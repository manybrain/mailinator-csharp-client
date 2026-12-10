using System.Reflection;
using System.Runtime.Versioning;
using mailinator_csharp_client;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace mailinator_csharp_client_unit_tests
{
    /// <summary>
    /// The SDK ships a net471 build and a netstandard2.0 build. This project runs its tests on both
    /// .NET Framework and .NET, so check that each run loads the build it is meant to cover.
    /// </summary>
    [TestClass]
    public class SdkBuildSelectionTests
    {
        [TestMethod]
        public void TestsRunAgainstTheExpectedSdkBuild()
        {
#if NETFRAMEWORK
            const string expected = ".NETFramework,Version=v4.7.1";
#else
            const string expected = ".NETStandard,Version=v2.0";
#endif
            var attribute = typeof(MailinatorClient).Assembly.GetCustomAttribute<TargetFrameworkAttribute>();

            Assert.AreEqual(expected, attribute?.FrameworkName);
        }
    }
}
