using System.Drawing;
using Моделирование_логических_вентилей.Core;

namespace Моделирование_логических_вентилей.UI
{
    public class GateVisual
    {
        public Gate Model { get; }

        // Позиция центра вентиля в мировых координатах
        public PointF Position { get; set; }

        // Размер вентиля (до масштабирования)
        public SizeF Size { get; set; } = new SizeF(80, 50);

        // Насколько пин выступает наружу от корпуса вентиля
        public float PinOffset => 10f;

        // 0..1, анимация подсветки OUTPUT
        public float OutputGlow { get; set; }  

        public RectangleF Bounds =>
            new RectangleF(
                Position.X - Size.Width / 2f,
                Position.Y - Size.Height / 2f,
                Size.Width,
                Size.Height);

        public GateVisual(Gate model, PointF position)
        {
            Model = model;
            Position = position;

            if (Model.Type == GateType.Output && Model.Inputs.Count > 0)
            {
                // если вдруг при создании уже есть 1, сразу засветим
                OutputGlow = Model.Inputs[0].Value ? 1f : 0f;
            }
        }

        /// <summary>
        /// Координата центра пина в мировых координатах.
        /// </summary>
        public PointF GetPinPosition(Pin pin)
        {
            var rect = Bounds;

            bool isInput = pin.Direction == PinDirection.Input;
            int count = isInput ? Model.Inputs.Count : Model.Outputs.Count;

            if (count <= 0)
                return new PointF(rect.X, rect.Y + rect.Height / 2f);

            float step = rect.Height / (count + 1);
            float y = rect.Top + step * (pin.Index + 1);

            float x = isInput
                ? rect.Left - PinOffset   // входы слева
                : rect.Right + PinOffset; // выходы справа

            return new PointF(x, y);
        }
    }
}
