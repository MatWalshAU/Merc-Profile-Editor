using System;
using System.IO;
using System.Text;
using System.IO.Ports;
using System.Linq;
using System.Collections.Generic;
using System.Management;
using System.Text.RegularExpressions;

namespace MercProfileEditor.Services
{
    public sealed class MercSerialService : IDisposable
    {
        private SerialPort? _port;

        public bool IsConnected => _port?.IsOpen == true;

        public static string[] GetAvailablePorts()
        {
            return SerialPort.GetPortNames()
                .OrderBy(port =>
                {
                    string number = new string(
                        port.Where(char.IsDigit).ToArray());

                    return int.TryParse(number, out int value)
                        ? value
                        : int.MaxValue;
                })
                .ThenBy(port => port)
                .ToArray();
        }

        public static string[] GetCandidateMercPorts()
        {
            var candidates = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            string[] availablePorts = GetAvailablePorts();

            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, PNPDeviceID FROM Win32_PnPEntity WHERE PNPClass = 'Ports'");

            using ManagementObjectCollection devices = searcher.Get();

            foreach (ManagementObject device in devices)
            {
                using (device)
                {
                    string deviceId = device["PNPDeviceID"]?.ToString() ?? "";
                    string name = device["Name"]?.ToString() ?? "";

                    if (!deviceId.Contains(
                            "VID_16C0&PID_0487&MI_00",
                            StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    Match match = Regex.Match(
                        name,
                        @"\((COM\d+)\)",
                        RegexOptions.IgnoreCase);

                    if (!match.Success)
                        continue;

                    string portName = match.Groups[1].Value;

                    if (availablePorts.Contains(
                            portName,
                            StringComparer.OrdinalIgnoreCase))
                    {
                        candidates.Add(portName);
                    }
                }
            }

            return candidates
                .OrderBy(port =>
                {
                    string number = new string(
                        port.Where(char.IsDigit).ToArray());

                    return int.TryParse(number, out int value)
                        ? value
                        : int.MaxValue;
                })
                .ThenBy(port => port)
                .ToArray();
        }

        public void Connect(string portName)
        {
            if (IsConnected)
                throw new InvalidOperationException(
                    "A serial connection is already open.");

            if (string.IsNullOrWhiteSpace(portName) ||
                !GetAvailablePorts().Contains(portName))
            {
                throw new ArgumentException(
                    "Select an available COM port.", nameof(portName));
            }

            var port = new SerialPort(portName, 115200)
            {
                ReadTimeout = 2000,
                WriteTimeout = 2000,
                NewLine = "\n",
                DtrEnable = false,
                RtsEnable = false
            };

            try
            {
                port.Open();
                _port = port;
            }
            catch
            {
                port.Dispose();
                throw;
            }
        }

        public void Disconnect()
        {
            SerialPort? port = _port;
            _port = null;

            if (port == null)
                return;

            try
            {
                if (port.IsOpen)
                    port.Close();
            }
            finally
            {
                port.Dispose();
            }
        }

        public string Ping()
        {
            if (_port == null || !_port.IsOpen)
                throw new InvalidOperationException("Not connected.");

            _port.DiscardInBuffer();
            _port.Write("PING\n");

            string response = _port.ReadLine().Trim();

            if (response != "MERC:OK:PONG")
                throw new InvalidDataException(
                    $"Unexpected adapter response: {response}");

            return response;
        }

        public string GetCapabilities()
        {
            if (_port == null || !_port.IsOpen)
                throw new InvalidOperationException("Not connected.");

            _port.DiscardInBuffer();
            _port.Write("GET_CAPS\n");

            string response = _port.ReadLine().Trim();

            if (!response.StartsWith("MERC:OK:CAPS:"))
                throw new InvalidDataException(
                    $"Unexpected adapter response: {response}");

            return response;
        }

        public static bool VerifyMercAdapter(string portName)
        {
            using var probe = new MercSerialService();

            try
            {
                probe.Connect(portName);

                if (probe.Ping() != "MERC:OK:PONG")
                    return false;

                string caps = probe.GetCapabilities();

                string[] requiredCapabilities =
                {
                    "PROTOCOL=1",
                    "MAX_PROFILES=8",
                    "MAX_OVERRIDES=34",
                    "MAX_NAME=14",
                    "MAX_TRANSFER=4096",
                    "STORAGE=RAM"
                };

                const string prefix = "MERC:OK:CAPS:";

                if (!caps.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return false;

                string[] reportedCapabilities = caps[prefix.Length..]
                    .Split(',', StringSplitOptions.RemoveEmptyEntries |
                                StringSplitOptions.TrimEntries);

                return requiredCapabilities.All(required =>
    reportedCapabilities.Contains(
        required,
        StringComparer.OrdinalIgnoreCase));
            }
            catch (Exception)
            {
                return false;
            }
        }
        public string ValidateProfiles(
            byte[] payload,
            IProgress<string>? progress = null)
        {
            if (_port == null || !_port.IsOpen)
                throw new InvalidOperationException("Not connected.");

            if (payload == null || payload.Length == 0 ||
                payload.Length > 4096)
            {
                throw new ArgumentException(
                    "Invalid MPRF payload length.", nameof(payload));
            }
            int originalReadTimeout = _port.ReadTimeout;

            _port.ReadTimeout = 7000;

            try
            {
                uint crc = MercCrc32.Calculate(payload);

            string beginCommand =
                $"BEGIN {payload.Length} {crc:X8}\n";

            _port.DiscardInBuffer();

            // Request permission to begin the binary transfer.
            _port.Write(beginCommand);

            string readyResponse = _port.ReadLine().Trim();

            if (readyResponse != "MERC:OK:READY")
            {
                throw new InvalidDataException(
                    $"Adapter rejected transfer: {readyResponse}");
            }

            progress?.Report("Sending profile data...");

            // Send the exact binary payload without a newline.
            _port.Write(payload, 0, payload.Length);

            progress?.Report("Profile data sent. Waiting for validation...");

            // Wait for firmware validation result.
            string result = _port.ReadLine().Trim();

            if (!result.StartsWith("MERC:OK:PROFILES_VALIDATED:") &&
                !result.StartsWith("MERC:ERROR:"))
            {
                throw new InvalidDataException(
                    $"Unexpected validation response: {result}");
            }
                progress?.Report(
                    result.StartsWith(
                        "MERC:OK:PROFILES_VALIDATED:",
                        StringComparison.Ordinal)
                        ? "Profile validation complete."
                        : "Profile validation rejected.");
                return result;
            }
            finally
            {
                if (_port != null && _port.IsOpen)
                {
                    _port.ReadTimeout = originalReadTimeout;
                }
            }
        }
        public void Dispose()
        {
            Disconnect();
        }
    }
}