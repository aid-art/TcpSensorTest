using System;
using System.Globalization;

namespace FPGatewayTcpSensorTest
{
    /// <summary>
    /// Parses frames in the "current,voltage,gas,ignored" payload format.
    /// The '#' delimiter is removed before this parser is called.
    /// </summary>
    internal static class SensorFrameParser
    {
        public static bool TryParse(string payload, out SensorFrame frame, out string errorMessage)
        {
            frame = null;
            errorMessage = null;

            if (payload == null)
            {
                errorMessage = "Payload is null.";
                return false;
            }

            string[] parts = payload.Split(',');
            if (parts.Length < 4)
            {
                errorMessage = $"Expected at least 4 values, but received {parts.Length}.";
                return false;
            }

            int currentRaw;
            int voltageRaw;
            int gasFlowRaw;

            // Use invariant parsing because the protocol sends raw integer text, not localized numbers.
            if (!TryParseInt(parts[0], out currentRaw))
            {
                errorMessage = $"Current Raw parse failed: '{parts[0]}'.";
                return false;
            }

            if (!TryParseInt(parts[1], out voltageRaw))
            {
                errorMessage = $"Voltage Raw parse failed: '{parts[1]}'.";
                return false;
            }

            if (!TryParseInt(parts[2], out gasFlowRaw))
            {
                errorMessage = $"Gas Flow Raw parse failed: '{parts[2]}'.";
                return false;
            }

            frame = new SensorFrame(currentRaw, voltageRaw, gasFlowRaw, parts[3].Trim());
            return true;
        }

        private static bool TryParseInt(string value, out int result)
        {
            return int.TryParse(
                value == null ? string.Empty : value.Trim(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out result);
        }
    }
}

