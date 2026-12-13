using System;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using WinSW;
using winswTests.Util;
using static winswTests.Util.LogTestHelper;

namespace winswTests
{
    [TestFixture]
    public class SizeBasedRollingLogAppenderTests
    {
        /// <summary>
        /// The oldest rolled file is read-only and cannot be deleted, so the roll fails with UnauthorizedAccessException.
        /// The wrapper must keep logging instead of terminating (https://github.com/winsw/winsw/issues/482).
        /// </summary>
        [Test]
        public void RollFailsOnReadOnlyRolledFile()
        {
            string directory = FilesystemTestHelper.CreateTmpDirectory();
            string logFile = Path.Combine(directory, "test.out.log");
            string readOnlyFile = Path.Combine(directory, "test.2.out.log");
            File.WriteAllText(readOnlyFile, "old\n");
            File.SetAttributes(readOnlyFile, FileAttributes.ReadOnly);
            try
            {
                var eventLogger = new TestEventLogger();
                using var output = StartAppender(directory, sizeThreshold: 20, eventLogger);

                WriteLine(output.Server, "first line is long enough");
                WaitFor(() => eventLogger.Count > 0, "the failed roll was not logged");
                WriteLine(output.Server, "second");
                WaitFor(() => ReadFile(logFile).Contains("second"), "the line after the failed roll was not written");

                Assert.That(ReadFile(logFile), Is.EqualTo("first line is long enough\nsecond\n"));
                Assert.That(ReadFile(readOnlyFile), Is.EqualTo("old\n"));
                Assert.That(eventLogger.Messages, Has.Count.EqualTo(1));
                Assert.That(eventLogger.Messages[0], Does.StartWith("Failed to roll log: "));
            }
            finally
            {
                File.SetAttributes(readOnlyFile, FileAttributes.Normal);
            }
        }

        /// <summary>
        /// Another process reads the current file without FILE_SHARE_DELETE, so it cannot be moved.
        /// Its content must be kept instead of being truncated.
        /// </summary>
        [Test]
        public void RollFailsWhileCurrentFileIsOpen()
        {
            string directory = FilesystemTestHelper.CreateTmpDirectory();
            string logFile = Path.Combine(directory, "test.out.log");
            var eventLogger = new TestEventLogger();
            using var output = StartAppender(directory, sizeThreshold: 20, eventLogger);

            WriteLine(output.Server, "first");
            WaitFor(() => ReadFile(logFile).Contains("first"), "the first line was not written");

            using (new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                WriteLine(output.Server, "second line is long enough");
                WaitFor(() => eventLogger.Count > 0, "the failed roll was not logged");
                WriteLine(output.Server, "third");
                WaitFor(() => ReadFile(logFile).Contains("third"), "the line after the failed roll was not written");
            }

            Assert.That(ReadFile(logFile), Is.EqualTo("first\nsecond line is long enough\nthird\n"));
            Assert.That(File.Exists(Path.Combine(directory, "test.0.out.log")), Is.False);
            Assert.That(eventLogger.Messages, Has.Count.EqualTo(1));
            Assert.That(eventLogger.Messages[0], Does.StartWith("Failed to roll log: "));
        }

        /// <summary>
        /// The log file cannot be opened at all. The output must still be read, or else the process
        /// blocks once the pipe is full (https://github.com/winsw/winsw/issues/838).
        /// </summary>
        [Test]
        public void LogFileCannotBeOpened()
        {
            string directory = FilesystemTestHelper.CreateTmpDirectory();

            // A directory with the name of the log file makes opening the file fail.
            Directory.CreateDirectory(Path.Combine(directory, "test.out.log"));
            var eventLogger = new TestEventLogger();
            using var output = StartAppender(directory, sizeThreshold: 10 * 1024 * 1024, eventLogger);

            var write = Task.Run(() =>
            {
                for (int i = 0; i < 10000; i++)
                {
                    WriteLine(output.Server, "a line of output that nobody can store " + i);
                }
            });

            Assert.That(write.Wait(TimeSpan.FromSeconds(10)), Is.True, "the output was not read");
            Assert.That(eventLogger.Messages, Has.Count.EqualTo(1));
            Assert.That(eventLogger.Messages[0], Does.StartWith("Failed to open log file "));
        }

        private static Pipe StartAppender(string directory, int sizeThreshold, TestEventLogger eventLogger)
        {
            var appender = new SizeBasedRollingLogAppender(
                directory,
                "test",
                outFileDisabled: false,
                errFileDisabled: true,
                ".out.log",
                ".err.log",
                sizeThreshold,
                filesToKeep: 3)
            {
                EventLogger = eventLogger,
            };

            return LogTestHelper.Start(appender);
        }
    }
}
