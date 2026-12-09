using System;
using System.Collections.Generic;
using System.Globalization;
using System.ServiceProcess;
using System.Text;
using WinSW.Extensions;
using WinSW.Native;

namespace WinSW
{
    /// <summary>
    /// Builds the service summary printed by <c>winsw dev dump</c>.
    /// Passwords, arguments, environment values, and other secrets are not read.
    /// </summary>
    public static class ServiceSummary
    {
        public static string Format(
            XmlServiceConfig config,
            string version,
            string status,
            string format,
            IEnumerable<IWinSWExtension>? extensions = null)
        {
            if (string.IsNullOrWhiteSpace(format))
            {
                throw new ArgumentException("Format is missing. Use markdown or csv.", nameof(format));
            }

            bool csv = string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase);
            if (!csv && !string.Equals(format, "markdown", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Format '" + format + "' is not supported. Use markdown or csv.", nameof(format));
            }

            var rows = new List<Row>();
            Add(rows, "WinSW", "Version", version);
            Add(rows, "Service", "Name", config.Name);
            Add(rows, "Service", "Display name", config.DisplayName);
            Add(rows, "Service", "Status", status);
            AddAccount(rows, config.ServiceAccountUserName);
            Add(rows, "Service", "Start mode", FormatStartMode(config));
            Add(rows, "Service", "Priority", config.Priority.ToString());
            Add(rows, "Failover", "Reset failure after", Format(config.ResetFailureAfter));
            Add(rows, "Failover", "Actions", FormatActions(config.FailureActions));
            Add(rows, "Process", "Executable", config.Executable);
            Add(rows, "Process", "Working directory", config.WorkingDirectory);
            Add(rows, "Process", "Stop timeout", Format(config.StopTimeout));
            Add(rows, "Process", "Stop executable", config.StopExecutable);
            Add(rows, "Logging", "Mode", config.LogMode);
            Add(rows, "Logging", "Directory", config.LogDirectory);
            Add(rows, "Logging", "Name", config.LogName);
            Add(rows, "Logging", "Stdout disabled", Format(config.OutFileDisabled));
            Add(rows, "Logging", "Stderr disabled", Format(config.ErrFileDisabled));
            Add(rows, "Logging", "Stdout pattern", config.OutFilePattern);
            Add(rows, "Logging", "Stderr pattern", config.ErrFilePattern);
            AddExtensions(rows, extensions);
            return csv ? ToCsv(rows) : ToMarkdown(rows);
        }

        private static void AddAccount(List<Row> rows, string? username)
        {
            if (username is null || username.Length == 0)
            {
                // CreateService treats a missing account as LocalSystem.
                Add(rows, "Service", "Domain", "NT AUTHORITY");
                Add(rows, "Service", "Username", "SYSTEM");
                return;
            }

            int slash = username.IndexOf('\\');
            if (slash >= 0)
            {
                Add(rows, "Service", "Domain", username.Substring(0, slash));
                Add(rows, "Service", "Username", username.Substring(slash + 1));
                return;
            }

            int at = username.LastIndexOf('@');
            if (at > 0)
            {
                Add(rows, "Service", "Username", username.Substring(0, at));
                Add(rows, "Service", "Domain", username.Substring(at + 1));
                return;
            }

            Add(rows, "Service", "Domain", string.Empty);
            Add(rows, "Service", "Username", username);
        }

        private static void AddExtensions(List<Row> rows, IEnumerable<IWinSWExtension>? extensions)
        {
            if (extensions is null)
            {
                return;
            }

            foreach (var extension in extensions)
            {
                if (!(extension is AbstractWinSWExtension contributor))
                {
                    continue;
                }

                var contributed = contributor.ContributeSummary();
                if (contributed is null)
                {
                    continue;
                }

                foreach (var pair in contributed)
                {
                    if (pair.Key is null || IsSensitive(pair.Key))
                    {
                        continue;
                    }

                    Add(rows, "Extension: " + extension.DisplayName, pair.Key, pair.Value);
                }
            }
        }

        private static string FormatStartMode(XmlServiceConfig config)
        {
            string startMode = config.StartMode.ToString();
            if (config.StartMode == ServiceStartMode.Automatic && config.DelayedAutoStart)
            {
                startMode += " (delayed)";
            }

            return startMode;
        }

        private static string FormatActions(SC_ACTION[] actions)
        {
            if (actions.Length == 0)
            {
                return "none";
            }

            var parts = new string[actions.Length];
            for (int i = 0; i < actions.Length; i++)
            {
                string name = actions[i].Type.ToString();
                const string Prefix = "SC_ACTION_";
                if (name.StartsWith(Prefix, StringComparison.Ordinal))
                {
                    name = name.Substring(Prefix.Length).ToLowerInvariant();
                }

                parts[i] = name + " after " + Format(TimeSpan.FromMilliseconds(actions[i].Delay));
            }

            return string.Join("; ", parts);
        }

        private static string Format(TimeSpan value) => value.ToString("c", CultureInfo.InvariantCulture);

        private static string Format(bool value) => value ? "true" : "false";

        private static bool IsSensitive(string key)
        {
            return key.IndexOf("password", StringComparison.OrdinalIgnoreCase) >= 0
                || key.IndexOf("passwd", StringComparison.OrdinalIgnoreCase) >= 0
                || key.IndexOf("argument", StringComparison.OrdinalIgnoreCase) >= 0
                || key.IndexOf("environment", StringComparison.OrdinalIgnoreCase) >= 0
                || key.IndexOf("secret", StringComparison.OrdinalIgnoreCase) >= 0
                || key.IndexOf("token", StringComparison.OrdinalIgnoreCase) >= 0
                || key.IndexOf("credential", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void Add(List<Row> rows, string section, string key, string? value)
        {
            rows.Add(new Row(section, key, value ?? string.Empty));
        }

        private static string ToMarkdown(List<Row> rows)
        {
            var builder = new StringBuilder();
            builder.Append("# WinSW service summary");
            builder.Append(Environment.NewLine);

            string? section = null;
            for (int i = 0; i < rows.Count; i++)
            {
                if (!string.Equals(section, rows[i].Section, StringComparison.Ordinal))
                {
                    section = rows[i].Section;
                    builder.Append(Environment.NewLine);
                    builder.Append("## ");
                    builder.Append(section);
                    builder.Append(Environment.NewLine);
                }

                builder.Append(Environment.NewLine);
                builder.Append("- **");
                builder.Append(rows[i].Key);
                builder.Append("**: ");
                builder.Append(rows[i].Value.Replace("\r", " ").Replace("\n", " "));
                builder.Append(Environment.NewLine);
            }

            return builder.ToString();
        }

        private static string ToCsv(List<Row> rows)
        {
            var builder = new StringBuilder();
            builder.Append("Section,Key,Value");
            builder.Append(Environment.NewLine);
            for (int i = 0; i < rows.Count; i++)
            {
                builder.Append(Csv(rows[i].Section));
                builder.Append(',');
                builder.Append(Csv(rows[i].Key));
                builder.Append(',');
                builder.Append(Csv(rows[i].Value));
                builder.Append(Environment.NewLine);
            }

            return builder.ToString();
        }

        private static string Csv(string value)
        {
            if (value.IndexOf(',') < 0 && value.IndexOf('"') < 0 && value.IndexOf('\r') < 0 && value.IndexOf('\n') < 0)
            {
                return value;
            }

            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private readonly struct Row
        {
            public Row(string section, string key, string value)
            {
                this.Section = section;
                this.Key = key;
                this.Value = value;
            }

            public string Section { get; }

            public string Key { get; }

            public string Value { get; }
        }
    }
}
