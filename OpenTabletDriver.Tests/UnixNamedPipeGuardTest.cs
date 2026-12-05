using System;
using System.IO;
using System.IO.Pipes;
using System.Net.Sockets;
using OpenTabletDriver.Desktop.RPC;
using Xunit;

namespace OpenTabletDriver.Tests
{
    public class UnixNamedPipeGuardTest
    {
        private static string CreateShortUnixSocketPath()
        {
            return Path.Combine("/tmp", $"otd-{Guid.NewGuid():N}"[..16]);
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (Path.Exists(path))
                    File.Delete(path);
            }
            catch
            {
            }
        }

        [Fact]
        public void GetSocketPath_MapsRelativeAndRootedPipeNames()
        {
            var expectedRelative = Path.Combine(Path.GetTempPath(), "CoreFxPipe_OpenTabletDriver.Daemon");
            Assert.Equal(expectedRelative, UnixNamedPipeGuard.GetSocketPath("OpenTabletDriver.Daemon"));

            var rooted = OperatingSystem.IsWindows()
                ? Path.Combine(Path.GetTempPath(), $"otd-{Guid.NewGuid():N}"[..16])
                : CreateShortUnixSocketPath();
            Assert.Equal(rooted, UnixNamedPipeGuard.GetSocketPath(rooted));
        }

        [SkippableFact]
        public void EnsureAvailable_RemovesStaleSocketAndAllowsRebind()
        {
            Skip.If(OperatingSystem.IsWindows(), "Unix domain socket pipes are Unix-only.");

            var socketPath = CreateShortUnixSocketPath();
            TryDelete(socketPath);
            try
            {
                using (var dead = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified))
                {
                    dead.Bind(new UnixDomainSocketEndPoint(socketPath));
                    dead.Listen(1);
                }

                Assert.True(Path.Exists(socketPath));
                Assert.True(UnixNamedPipeGuard.EnsureAvailable(socketPath));
                Assert.False(Path.Exists(socketPath));

                using var server = new NamedPipeServerStream(
                    socketPath,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                Assert.True(Path.Exists(socketPath));
            }
            finally
            {
                TryDelete(socketPath);
            }
        }

        [SkippableFact]
        public void EnsureAvailable_PreservesActiveListenerSocketAndReturnsFalse()
        {
            Skip.If(OperatingSystem.IsWindows(), "Unix domain socket pipes are Unix-only.");

            var socketPath = CreateShortUnixSocketPath();
            TryDelete(socketPath);
            try
            {
                using var live = new NamedPipeServerStream(
                    socketPath,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

                Assert.True(Path.Exists(socketPath));
                Assert.False(UnixNamedPipeGuard.EnsureAvailable(socketPath));
                Assert.False(UnixNamedPipeGuard.TryRemoveStaleSocket(socketPath));
                Assert.True(Path.Exists(socketPath));
            }
            finally
            {
                TryDelete(socketPath);
            }
        }
    }
}
