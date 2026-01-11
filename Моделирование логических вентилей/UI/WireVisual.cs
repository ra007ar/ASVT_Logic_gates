using System.Drawing;
using Моделирование_логических_вентилей.Core;

namespace Моделирование_логических_вентилей.UI
{
    /// <summary>
    /// Визуальное соединение между выходным пином одного вентиля
    /// и входным пином другого.
    /// </summary>
    public class WireVisual
    {
        public GateVisual FromGate { get; }
        public Pin FromPin { get; }

        public GateVisual ToGate { get; }
        public Pin ToPin { get; }

        public WireVisual(GateVisual fromGate, Pin fromPin, GateVisual toGate, Pin toPin)
        {
            FromGate = fromGate;
            FromPin = fromPin;
            ToGate = toGate;
            ToPin = toPin;
        }
    }
}
