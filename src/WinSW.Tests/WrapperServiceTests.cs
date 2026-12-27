using System.IO;
using NUnit.Framework;
using WinSW;
using winswTests.Util;

namespace winswTests
{
    [TestFixture]
    public class WrapperServiceTests
    {
        /// <summary>
        /// The test and testwait commands start and stop the service without the service control manager.
        /// </summary>
        [Test]
        public void ShouldRunStopExecutableOutsideOfServiceControlManager()
        {
            string directory = FilesystemTestHelper.CreateTmpDirectory();

            // The process runs until stop.txt exists, and takes another second to write stopped.txt and exit.
            string xml =
$@"<service>
  <id>winsw-stop-test</id>
  <name>WinSW stop test</name>
  <description>This service waits for its stop command.</description>
  <executable>cmd.exe</executable>
  <startarguments>/c for /l %i in (1,1,30) do @if exist stop.txt (ping -n 2 127.0.0.1 &gt;nul &amp; echo done&gt;stopped.txt &amp; exit) else (ping -n 2 127.0.0.1 &gt;nul)</startarguments>
  <stopexecutable>cmd.exe</stopexecutable>
  <stoparguments>/c echo stop&gt;stop.txt</stoparguments>
  <sleeptime>100 ms</sleeptime>
  <workingdirectory>{directory}</workingdirectory>
  <log mode=""none"" />
</service>";

            using var service = new WrapperService(XmlServiceConfig.FromXML(xml));
            service.RaiseOnStart(new string[0]);
            service.RaiseOnStop();

            Assert.That(Path.Combine(directory, "stop.txt"), Does.Exist);
            Assert.That(Path.Combine(directory, "stopped.txt"), Does.Exist);
        }
    }
}
