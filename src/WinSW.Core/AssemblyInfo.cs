#if NET
using System.Reflection;
#endif
using System.Runtime.CompilerServices;

#if NET
[assembly: AssemblyMetadata("IsTrimmable", "True")]
#endif
[assembly: InternalsVisibleTo("WinSW")]
[assembly: InternalsVisibleTo("WinSW.Tests")]
