using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using NUnit.Framework;
using WinSW;

namespace winswTests.Util
{
    /// <summary>
    /// Helpers for tests that feed output to a log appender and check the log files.
    /// </summary>
    internal static class LogTestHelper
    {
        internal static void WriteLine(Stream stream, string line)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(line + "\n");
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush();
        }

        internal static string ReadFile(string path)
        {
            if (!File.Exists(path))
            {
                return string.Empty;
            }

            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        internal static void WaitFor(Func<bool> condition, string message)
        {
            var stopwatch = Stopwatch.StartNew();
            while (!condition())
            {
                if (stopwatch.Elapsed > TimeSpan.FromSeconds(10))
                {
                    Assert.Fail(message);
                }

                Thread.Sleep(50);
            }
        }

        /// <summary>
        /// Starts the appender on a pipe for the standard output; the standard error is empty.
        /// </summary>
        internal static Pipe Start(LogHandler appender)
        {
            var pipe = new Pipe();
            appender.Log(pipe.Reader, new StreamReader(new MemoryStream()));
            return pipe;
        }

        internal sealed class Pipe : IDisposable
        {
            internal readonly AnonymousPipeServerStream Server = new(PipeDirection.Out);
            internal readonly StreamReader Reader;

            internal Pipe()
            {
                this.Reader = new StreamReader(new AnonymousPipeClientStream(PipeDirection.In, this.Server.ClientSafePipeHandle));
            }

            public void Dispose()
            {
                // Closing the write end ends the copy thread.
                this.Server.Dispose();
            }
        }

        internal sealed class TestEventLogger : IEventLogger
        {
            private readonly List<string> messages = new();

            internal int Count
            {
                get
                {
                    lock (this.messages)
                    {
                        return this.messages.Count;
                    }
                }
            }

            internal List<string> Messages
            {
                get
                {
                    lock (this.messages)
                    {
                        return new List<string>(this.messages);
                    }
                }
            }

            public void LogEvent(string message) => this.Add(message);

            public void LogEvent(string message, EventLogEntryType type) => this.Add(message);

            private void Add(string message)
            {
                lock (this.messages)
                {
                    this.messages.Add(message);
                }
            }
        }
    }
}
