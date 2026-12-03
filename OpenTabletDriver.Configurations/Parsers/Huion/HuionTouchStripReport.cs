using OpenTabletDriver.Plugin.Tablet.Wheel;

namespace OpenTabletDriver.Configurations.Parsers.Huion
{
    public struct HuionTouchStripReport : ILinearWheelReport
    {
        public HuionTouchStripReport(byte[] data)
        {
            Raw = data;
            var stripData = data[5];

            AnalogPositions = [stripData != 0 ? stripData - 1u : null];
        }

        public byte[] Raw { get; set; }
        public uint?[] AnalogPositions { get; set; }
    }
}
