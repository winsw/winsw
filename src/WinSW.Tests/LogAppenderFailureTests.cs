using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using WinSW;
using winswTests.Util;
using static winswTests.Util.LogTestHelper;

namespace winswTests
{
    /// <summary>
    /// Log files that cannot be opened, moved or zipped must not end the thread that reads the output of the process.
    /// </summary>
    [TestFixture]
    public class LogAppenderFailureTests
    {
        private TimeSpan retryInterval;

        [SetUp]
        public void SetUp()
        {
            this.retryInterval = LogFileStream.RetryInterval;
            LogFileStream.RetryInterval = TimeSpan.FromMilliseconds(200);
        }

        [TearDown]
        public void TearDown() => LogFileStream.RetryInterval = this.retryInterval;

        /// <summary>
        /// Another process holds the log file when the service starts (https://github.com/winsw/winsw/issues/838).
        /// The output must still be read, and written to the file once it is free again.
        /// </summary>
        [TestCase("append")]
        [TestCase("reset")]
        [TestCase("roll")]
        [TestCase("roll-by-time")]
        [TestCase("roll-by-size")]
        [TestCase("roll-by-size-time")]
        public void LogFileLockedAtStart(string mode)
        {
            string directory = FilesystemTestHelper.CreateTmpDirectory();
            string logFile = Path.Combine(directory, mode == "roll-by-time" ? "test_" + DateTime.Now.ToString("yyyyMMdd") + ".out.log" : "test.out.log");
            var eventLogger = new TestEventLogger();
            File.WriteAllText(logFile, "previous\n");
            Pipe output;

            using (new FileStream(logFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                output = Start(CreateAppender(mode, directory, eventLogger));
                var write = Task.Run(() =>
                {
                    for (int i = 0; i < 1000; i++)
                    {
                        WriteLine(output.Server, "a line of output while the file is locked " + i);
                    }
                });

                Assert.That(write.Wait(TimeSpan.FromSeconds(10)), Is.True, "the output was not read");
            }

            using (output)
            {
                Thread.Sleep(LogFileStream.RetryInterval + TimeSpan.FromMilliseconds(100));
                WriteLine(output.Server, "after the lock");
                WaitFor(() => ReadFile(logFile).Contains("after the lock"), "the log file was not opened again");
                WaitFor(() => eventLogger.Messages.Any(m => m.StartsWith("Writing log file ")), "the recovery was not logged");
            }

            // Lines still in the pipe when the lock was released may be written before this one.
            Assert.That(ReadFile(logFile), Does.EndWith("after the lock\n"));
            Assert.That(ReadFile(logFile), mode == "reset" ? Does.Not.Contain("previous") : Does.StartWith("previous\n"));
            var messages = eventLogger.Messages.Where(m => !m.StartsWith("Failed to move ")).ToList();
            Assert.That(messages, Has.Count.EqualTo(2));
            Assert.That(messages[0], Does.StartWith("Failed to open log file " + logFile + ": "));
            Assert.That(messages[1], Is.EqualTo("Writing log file " + logFile + " again"));
        }

        /// <summary>
        /// The size roll of roll-by-size-time moved the file while it was still open, so it always failed
        /// and was retried on every line (https://github.com/winsw/winsw/issues/894).
        /// </summary>
        [Test]
        public void SizeTimeRollsBySize()
        {
            string directory = FilesystemTestHelper.CreateTmpDirectory();
            string logFile = Path.Combine(directory, "test.out.log");
            var eventLogger = new TestEventLogger();
            using var output = Start(CreateSizeTimeAppender(directory, eventLogger, sizeThreshold: 20));

            WriteLine(output.Server, "first line is long enough");
            string rolledFile = Path.Combine(directory, "test." + DateTime.Now.ToString("yyyyMMdd") + ".#0001.out.log");
            WaitFor(() => File.Exists(rolledFile), "the log file was not rolled");
            WriteLine(output.Server, "second");
            WaitFor(() => ReadFile(logFile).Contains("second"), "the line after the roll was not written");

            Assert.That(ReadFile(rolledFile), Is.EqualTo("first line is long enough\n"));
            Assert.That(ReadFile(logFile), Is.EqualTo("second\n"));
            Assert.That(eventLogger.Messages, Is.Empty);
        }

        /// <summary>
        /// A failed size roll is reported once and retried after another SizeThreshold bytes, not on every line.
        /// </summary>
        [Test]
        public void SizeTimeRollFails()
        {
            string directory = FilesystemTestHelper.CreateTmpDirectory();
            string logFile = Path.Combine(directory, "test.out.log");
            var eventLogger = new TestEventLogger();
            using var output = Start(CreateSizeTimeAppender(directory, eventLogger, sizeThreshold: 20));

            WriteLine(output.Server, "first");
            WaitFor(() => ReadFile(logFile).Contains("first"), "the first line was not written");

            // Without FILE_SHARE_DELETE the file cannot be moved.
            using (new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                WriteLine(output.Server, "second line is long enough");
                WaitFor(() => eventLogger.Count > 0, "the failed roll was not logged");
                WriteLine(output.Server, "third");
                WriteLine(output.Server, "fourth");
                WaitFor(() => ReadFile(logFile).Contains("fourth"), "the lines after the failed roll were not written");
            }

            Assert.That(ReadFile(logFile), Is.EqualTo("first\nsecond line is long enough\nthird\nfourth\n"));
            Assert.That(eventLogger.Messages, Has.Count.EqualTo(1));
            Assert.That(eventLogger.Messages[0], Does.StartWith("Failed to roll size time log: "));
        }

        /// <summary>
        /// A roll-by-time pattern without a date or time used to end the logging thread after the process had started.
        /// </summary>
        [Test]
        public void TimeBasedPatternWithoutDate()
        {
            string directory = FilesystemTestHelper.CreateTmpDirectory();
            var e = Assert.Throws<InvalidDataException>(() => new TimeBasedRollingLogAppender(directory, "test", false, false, ".out.log", ".err.log", "abc", 1));
            Assert.That(e.Message, Does.Contain("'abc'"));
        }

        /// <summary>
        /// The roll mode cannot replace a read-only .old file. That must not stop the service from starting.
        /// </summary>
        [Test]
        public void RollWithReadOnlyOldFile()
        {
            string directory = FilesystemTestHelper.CreateTmpDirectory();
            string logFile = Path.Combine(directory, "test.out.log");
            string oldFile = logFile + ".old";
            File.WriteAllText(logFile, "previous\n");
            File.WriteAllText(oldFile, "older\n");
            File.SetAttributes(oldFile, FileAttributes.ReadOnly);
            try
            {
                var eventLogger = new TestEventLogger();
                using (var output = Start(CreateAppender("roll", directory, eventLogger)))
                {
                    WriteLine(output.Server, "new");
                    WaitFor(() => ReadFile(logFile).Contains("new"), "the output was not written");
                }

                Assert.That(ReadFile(logFile), Is.EqualTo("previous\nnew\n"));
                Assert.That(ReadFile(oldFile), Is.EqualTo("older\n"));
                Assert.That(eventLogger.Messages, Has.Count.EqualTo(1));
                Assert.That(eventLogger.Messages[0], Does.StartWith("Failed to move "));
            }
            finally
            {
                File.SetAttributes(oldFile, FileAttributes.Normal);
            }
        }

        /// <summary>
        /// zipOlderThanNumDays zipped and deleted every file with the same extension in the log directory,
        /// including the logs of other services.
        /// </summary>
        [Test]
        public void ZipOnlyOwnRolledFiles()
        {
            var now = DateTime.Now;
            var rollAt = now.AddSeconds(3);
            if (rollAt.Date != now.Date)
            {
                Assert.Ignore("Too close to midnight");
            }

            string directory = FilesystemTestHelper.CreateTmpDirectory();
            var old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            string ownFile = Path.Combine(directory, "test.20200101.#0001.out.log");
            string otherFile = Path.Combine(directory, "other.out.log");
            string otherRolledFile = Path.Combine(directory, "other.20200101.#0001.out.log");
            foreach (string path in new[] { ownFile, otherFile, otherRolledFile })
            {
                File.WriteAllText(path, "old\n");
                File.SetLastWriteTimeUtc(path, old);
                File.SetLastAccessTimeUtc(path, old);
            }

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
                zipolderthannumdays: 1,
                "yyyyMM")
            {
                EventLogger = eventLogger,
            };

            using (var output = Start(appender))
            {
                WriteLine(output.Server, "line");
                WaitFor(() => !File.Exists(ownFile), "the rolled file of this service was not zipped");
            }

            Assert.That(File.Exists(Path.Combine(directory, "test.202001.zip")), Is.True);
            Assert.That(ReadFile(otherFile), Is.EqualTo("old\n"));
            Assert.That(ReadFile(otherRolledFile), Is.EqualTo("old\n"));
            Assert.That(File.Exists(Path.Combine(directory, "other.202001.zip")), Is.False);
            Assert.That(eventLogger.Messages, Is.Empty);
        }

        private static LogHandler CreateAppender(string mode, string directory, TestEventLogger eventLogger)
        {
            LogHandler appender = mode switch
            {
                "append" => new DefaultLogAppender(directory, "test", false, true, ".out.log", ".err.log"),
                "reset" => new ResetLogAppender(directory, "test", false, true, ".out.log", ".err.log"),
                "roll" => new RollingLogAppender(directory, "test", false, true, ".out.log", ".err.log"),
                "roll-by-time" => new TimeBasedRollingLogAppender(directory, "test", false, true, ".out.log", ".err.log", "yyyyMMdd", 1),
                "roll-by-size" => new SizeBasedRollingLogAppender(directory, "test", false, true, ".out.log", ".err.log", 10 * 1024 * 1024, 3),
                "roll-by-size-time" => CreateSizeTimeAppender(directory, eventLogger, 10 * 1024 * 1024),
                _ => throw new ArgumentException(mode),
            };
            appender.EventLogger = eventLogger;
            return appender;
        }

        private static RollingSizeTimeLogAppender CreateSizeTimeAppender(string directory, TestEventLogger eventLogger, int sizeThreshold)
        {
            return new RollingSizeTimeLogAppender(directory, "test", false, true, ".out.log", ".err.log", sizeThreshold, "yyyyMMdd", null, null, "yyyyMM")
            {
                EventLogger = eventLogger,
            };
        }
    }
}
