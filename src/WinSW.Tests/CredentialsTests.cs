using System;
using System.Runtime.InteropServices;
using WinSW.Native;
using Xunit;

namespace WinSW.Tests
{
    public sealed class CredentialsTests
    {
        [Fact]
        public void Load_ReturnsSavedCredentials()
        {
            string targetName = $"WinSW:{Guid.NewGuid()}";
            Credentials.Save(targetName, "user", "password");
            try
            {
                Assert.True(Credentials.Load(targetName, out var userName, out var password));
                Assert.Equal("user", userName);
                Assert.Equal("password", password);
            }
            finally
            {
                _ = CredDeleteW(targetName, CredentialApis.CRED_TYPE_GENERIC, 0);
            }
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern bool CredDeleteW(string targetName, uint type, uint flags);
    }
}
