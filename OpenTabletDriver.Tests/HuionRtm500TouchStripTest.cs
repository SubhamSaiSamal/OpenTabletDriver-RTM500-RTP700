using System;
using System.Linq;
using OpenTabletDriver.Configurations.Parsers.Huion;
using OpenTabletDriver.Desktop.Binding;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Tablet;
using OpenTabletDriver.Plugin.Tablet.Wheel;
using Xunit;

namespace OpenTabletDriver.Tests
{
    public class HuionRtm500TouchStripTest
    {
        private readonly HuionTouchStripReportParser _parser = new();

        [Theory]
        // RTM-500 captures from issue #4140: positions 1..8 map to 0..7; 0 means finger lifted.
        [InlineData("08 F0 01 01 00 01 00 00 00 00 0A 00", 0u)]
        [InlineData("08 F0 01 01 00 04 00 00 00 00 0A 00", 3u)]
        [InlineData("08 F0 01 01 00 08 00 00 00 00 0A 00", 7u)]
        [InlineData("08 F0 01 01 00 00 00 00 00 00 0A 00", null)]
        public void TouchStrip_Is_Parsed_As_Linear_Wheel(string report, uint? expectedPosition)
        {
            var parsed = _parser.Parse(ToBytes(report));

            var wheelReport = Assert.IsAssignableFrom<ILinearWheelReport>(parsed);
            Assert.Equal(new[] { expectedPosition }, wheelReport.AnalogPositions);
        }

        [Fact]
        public void TouchStrip_Report_Does_Not_Affect_Aux_Buttons()
        {
            var parsed = _parser.Parse(ToBytes("08 F0 01 01 00 08 00 00 00 00 0A 00"));

            Assert.IsNotAssignableFrom<IAuxReport>(parsed);
        }

        [Theory]
        [InlineData("08 E0 01 01 01 00 00 00 00 00 0F 00", 0)]
        [InlineData("08 E0 01 01 02 00 00 00 00 00 0F 00", 1)]
        [InlineData("08 E0 01 01 04 00 00 00 00 00 11 00", 2)]
        [InlineData("08 E0 01 01 08 00 00 00 00 00 11 00", 3)]
        [InlineData("08 E0 01 01 10 00 00 00 00 00 11 00", 4)]
        [InlineData("08 E0 01 01 20 00 00 00 00 00 11 00", 5)]
        public void Express_Keys_Are_Parsed_As_Aux_Buttons(string report, int pressedButton)
        {
            var parsed = _parser.Parse(ToBytes(report));

            var auxReport = Assert.IsAssignableFrom<IAuxReport>(parsed);
            var pressed = auxReport.AuxButtons
                .Select((isPressed, index) => (isPressed, index))
                .Where(button => button.isPressed)
                .Select(button => button.index);
            Assert.Equal(new[] { pressedButton }, pressed);
        }

        [Fact]
        public void Linear_Strip_Does_Not_Wrap_Around_On_Fast_Swipes()
        {
            var spec = new WheelSpecifications { AbsoluteWheelMax = 7, ButtonCount = 0 };
            var clockwise = new CountingBinding();
            var counterClockwise = new CountingBinding();
            var bindings = new WheelBindings(spec)
            {
                ClockwiseRotation = new DeltaThresholdBindingState
                {
                    Binding = clockwise,
                    ActivationThreshold = 45f,
                    IsNegativeThreshold = false,
                },
                CounterClockwiseRotation = new DeltaThresholdBindingState
                {
                    Binding = counterClockwise,
                    ActivationThreshold = 45f,
                    IsNegativeThreshold = true,
                },
            };

            var tablet = new TabletReference(
                new TabletConfiguration
                {
                    Name = "Huion RTM-500",
                    Specifications = new TabletSpecifications
                    {
                        Digitizer = new DigitizerSpecifications(),
                        Pen = new PenSpecifications(),
                        Wheels = [spec],
                    },
                    DigitizerIdentifiers = [],
                },
                []);

            // Jump from top (0) directly to near bottom (6): must fire clockwise 6 times, never wrap backward.
            var start = (HuionTouchStripReport)_parser.Parse(ToBytes("08 F0 01 01 00 01 00 00 00 00 0A 00"));
            var jumpDown = (HuionTouchStripReport)_parser.Parse(ToBytes("08 F0 01 01 00 07 00 00 00 00 0A 00"));
            bindings.HandleAbsoluteWheel(tablet, start, start.AnalogPositions[0]);
            bindings.HandleAbsoluteWheel(tablet, jumpDown, jumpDown.AnalogPositions[0]);

            Assert.Equal(6, clockwise.PressCount);
            Assert.Equal(0, counterClockwise.PressCount);

            // Lift finger, then touch bottom (7) and jump near top (1): must fire counter-clockwise 6 times.
            var lift = (HuionTouchStripReport)_parser.Parse(ToBytes("08 F0 01 01 00 00 00 00 00 00 0A 00"));
            var bottom = (HuionTouchStripReport)_parser.Parse(ToBytes("08 F0 01 01 00 08 00 00 00 00 0A 00"));
            var jumpUp = (HuionTouchStripReport)_parser.Parse(ToBytes("08 F0 01 01 00 02 00 00 00 00 0A 00"));
            bindings.HandleAbsoluteWheel(tablet, lift, lift.AnalogPositions[0]);
            bindings.HandleAbsoluteWheel(tablet, bottom, bottom.AnalogPositions[0]);
            bindings.HandleAbsoluteWheel(tablet, jumpUp, jumpUp.AnalogPositions[0]);

            Assert.Equal(6, clockwise.PressCount);
            Assert.Equal(6, counterClockwise.PressCount);
        }

        private static byte[] ToBytes(string hex) =>
            hex.Split(' ').Select(b => Convert.ToByte(b, 16)).ToArray();

        private sealed class CountingBinding : IStateBinding
        {
            public int PressCount { get; private set; }

            public void Press(TabletReference tablet, IDeviceReport report) => PressCount++;

            public void Release(TabletReference tablet, IDeviceReport report)
            {
            }
        }
    }
}
