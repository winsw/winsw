using System.Collections.Generic;
using System.Xml;

namespace WinSW.Extensions
{
    public abstract class AbstractWinSWExtension : IWinSWExtension
    {
        public abstract string DisplayName { get; }

#pragma warning disable CS8618 // Non-nullable field is uninitialized. Consider declaring as nullable.
        public WinSWExtensionDescriptor Descriptor { get; set; }
#pragma warning restore CS8618 // Non-nullable field is uninitialized. Consider declaring as nullable.

        public virtual void Configure(XmlServiceConfig config, XmlNode node)
        {
            // Do nothing
        }

        public virtual void OnWrapperStarted()
        {
            // Do nothing
        }

        public virtual void BeforeWrapperStopped()
        {
            // Do nothing
        }

        public virtual void OnProcessStarted(System.Diagnostics.Process process)
        {
            // Do nothing
        }

        public virtual void OnProcessTerminated(System.Diagnostics.Process process)
        {
            // Do nothing
        }

        /// <summary>
        /// Returns non-secret fields for <c>winsw dev dump</c>. Do not return passwords, arguments, or environment values.
        /// </summary>
        public virtual IEnumerable<KeyValuePair<string, string>> ContributeSummary()
        {
            return new KeyValuePair<string, string>[0];
        }
    }
}
