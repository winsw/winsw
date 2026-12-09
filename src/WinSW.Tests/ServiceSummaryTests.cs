using System;
using System.Collections.Generic;
using WinSW.Extensions;
using Xunit;

namespace WinSW.Tests
{
    public class ServiceSummaryTests
    {
        private const string Password = "secret-password-value";
        private const string Arguments = "--secret-argument-value";
        private const string EnvValue = "secret-env-value";
        private const string DownloadSecret = "secret-download-password";

        [Fact]
        public void Format_IncludesSafeFieldsAndOmitsSecrets()
        {
            var config = XmlServiceConfig.FromXml(
$@"<service>
  <id>winsw-summary-test</id>
  <name>Summary, ""Test""</name>
  <executable>C:\agent\agent.exe</executable>
  <arguments>{Arguments}</arguments>
  <startarguments>--secret-start-argument</startarguments>
  <stoparguments>--secret-stop-argument</stoparguments>
  <stopexecutable>C:\agent\stop.exe</stopexecutable>
  <workingdirectory>C:\agent\work, dir</workingdirectory>
  <priority>High</priority>
  <startmode>automatic</startmode>
  <delayedAutoStart>true</delayedAutoStart>
  <stoptimeout>20 sec</stoptimeout>
  <logpath>C:\agent\logs</logpath>
  <logname>agent</logname>
  <log mode=""append"" />
  <resetfailure>30 sec</resetfailure>
  <onfailure action=""restart"" delay=""10 sec"" />
  <serviceaccount>
    <username>DOMAIN\svc</username>
    <password>{Password}</password>
  </serviceaccount>
  <env name=""WINSW_DUMP_TEST_SECRET"" value=""{EnvValue}"" />
  <download from=""https://user:{DownloadSecret}@example.invalid/payload"" to=""C:\agent\payload"" />
</service>");

            try
            {
                var extension = new SampleExtension();
                string markdown = ServiceSummary.Format(config, "test-version", "Active (running)", "markdown", new[] { extension });
                string csv = ServiceSummary.Format(config, "test-version", "Active (running)", "csv", new[] { extension });

                Assert.Contains("- **Version**: test-version" + Environment.NewLine, markdown);
                Assert.Contains("- **Name**: winsw-summary-test" + Environment.NewLine, markdown);
                Assert.Contains("- **Status**: Active (running)" + Environment.NewLine, markdown);
                Assert.Contains("- **Domain**: DOMAIN" + Environment.NewLine, markdown);
                Assert.Contains("- **Username**: svc" + Environment.NewLine, markdown);
                Assert.Contains("- **Start mode**: Automatic (delayed)" + Environment.NewLine, markdown);
                Assert.Contains("- **Priority**: High" + Environment.NewLine, markdown);
                Assert.Contains("- **Reset failure after**: 00:00:30" + Environment.NewLine, markdown);
                Assert.Contains("- **Actions**: restart after 00:00:10" + Environment.NewLine, markdown);
                Assert.Contains("- **Executable**: C:\\agent\\agent.exe" + Environment.NewLine, markdown);
                Assert.Contains("- **Stop timeout**: 00:00:20" + Environment.NewLine, markdown);
                Assert.Contains("- **Stop executable**: C:\\agent\\stop.exe" + Environment.NewLine, markdown);
                Assert.Contains("- **Mode**: append" + Environment.NewLine, markdown);
                Assert.Contains("- **Custom**: sample-value" + Environment.NewLine, markdown);
                Assert.Contains("\"Summary, \"\"Test\"\"\"", csv);
                Assert.Contains("\"C:\\agent\\work, dir\"", csv);
                Assert.DoesNotContain(Password, markdown);
                Assert.DoesNotContain(Arguments, markdown);
                Assert.DoesNotContain("--secret-start-argument", markdown);
                Assert.DoesNotContain("--secret-stop-argument", markdown);
                Assert.DoesNotContain(EnvValue, markdown);
                Assert.DoesNotContain(DownloadSecret, markdown);
                Assert.DoesNotContain("should-not-leak", markdown);
                Assert.DoesNotContain(Password, csv);
                Assert.DoesNotContain(Arguments, csv);
            }
            finally
            {
                Environment.SetEnvironmentVariable("WINSW_DUMP_TEST_SECRET", null);
            }
        }

        [Theory]
        [InlineData(null, "NT AUTHORITY", "SYSTEM")]
        [InlineData("svc@example.com", "example.com", "svc")]
        public void Format_SplitsAccount(string username, string domain, string user)
        {
            string account = username is null
                ? string.Empty
                : "<serviceaccount><username>" + username + "</username></serviceaccount>";
            var config = XmlServiceConfig.FromXml("<service><id>svc</id><executable>cmd.exe</executable>" + account + "</service>");

            string csv = ServiceSummary.Format(config, "1", "NonExistent", "csv");

            Assert.Contains("Service,Domain," + domain + Environment.NewLine, csv);
            Assert.Contains("Service,Username," + user + Environment.NewLine, csv);
        }

        private sealed class SampleExtension : AbstractWinSWExtension
        {
            public override string DisplayName => "Sample";

            public override IEnumerable<KeyValuePair<string, string>> ContributeSummary()
            {
                yield return new KeyValuePair<string, string>("Custom", "sample-value");
                yield return new KeyValuePair<string, string>("password", "should-not-leak");
            }
        }
    }
}
