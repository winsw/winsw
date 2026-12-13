using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using NUnit.Framework;
using WinSW;
using winswTests.Util;
using static winswTests.Util.LogTestHelper;

namespace winswTests
{
    [TestFixture]
    public class RollingSizeTimeLogAppenderTests
    {
        /// <summary>
        /// The roll timer replaces the log file while the copy thread is blocked waiting for output.
        /// The next line must go to the new file instead of the disposed one (https://github.com/winsw/winsw/issues/1016).
        /// </summary>
        [Test]
        public void AutoRollAtTimeWhileWaitingForOutput()
        {
            var now = DateTime.Now;
            var rollAt = now.AddSeconds(3);
            if (rollAt.Date != now.Date)
            {
                Assert.Ignore("Too close to midnight");
            }

            string directory = FilesystemTestHelper.CreateTmpDirectory();
            var eventLogger = new TestEventLogger();
            var appender = new RollingSizeTimeLogAppender(
                directory,
                "test",
                outFileDisabled: false,
                errFileDisabled: true,
                ".out.log",
                ".err.log",
                sizeThreshold: 10 * 1024 * 1024,
                "yyyyMMdd",
                new TimeSpan(rollAt.Hour, rollAt.Minute, rollAt.Second),
                zipolderthannumdays: null,
                "yyyyMM")
            {
                EventLogger = eventLogger,
            };

            using var output = new AnonymousPipeServerStream(PipeDirection.Out);
            using var outputReader = new StreamReader(new AnonymousPipeClientStream(PipeDirection.In, output.ClientSafePipeHandle));
            using var errorReader = new StreamReader(new MemoryStream());
            appender.Log(outputReader, errorReader);

            WriteLine(output, "before the roll");
            string logFile = Path.Combine(directory, "test.out.log");
            WaitFor(() => ReadFile(logFile).Contains("before the roll"), "the first line was not written");

            // The copy thread is now blocked in Read. Wait until the timer has rolled the file.
            string rolledFile = null;
            WaitFor(
                () => (rolledFile = Directory.GetFiles(directory, "test.*.#0001.out.log").FirstOrDefault()) != null,
                "the log file was not rolled");

            WriteLine(output, "after the roll");
            WaitFor(() => ReadFile(logFile).Contains("after the roll"), "the line after the roll was not written");

            Assert.That(ReadFile(rolledFile), Is.EqualTo("before the roll\n"));
            Assert.That(ReadFile(logFile), Is.EqualTo("after the roll\n"));
            Assert.That(eventLogger.Messages, Is.Empty);

            output.Dispose();
        }
    }
}
