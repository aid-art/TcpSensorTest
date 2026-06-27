namespace FPGatewayTcpSensorTest
{
    /// <summary>
    /// Parsed sensor frame values. The fourth field is intentionally ignored by the test app.
    /// </summary>
    internal sealed class SensorFrame
    {
        public SensorFrame(int currentRaw, int voltageRaw, int gasFlowRaw, string ignoredRaw)
        {
            CurrentRaw = currentRaw;
            VoltageRaw = voltageRaw;
            GasFlowRaw = gasFlowRaw;
            IgnoredRaw = ignoredRaw;
        }

        public int CurrentRaw { get; }

        public int VoltageRaw { get; }

        public int GasFlowRaw { get; }

        public string IgnoredRaw { get; }
    }
}

