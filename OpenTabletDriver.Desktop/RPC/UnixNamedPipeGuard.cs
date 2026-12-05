using System;
using System.IO;
using System.Net.Sockets;

namespace OpenTabletDriver.Desktop.RPC
{
    public static class UnixNamedPipeGuard
    {
        public static string GetSocketPath(string pipeName)
        {
            if (string.IsNullOrWhiteSpace(pipeName))
                throw new ArgumentException("Pipe name cannot be empty.", nameof(pipeName));

            return Path.IsPathRooted(pipeName)
                ? pipeName
                : Path.Combine(Path.GetTempPath(), $"CoreFxPipe_{pipeName}");
        }

        public static bool EnsureAvailable(string pipeName)
        {
            if (OperatingSystem.IsWindows())
                return true;

            var socketPath = GetSocketPath(pipeName);
            if (!Path.Exists(socketPath))
                return true;

            return TryProbeSocket(socketPath) != ProbeResult.Listening;
        }

        public static bool TryRemoveStaleSocket(string pipeName)
        {
            if (OperatingSystem.IsWindows())
                return false;

            var socketPath = GetSocketPath(pipeName);
            if (!Path.Exists(socketPath))
                return false;

            return TryProbeSocket(socketPath) == ProbeResult.StaleRemoved;
        }

        private enum ProbeResult
        {
            Listening,
            StaleRemoved,
            Unavailable,
        }

        private static ProbeResult TryProbeSocket(string socketPath)
        {
            using var probe = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            try
            {
                probe.Connect(new UnixDomainSocketEndPoint(socketPath));
                return ProbeResult.Listening;
            }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.ConnectionRefused)
            {
                if (DeleteIfExists(socketPath))
                    return ProbeResult.StaleRemoved;

                return ProbeResult.Unavailable;
            }
            catch (SocketException)
            {
                return ProbeResult.Unavailable;
            }
        }

        private static bool DeleteIfExists(string socketPath)
        {
            if (!Path.Exists(socketPath))
                return false;

            try
            {
                File.Delete(socketPath);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
