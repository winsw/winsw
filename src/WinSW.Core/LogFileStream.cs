using System;
using System.IO;

namespace WinSW
{
    /// <summary>
    /// A log file that never throws. If the file cannot be opened or written, for example because another
    /// process holds it or the disk is full, the error is reported once and the output is dropped. The file
    /// is opened again after <see cref="RetryInterval"/>, so logging resumes once the problem is gone.
    /// An exception here would end the thread that reads the output of the process, which terminates WinSW
    /// and leaves the process running without a service (https://github.com/winsw/winsw/issues/838).
    /// </summary>
    internal sealed class LogFileStream : Stream
    {
        internal static TimeSpan RetryInterval = TimeSpan.FromSeconds(10);

        private readonly string path;
        private readonly IEventLogger eventLogger;

        // The mode is used for the first open only. Reopening after an error appends to keep what was written.
        private FileMode mode;
        private FileStream? file;
        private DateTime retryAt;
        private bool failing;

        internal LogFileStream(string path, FileMode mode, IEventLogger eventLogger)
        {
            this.path = path;
            this.mode = mode;
            this.eventLogger = eventLogger;
            this.TryOpen();
        }

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        /// <summary>
        /// Gets the length of the file, or 0 while it is not open.
        /// </summary>
        public override long Length
        {
            get
            {
                try
                {
                    return this.file?.Length ?? 0;
                }
                catch (Exception e)
                {
                    this.Fail("Failed to write log file ", e);
                    return 0;
                }
            }
        }

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (this.file is null && DateTime.UtcNow >= this.retryAt)
            {
                this.TryOpen();
            }

            if (this.file is null)
            {
                return;
            }

            try
            {
                this.file.Write(buffer, offset, count);
            }
            catch (Exception e)
            {
                this.Fail("Failed to write log file ", e);
            }
        }

        public override void Flush()
        {
            if (this.file is null)
            {
                return;
            }

            try
            {
                this.file.Flush();

                // Report the recovery only once the output reached the file: opening may work while writing still fails.
                if (this.failing)
                {
                    this.failing = false;
                    this.eventLogger.LogEvent("Writing log file " + this.path + " again");
                }
            }
            catch (Exception e)
            {
                this.Fail("Failed to write log file ", e);
            }
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.Close(this.file);
                this.file = null;
            }

            base.Dispose(disposing);
        }

        private void TryOpen()
        {
            try
            {
                this.file = new FileStream(this.path, this.mode);
                this.mode = FileMode.Append;
            }
            catch (Exception e)
            {
                this.Fail("Failed to open log file ", e);
            }
        }

        private void Fail(string message, Exception e)
        {
            var file = this.file;
            this.file = null;
            this.retryAt = DateTime.UtcNow + RetryInterval;
            this.Close(file);

            if (!this.failing)
            {
                this.failing = true;
                this.eventLogger.LogEvent(message + this.path + ": " + e.Message);
            }
        }

        private void Close(FileStream? file)
        {
            try
            {
                // Disposing flushes buffered output, which fails the same way when the disk is full.
                file?.Dispose();
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
