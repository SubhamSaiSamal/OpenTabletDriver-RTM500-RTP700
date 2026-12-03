namespace OpenTabletDriver.Plugin.Tablet.Wheel
{
    /// <summary>
    /// Marker interface for an absolute wheel report originating from a linear touch strip
    /// whose endpoints do not wrap around when computing position deltas.
    /// </summary>
    public interface ILinearWheelReport : IAbsoluteWheelReport
    {
    }
}
