using System;
using System.Diagnostics;
using System.IO;
using System.ServiceProcess;
using NUnit.Framework;
using WinSW;
using WinSW.Configuration;

namespace winswTests
{
    class ServiceDescriptorYamlTest
    {
        private IServiceConfig _extendedServiceDescriptor;

        private const string ExpectedWorkingDirectory = @"Z:\Path\SubPath";
        private const string ExpectedLogDirectory = @"c:\logs";
        private const string Username = "User";
        private const string Password = "Password";
        private const string Domain = "Domain";
        private const string AllowServiceAccountLogonRight = "true";


        [SetUp]
        public void SetUp()
        {
            string yaml = $@"
id: service.exe
name: Service
description: The Service.
executable: node.exe
arguments: My Arguments
log:
    mode: roll
    logPath: {ExpectedLogDirectory}
serviceAccount:
    domain: {Domain}
    user: {Username}
    password: {Password}
    allowServiceLogon: {AllowServiceAccountLogonRight}
workingDirectory: {ExpectedWorkingDirectory}";

            this._extendedServiceDescriptor = YamlServiceConfig.FromYaml(yaml);
        }

        [Test]
        public void DefaultStartMode()
        {
            Assert.That(this._extendedServiceDescriptor.StartMode, Is.EqualTo(ServiceStartMode.Automatic));
        }

        [Test]
        public void IncorrectStartMode()
        {
            string yaml = $@"
id: service.exe
name: Service
description: The Service.
executable: node.exe
arguments: My Arguments
startMode: roll";

            this._extendedServiceDescriptor = YamlServiceConfig.FromYaml(yaml);
            Assert.That(() => this._extendedServiceDescriptor.StartMode, Throws.ArgumentException);
        }

        [Test]
        public void ChangedStartMode()
        {
            string yaml = $@"
id: service.exe
name: Service
description: The Service.
executable: node.exe
arguments: My Arguments
startMode: manual";

            this._extendedServiceDescriptor = YamlServiceConfig.FromYaml(yaml);
            Assert.That(this._extendedServiceDescriptor.StartMode, Is.EqualTo(ServiceStartMode.Manual));
        }

        [Test]
        public void VerifyWorkingDirectory()
        {
            Assert.That(this._extendedServiceDescriptor.WorkingDirectory, Is.EqualTo(ExpectedWorkingDirectory));
        }

        [Test]
        public void VerifyLogPath()
        {
            Assert.That(this._extendedServiceDescriptor.Log.Directory, Is.EqualTo(ExpectedLogDirectory));
            Assert.That(this._extendedServiceDescriptor.LogDirectory, Is.EqualTo(ExpectedLogDirectory));
        }

        [Test]
        public void VerifyServiceLogonRight()
        {
            Assert.That(_extendedServiceDescriptor.ServiceAccount.AllowServiceLogonRight, Is.True);
        }

        [Test]
        public void VerifyUsername()
        {
            Assert.That(_extendedServiceDescriptor.ServiceAccount.FullUser, Is.EqualTo(Domain + "\\" + Username));
        }

        [Test]
        public void VerifyPassword()
        {
            Assert.That(_extendedServiceDescriptor.ServiceAccount.Password, Is.EqualTo(Password));
        }

        [Test]
        public void Priority()
        {
            var sd = YamlServiceConfig.FromYaml(@"
id: service.exe
name: Service
description: The Service.
executable: node.exe
priority: normal");
            Assert.That(sd.Priority, Is.EqualTo(ProcessPriorityClass.Normal));

            sd = YamlServiceConfig.FromYaml(@"
id: service.exe
name: Service
description: The Service.
executable: node.exe
priority: idle");
            Assert.That(sd.Priority, Is.EqualTo(ProcessPriorityClass.Idle));

            sd = YamlServiceConfig.FromYaml(@"
id: service.exe
name: Service
description: The Service.
executable: node.exe");
            Assert.That(sd.Priority, Is.EqualTo(ProcessPriorityClass.Normal));
        }

        [Test]
        public void StopParentProcessFirstIsTrueByDefault()
        {
            Assert.That(this._extendedServiceDescriptor.StopParentProcessFirst, Is.True);
        }

        [Test]
        public void CanParseStopParentProcessFirst()
        {
            const string yaml = @"
id: service.exe
name: Service
description: The Service.
executable: node.exe
stopParentProcessFirst: false";
            var serviceDescriptor = YamlServiceConfig.FromYaml(yaml);

            Assert.That(serviceDescriptor.StopParentProcessFirst, Is.False);
        }

        [Test]
        public void CanParseStopTimeout()
        {
            const string yaml = @"id: service.exe
name: Service
description: The Service.
executable: node.exe
stopTimeout: 60sec";

            var serviceDescriptor = YamlServiceConfig.FromYaml(yaml);

            Assert.That(serviceDescriptor.StopTimeout, Is.EqualTo(TimeSpan.FromSeconds(60)));
        }

        [Test]
        public void CanParseStopTimeoutFromMinutes()
        {
            const string yaml = @"
id: service.exe
name: Service
description: The Service.
executable: node.exe
stopTimeout: 10min";

            var serviceDescriptor = YamlServiceConfig.FromYaml(yaml);

            Assert.That(serviceDescriptor.StopTimeout, Is.EqualTo(TimeSpan.FromMinutes(10)));
        }

        [Test]
        public void CanParseLogname()
        {
            const string yaml = @"
id: service.exe
name: Service
description: The Service.
executable: node.exe
log:
    name: MyTestApp";

            var serviceDescriptor = YamlServiceConfig.FromYaml(yaml);

            Assert.That(serviceDescriptor.Log.Name, Is.EqualTo("MyTestApp"));
        }

        [Test]
        public void CanParseOutfileDisabled()
        {
            const string yaml = @"
id: service.exe
name: Service
description: The Service.
executable: node.exe
log:
    outFileDisabled: true";

            var serviceDescriptor = YamlServiceConfig.FromYaml(yaml);

            Assert.That(serviceDescriptor.Log.OutFileDisabled, Is.True);
        }

        [Test]
        public void CanParseErrfileDisabled()
        {
            const string yaml = @"
id: service.exe
name: Service
description: The Service.
executable: node.exe
log:
    errFileDisabled: true";

            var serviceDescriptor = YamlServiceConfig.FromYaml(yaml);

            Assert.That(serviceDescriptor.Log.ErrFileDisabled, Is.True);
        }

        [Test]
        public void CanParseOutfilePattern()
        {
            const string yaml = @"
id: service.exe
name: Service
description: The Service.
executable: node.exe
log:
    outFilePattern: .out.test.log";

            var serviceDescriptor = YamlServiceConfig.FromYaml(yaml);

            Assert.That(serviceDescriptor.Log.OutFilePattern, Is.EqualTo(".out.test.log"));
        }

        [Test]
        public void CanParseErrfilePattern()
        {
            const string yaml = @"
id: service.exe
name: Service
description: The Service.
executable: node.exe
log:
    errFilePattern: .err.test.log";

            var serviceDescriptor = YamlServiceConfig.FromYaml(yaml);

            Assert.That(serviceDescriptor.Log.ErrFilePattern, Is.EqualTo(".err.test.log"));
        }

        [Test]
        public void LogModeRollBySize()
        {
            const string yaml = @"
id: service.exe
name: Service
description: The Service.
executable: node.exe
log:
    logPath: 'c:\\'
    mode: roll-by-size
    sizeThreshold: 112
    keepFiles: 113";

            var serviceDescriptor = YamlServiceConfig.FromYaml(yaml);

            serviceDescriptor.BaseName = "service";

            var logHandler = serviceDescriptor.Log.CreateLogHandler() as SizeBasedRollingLogAppender;
            Assert.That(logHandler, Is.Not.Null);
            Assert.That(logHandler.SizeThreshold, Is.EqualTo(112 * 1024));
            Assert.That(logHandler.FilesToKeep, Is.EqualTo(113));
        }

        [TestCase("roll-by-size")]
        [TestCase("roll-by-size-time")]
        public void DefaultSizeThreshold(string mode)
        {
            string yaml = $@"
id: service.exe
name: Service
description: The Service.
executable: node.exe
log:
    mode: {mode}
    pattern: yyyy-MM-dd";

            var serviceDescriptor = YamlServiceConfig.FromYaml(yaml);

            serviceDescriptor.BaseName = "service";

            var logHandler = serviceDescriptor.Log.CreateLogHandler();
            int sizeThreshold = logHandler is SizeBasedRollingLogAppender sizeBased
                ? sizeBased.SizeThreshold
                : ((RollingSizeTimeLogAppender)logHandler).SizeThreshold;
            Assert.That(sizeThreshold, Is.EqualTo(10 * 1024 * 1024));
        }

        [Test]
        public void LogModeRollByTime()
        {
            const string yaml = @"
id: service.exe
name: Service
description: The Service.
executable: node.exe
log:
    logPath: c:\\
    mode: roll-by-time
    period: 7
    pattern: log pattern";

            var serviceDescriptor = YamlServiceConfig.FromYaml(yaml);

            serviceDescriptor.BaseName = "service";

            var logHandler = serviceDescriptor.Log.CreateLogHandler() as TimeBasedRollingLogAppender;
            Assert.That(logHandler, Is.Not.Null);
            Assert.That(logHandler.Period, Is.EqualTo(7));
            Assert.That(logHandler.Pattern, Is.EqualTo("log pattern"));
        }

        [Test]
        public void LogModeRollBySizeTime()
        {
            const string yaml = @"
id: service.exe
name: Service
description: The Service.
executable: node.exe
log:
    logPath: c:\\
    mode: roll-by-size-time
    sizeThreshold: 10240
    pattern: yyyy-MM-dd
    autoRollAtTime: 00:00:00";

            var serviceDescriptor = YamlServiceConfig.FromYaml(yaml);

            serviceDescriptor.BaseName = "service";

            var logHandler = serviceDescriptor.Log.CreateLogHandler() as RollingSizeTimeLogAppender;
            Assert.That(logHandler, Is.Not.Null);
            Assert.That(logHandler.SizeThreshold, Is.EqualTo(10240 * 1024));
            Assert.That(logHandler.FilePattern, Is.EqualTo("yyyy-MM-dd"));
            Assert.That(logHandler.AutoRollAtTime, Is.EqualTo((TimeSpan?)new TimeSpan(0, 0, 0)));
        }

        [Test]
        public void VerifyServiceLogonRightGraceful()
        {
            string yaml = $@"
id: service.exe
name: Service
description: The Service.
executable: node.exe
serviceAccount:
    domain: {Domain}
    user: {Username}
    password: {Password}
    allowServiceLogon: false";

            var serviceDescriptor = YamlServiceConfig.FromYaml(yaml);

            Assert.That(serviceDescriptor.ServiceAccount.AllowServiceLogonRight, Is.False);
        }

        [Test]
        public void VerifyServiceLogonRightOmitted()
        {
            string yaml = $@"
id: service.exe
name: Service
description: The Service.
executable: node.exe
serviceAccount:
    domain: {Domain}
    user: {Username}
    password: {Password}";

            var serviceDescriptor = YamlServiceConfig.FromYaml(yaml);

            Assert.That(serviceDescriptor.ServiceAccount.AllowServiceLogonRight, Is.False);
        }

        [Test]
        public void VerifyResetFailureAfter()
        {
            string yaml = $@"
id: service.exe
name: Service
description: The Service.
executable: node.exe
resetFailure: 75 sec";

            var serviceDescriptor = YamlServiceConfig.FromYaml(yaml);

            Assert.That(serviceDescriptor.ResetFailureAfter, Is.EqualTo(TimeSpan.FromSeconds(75)));
        }

        [Test]
        public void VerifyStopTimeout()
        {
            string yaml = $@"
id: service.exe
name: Service
description: The Service.
executable: node.exe
stopTimeout: 35 sec";

            var serviceDescriptor = YamlServiceConfig.FromYaml(yaml);

            Assert.That(serviceDescriptor.StopTimeout, Is.EqualTo(TimeSpan.FromSeconds(35)));
        }

        [Test]
        public void Arguments_LegacyParam()
        {
            string yaml = $@"
id: service.exe
name: Service
description: The Service.
executable: node.exe
arguments: arg";

            var serviceDescriptor = YamlServiceConfig.FromYaml(yaml);

            Assert.That(serviceDescriptor.Arguments, Is.EqualTo("arg"));
        }

        public void DelayedStart_RoundTrip(bool enabled)
        {
            string yaml = $@"
id: service.exe
name: Service
description: The Service.
executable: node.exe
delayedAutoStart: true";

            var serviceDescriptor = YamlServiceConfig.FromYaml(yaml);

            Assert.That(serviceDescriptor.DelayedAutoStart, Is.EqualTo(true));
        }


        [Test]
        public void Must_Specify_Values_Test()
        {
            string yml = @"
name: This is a test
executable: 'C:\Program Files\Java\jdk1.8.0_241\bin\java.exe'
description: This is test winsw";

            Assert.That(() =>
            {
                _ = YamlServiceConfig.FromYaml(yml).Name;
            }, Throws.TypeOf<InvalidOperationException>());
        }

        private static IServiceConfig YamlWithDownload(string downloadFields) => YamlServiceConfig.FromYaml($@"
id: service.exe
name: Service
description: The Service.
executable: node.exe
download:
  - to: 'C:\temp\file.txt'
{downloadFields}");

        [TestCase("http://")]
        [TestCase("ftp://")]
        [TestCase("file://")]
        [TestCase("\\\\")] // UNC
        public void Download_RejectBasicAuth_With_UnsecureProtocol(string protocolPrefix)
        {
            var sd = YamlWithDownload($@"    from: '{protocolPrefix}myServer.com:8080/file.txt'
    auth: basic
    username: aUser
    password: aPassword");

            Assert.That(
                () => sd.Downloads,
                Throws.TypeOf<InvalidDataException>().With.Message.StartsWith("Warning: you're sending your credentials in clear text to the server"));
        }

        [Test]
        public void Download_AllowBasicAuth_With_UnsecureAuth()
        {
            var sd = YamlWithDownload(@"    from: 'http://myServer.com:8080/file.txt'
    auth: basic
    username: aUser
    password: aPassword
    unsecureAuth: true");

            var download = sd.Downloads[0];
            Assert.That(download.Auth, Is.EqualTo(Download.AuthType.Basic));
            Assert.That(download.UnsecureAuth, Is.True);
        }

        [Test]
        public void Download_AllowBasicAuth_With_Https()
        {
            var sd = YamlWithDownload(@"    from: 'https://myServer.com:8080/file.txt'
    auth: basic
    username: aUser
    password: aPassword");

            Assert.That(sd.Downloads[0].Auth, Is.EqualTo(Download.AuthType.Basic));
        }

        [Test]
        public void Download_RejectBasicAuth_Without_Username()
        {
            var sd = YamlWithDownload(@"    from: 'https://myServer.com:8080/file.txt'
    auth: basic
    password: aPassword");

            Assert.That(
                () => sd.Downloads,
                Throws.TypeOf<InvalidDataException>().With.Message.StartsWith("Basic Auth is enabled, but username is not specified"));
        }

        [Test]
        public void Download_RejectBasicAuth_Without_Password()
        {
            var sd = YamlWithDownload(@"    from: 'https://myServer.com:8080/file.txt'
    auth: basic
    username: aUser");

            Assert.That(
                () => sd.Downloads,
                Throws.TypeOf<InvalidDataException>().With.Message.StartsWith("Basic Auth is enabled, but password is not specified"));
        }

        [Test]
        public void RequiredPrivileges_NotSet()
        {
            var sd = YamlServiceConfig.FromYaml(@"id: x
executable: x.exe");
            Assert.That(sd.RequiredPrivileges, Is.Null);
        }

        [Test]
        public void RequiredPrivileges()
        {
            var sd = YamlServiceConfig.FromYaml(@"id: x
executable: x.exe
requiredPrivileges:
    - SeChangeNotifyPrivilege
    - SeShutdownPrivilege");
            Assert.That(sd.RequiredPrivileges, Is.EqualTo(new[] { "SeChangeNotifyPrivilege", "SeShutdownPrivilege" }));
        }
    }
}
