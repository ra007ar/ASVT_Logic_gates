using System;
using System.IO;
using System.Globalization;
using System.Text;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Моделирование_логических_вентилей.Core;

namespace Моделирование_логических_вентилей.UI
{

    public class GateSignalInfo
    {
        public string Name { get; set; }
        public GateType Type { get; set; }

        public bool? In0 { get; set; }   // null, если входа нет
        public bool? In1 { get; set; }

        public bool Out { get; set; }
    }

    public class CanvasControl : Control
    {
        // Событие вызывается при ПКМ по вентилю
        public event Action<GateVisual> GateRightClicked;

        private readonly List<GateVisual> _gates = new List<GateVisual>();
        private readonly List<WireVisual> _wires = new List<WireVisual>();

        private float _zoom = 1.0f;
        private PointF _pan = new PointF(0, 0);

        private bool _isPanning;
        private Point _lastMouse;

        private GateVisual _draggedGate;
        private Point _dragStartMouse;
        private PointF _dragStartGatePos;

        private const float PinRadius = 4f;

        // начало рисуемого провода
        private (GateVisual gate, Pin pin)? _wireStart;
        private PointF? _wirePreviewEndWorld;

        // выделение
        private GateVisual _selectedGate;
        private WireVisual _selectedWire;

        private Timer _animationTimer;

        public CanvasControl()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.AllPaintingInWmPaint, true);
            SetStyle(ControlStyles.UserPaint | ControlStyles.Selectable, true);

            BackColor = Color.White;

            TabStop = true;

            MouseDown += CanvasControl_MouseDown;
            MouseMove += CanvasControl_MouseMove;
            MouseUp += CanvasControl_MouseUp;
            MouseWheel += CanvasControl_MouseWheel;

            // ── Анимационный таймер ─────────────────
            _animationTimer = new Timer();
            _animationTimer.Interval = 16;           // ~60 FPS
            _animationTimer.Tick += AnimationTimer_Tick;
            _animationTimer.Start();
        }

        // Добавление вентиля на холст
        public void AddGateAt(string gateName, Point clientPoint)
        {
            GateType type = ParseGateType(gateName);
            var gateModel = new Gate(type);

            PointF virtualPos = ClientToWorld(clientPoint);

            var visual = new GateVisual(gateModel, virtualPos);
            _gates.Add(visual);

            RecalculateLogic();
            Invalidate();
        }

        public void ClearAll()
        {
            _gates.Clear();
            _wires.Clear();
            _selectedGate = null;
            _selectedWire = null;
            _wireStart = null;
            _wirePreviewEndWorld = null;

            Invalidate();
        }

        // простой текстовый формат:
        // GATES N
        // gateId;type;x;y
        // ...
        // WIRES M
        // fromGateId;fromOutIndex;toGateId;toInIndex
        public void SaveToFile(string path)
        {
            var sb = new StringBuilder();
            var ci = CultureInfo.InvariantCulture;

            sb.AppendLine("GATES " + _gates.Count);
            foreach (var g in _gates)
            {
                sb.AppendLine(string.Join(";",
                    g.Model.Id,                      // Guid
                    g.Model.Type,                    // тип
                    g.Position.X.ToString(ci),
                    g.Position.Y.ToString(ci)));
            }

            sb.AppendLine("WIRES " + _wires.Count);
            foreach (var w in _wires)
            {
                int fromPinIndex = w.FromPin.Index;
                int toPinIndex = w.ToPin.Index;

                sb.AppendLine(string.Join(";",
                    w.FromGate.Model.Id,
                    fromPinIndex,
                    w.ToGate.Model.Id,
                    toPinIndex));
            }

            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }

        public void LoadFromFile(string path)
        {
            if (!File.Exists(path)) return;

            var ci = CultureInfo.InvariantCulture;
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            if (lines.Length == 0) return;

            ClearAll();

            int lineIndex = 0;

            // ---- читаем вентили ----
            string header = lines[lineIndex].TrimStart('\uFEFF').Trim();
            if (!header.StartsWith("GATES", StringComparison.OrdinalIgnoreCase))
                return;

            var headerParts = header.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (headerParts.Length < 2) return;
            int gateCount = int.Parse(headerParts[1]);
            lineIndex++;

            var gateMap = new Dictionary<Guid, GateVisual>();

            for (int i = 0; i < gateCount; i++, lineIndex++)
            {
                var parts = lines[lineIndex].Split(';');
                Guid id = Guid.Parse(parts[0]);
                GateType type = (GateType)Enum.Parse(typeof(GateType), parts[1]);
                float x = float.Parse(parts[2], ci);
                float y = float.Parse(parts[3], ci);

                var gateModel = new Gate(type);
                // подменим Id модельки на считанный (если Id только для сериализации – можно не трогать)
                // gateModel.Id = id;  // если свойство read-only, пропускаем

                var gv = new GateVisual(gateModel, new PointF(x, y));
                _gates.Add(gv);
                gateMap[id] = gv;
            }

            // ---- читаем провода ----
            if (lineIndex >= lines.Length)
            {
                RecalculateLogic();
                Invalidate();
                return;
            }

            string wiresHeader = lines[lineIndex].Trim();
            if (!wiresHeader.StartsWith("WIRES", StringComparison.OrdinalIgnoreCase))
            {
                RecalculateLogic();
                Invalidate();
                return;
            }

            var wHeaderParts = wiresHeader.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (wHeaderParts.Length < 2)
            {
                RecalculateLogic();
                Invalidate();
                return;
            }
            int wireCount = int.Parse(wHeaderParts[1]);
            lineIndex++;

            for (int i = 0; i < wireCount && lineIndex < lines.Length; i++, lineIndex++)
            {
                var parts = lines[lineIndex].Split(';');
                Guid fromId = Guid.Parse(parts[0]);
                int fromPinIndex = int.Parse(parts[1]);
                Guid toId = Guid.Parse(parts[2]);
                int toPinIndex = int.Parse(parts[3]);

                if (!gateMap.TryGetValue(fromId, out var fromGate)) continue;
                if (!gateMap.TryGetValue(toId, out var toGate)) continue;
                if (fromPinIndex < 0 || fromPinIndex >= fromGate.Model.Outputs.Count) continue;
                if (toPinIndex < 0 || toPinIndex >= toGate.Model.Inputs.Count) continue;

                var fromPin = fromGate.Model.Outputs[fromPinIndex];
                var toPin = toGate.Model.Inputs[toPinIndex];

                _wires.Add(new WireVisual(fromGate, fromPin, toGate, toPin));
            }

            RecalculateLogic();
            Invalidate();
        }

        // ───────────────────────── координаты

        private PointF ClientToWorld(Point p)
        {
            float x = (p.X - _pan.X) / _zoom;
            float y = (p.Y - _pan.Y) / _zoom;
            return new PointF(x, y);
        }

        private PointF WorldToClient(PointF p)
        {
            float x = p.X * _zoom + _pan.X;
            float y = p.Y * _zoom + _pan.Y;
            return new PointF(x, y);
        }

        // ───────────────────────── мышь / клавиатура

        private void CanvasControl_MouseDown(object sender, MouseEventArgs e)
        {
            // чтобы Delete работал – фокус на канве
            Focus();

            // ПКМ – показать инспектор (таблица истинности)
            if (e.Button == MouseButtons.Right)
            {
                PointF worldPoint = ClientToWorld(e.Location);
                var gate = HitTestGate(worldPoint);
                if (gate != null)
                {
                    GateRightClicked?.Invoke(gate);
                }
                return;
            }

            // Средняя кнопка – панорамирование
            if (e.Button == MouseButtons.Middle)
            {
                _isPanning = true;
                _lastMouse = e.Location;
                Cursor = Cursors.Hand;
                return;
            }

            // Левая кнопка – провода / выбор / перетаскивание
            if (e.Button == MouseButtons.Left)
            {
                PointF worldPoint = ClientToWorld(e.Location);

                // 1) попали в пин -> начинаем рисовать провод
                var hitPin = HitTestPin(worldPoint);
                if (hitPin != null)
                {
                    _wireStart = hitPin;
                    _wirePreviewEndWorld = worldPoint;

                    _selectedGate = hitPin.Value.gate;
                    _selectedWire = null;

                    Invalidate();
                    return;
                }

                // 2) пробуем выбрать провод
                var hitWire = HitTestWire(worldPoint);
                if (hitWire != null)
                {
                    _selectedWire = hitWire;
                    _selectedGate = null;
                    Invalidate();
                    return;
                }

                // 3) пробуем выбрать вентиль
                var gateUnderMouse = HitTestGate(worldPoint);
                _selectedGate = gateUnderMouse;
                _selectedWire = null;

                // если это INPUT, различаем клик по тумблеру и по корпусу
                if (gateUnderMouse != null && gateUnderMouse.Model.Type == GateType.Input)
                {
                    RectangleF switchRect = GetInputSwitchRect(gateUnderMouse); // прямоугольник тумблера (в мировых координатах)

                    if (switchRect.Contains(worldPoint))
                    {
                        // клик именно по тумблеру -> переключаем
                        ToggleInputGate(gateUnderMouse);
                        return;
                    }
                    // иначе – клик по корпусу -> начинаем перетаскивание ниже
                }

                // 4) если попали в любой вентиль – начинаем перетаскивание
                if (gateUnderMouse != null)
                {
                    _draggedGate = gateUnderMouse;
                    _dragStartMouse = e.Location;
                    _dragStartGatePos = _draggedGate.Position;
                    Invalidate();
                    return;
                }

                // 5) ни во что не попали – снимаем выделение
                _selectedGate = null;
                _selectedWire = null;
                Invalidate();
            }
        }


        private void CanvasControl_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isPanning)
            {
                int dx = e.X - _lastMouse.X;
                int dy = e.Y - _lastMouse.Y;

                _pan.X += dx;
                _pan.Y += dy;

                _lastMouse = e.Location;
                Invalidate();
                return;
            }

            // тянем провод
            if (_wireStart != null && e.Button == MouseButtons.Left)
            {
                _wirePreviewEndWorld = ClientToWorld(e.Location);
                Invalidate();
                return;
            }

            // перетаскиваем вентиль
            if (_draggedGate != null && e.Button == MouseButtons.Left)
            {
                int dx = e.X - _dragStartMouse.X;
                int dy = e.Y - _dragStartMouse.Y;

                _draggedGate.Position = new PointF(
                    _dragStartGatePos.X + dx / _zoom,
                    _dragStartGatePos.Y + dy / _zoom);

                RecalculateLogic();
                Invalidate();
            }
        }

        private void CanvasControl_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Middle && _isPanning)
            {
                _isPanning = false;
                Cursor = Cursors.Default;
            }

            if (e.Button == MouseButtons.Left)
            {
                PointF worldPoint = ClientToWorld(e.Location);

                // Завершение рисования провода
                if (_wireStart != null)
                {
                    var start = _wireStart.Value;
                    var endHit = HitTestPin(worldPoint);

                    if (endHit != null)
                    {
                        TryCreateWire(start, endHit.Value);
                    }

                    _wireStart = null;
                    _wirePreviewEndWorld = null;
                    RecalculateLogic();
                    Invalidate();
                }

                _draggedGate = null;
            }
        }

        private void CanvasControl_MouseWheel(object sender, MouseEventArgs e)
        {
            if (e.Delta > 0)
                _zoom *= 1.1f;
            else
                _zoom /= 1.1f;

            _zoom = Math.Max(0.2f, Math.Min(3.0f, _zoom));

            PointF before = ClientToWorld(e.Location);
            PointF after = WorldToClient(before);

            _pan.X += e.X - after.X;
            _pan.Y += e.Y - after.Y;

            Invalidate();
        }

        private void AnimationTimer_Tick(object sender, EventArgs e)
        {
            bool changed = false;

            foreach (var gate in _gates)
            {
                if (gate.Model.Type != GateType.Output || gate.Model.Inputs.Count == 0)
                    continue;

                float target = gate.Model.Inputs[0].Value ? 1f : 0f;   // 1 – зелёный, 0 – серый
                float current = gate.OutputGlow;
                float speed = 0.15f;  // чем больше, тем быстрее переход

                float next = current + (target - current) * speed;

                if (Math.Abs(next - current) > 0.001f)
                {
                    gate.OutputGlow = next;
                    changed = true;
                }
                else
                {
                    gate.OutputGlow = target;
                }
            }

            if (changed)
                Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            if (e.KeyCode == Keys.Delete)
            {
                bool changed = false;

                if (_selectedWire != null)
                {
                    _wires.Remove(_selectedWire);
                    _selectedWire = null;
                    changed = true;
                }

                if (_selectedGate != null)
                {
                    _wires.RemoveAll(w => w.FromGate == _selectedGate || w.ToGate == _selectedGate);
                    _gates.Remove(_selectedGate);
                    _selectedGate = null;
                    changed = true;
                }

                if (changed)
                {
                    RecalculateLogic();
                    Invalidate();
                }
            }
        }

        // ───────────────────────── hit tests

        private GateVisual HitTestGate(PointF point)
        {
            for (int i = _gates.Count - 1; i >= 0; i--)
                if (_gates[i].Bounds.Contains(point))
                    return _gates[i];

            return null;
        }

        private (GateVisual gate, Pin pin)? HitTestPin(PointF worldPoint)
        {
            float maxDist2 = PinRadius * PinRadius * 4f;

            foreach (var gate in _gates)
            {
                foreach (var pin in gate.Model.Inputs)
                {
                    PointF c = gate.GetPinPosition(pin);
                    float dx = worldPoint.X - c.X;
                    float dy = worldPoint.Y - c.Y;
                    if (dx * dx + dy * dy <= maxDist2)
                        return (gate, pin);
                }

                foreach (var pin in gate.Model.Outputs)
                {
                    PointF c = gate.GetPinPosition(pin);
                    float dx = worldPoint.X - c.X;
                    float dy = worldPoint.Y - c.Y;
                    if (dx * dx + dy * dy <= maxDist2)
                        return (gate, pin);
                }
            }

            return null;
        }

        private WireVisual HitTestWire(PointF worldPoint)
        {
            const float maxDist = 6f;
            float maxDist2 = maxDist * maxDist;

            foreach (var w in _wires)
            {
                PointF p1 = w.FromGate.GetPinPosition(w.FromPin);
                PointF p2 = w.ToGate.GetPinPosition(w.ToPin);

                float dx = p2.X - p1.X;
                float dy = p2.Y - p1.Y;

                float length2 = dx * dx + dy * dy;
                if (length2 < 0.0001f)
                    continue;

                float t = ((worldPoint.X - p1.X) * dx + (worldPoint.Y - p1.Y) * dy) / length2;
                t = Math.Max(0, Math.Min(1, t));

                float projX = p1.X + t * dx;
                float projY = p1.Y + t * dy;

                float ddx = worldPoint.X - projX;
                float ddy = worldPoint.Y - projY;

                if (ddx * ddx + ddy * ddy <= maxDist2)
                    return w;
            }

            return null;
        }

        private void TryCreateWire((GateVisual gate, Pin pin) start, (GateVisual gate, Pin pin) end)
        {
            if (start.gate == end.gate && start.pin == end.pin)
                return;

            GateVisual fromGate, toGate;
            Pin fromPin, toPin;

            if (start.pin.Direction == PinDirection.Output && end.pin.Direction == PinDirection.Input)
            {
                fromGate = start.gate;
                fromPin = start.pin;
                toGate = end.gate;
                toPin = end.pin;
            }
            else if (start.pin.Direction == PinDirection.Input && end.pin.Direction == PinDirection.Output)
            {
                fromGate = end.gate;
                fromPin = end.pin;
                toGate = start.gate;
                toPin = start.pin;
            }
            else
            {
                return;
            }

            foreach (var w in _wires)
            {
                if (w.ToGate == toGate && w.ToPin == toPin)
                    return;
            }

            _wires.Add(new WireVisual(fromGate, fromPin, toGate, toPin));
        }

        private void RecalculateLogic()
        {
            const int MaxIterations = 8;

            for (int iter = 0; iter < MaxIterations; iter++)
            {
                foreach (var gateVisual in _gates)
                {
                    gateVisual.Model.Evaluate();
                }

                foreach (var w in _wires)
                {
                    w.ToPin.Value = w.FromPin.Value;
                }
            }
        }


        public System.Collections.Generic.List<GateSignalInfo> GetSignalChain(GateVisual target)
        {
            var list = new System.Collections.Generic.List<GateSignalInfo>();
            var visited = new System.Collections.Generic.HashSet<GateVisual>();

            BuildChainRecursive(target, list, visited);

            // мы шли от output к input, разворачиваем, чтобы INPUT были сверху
            list.Reverse();
            return list;
        }

        private void BuildChainRecursive(GateVisual gate,
            System.Collections.Generic.List<GateSignalInfo> list,
            System.Collections.Generic.HashSet<GateVisual> visited)
        {
            if (!visited.Add(gate))
                return;

            // собираем информацию по текущим значениям
            bool? in0 = gate.Model.Inputs.Count > 0 ? gate.Model.Inputs[0].Value : (bool?)null;
            bool? in1 = gate.Model.Inputs.Count > 1 ? gate.Model.Inputs[1].Value : (bool?)null;

            bool outVal;
            if (gate.Model.Outputs.Count > 0)
                outVal = gate.Model.Outputs[0].Value;
            else if (gate.Model.Type == GateType.Output && gate.Model.Inputs.Count > 0)
                outVal = gate.Model.Inputs[0].Value;
            else
                outVal = false;

            list.Add(new GateSignalInfo
            {
                Name = gate.Model.Name,
                Type = gate.Model.Type,
                In0 = in0,
                In1 = in1,
                Out = outVal
            });

            // рекурсивно идём по всем проводам, которые приходят в этот gate
            foreach (var w in _wires)
            {
                if (w.ToGate == gate)
                {
                    BuildChainRecursive(w.FromGate, list, visited);
                }
            }
        }

        // ───────────────────────── отрисовка

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            DrawBackground(g);
            DrawGrid(g);

            var state = g.Save();
            g.TranslateTransform(_pan.X, _pan.Y);
            g.ScaleTransform(_zoom, _zoom);

            DrawWires(g);
            DrawGates(g);
            DrawWirePreview(g);

            g.Restore(state);
        }

        private void DrawBackground(Graphics g)
        {
            using (var brush = new LinearGradientBrush(
                       ClientRectangle,
                       Color.White,
                       Color.FromArgb(245, 245, 245),
                       90f))
            {
                g.FillRectangle(brush, ClientRectangle);
            }
        }

        private void DrawGrid(Graphics g)
        {
            int grid = 20;

            PointF tl = ClientToWorld(new Point(0, 0));
            PointF br = ClientToWorld(new Point(Width, Height));

            int startX = (int)(Math.Floor(tl.X / grid) * grid);
            int endX = (int)(Math.Ceiling(br.X / grid) * grid);

            int startY = (int)(Math.Floor(tl.Y / grid) * grid);
            int endY = (int)(Math.Ceiling(br.Y / grid) * grid);

            using (var pen = new Pen(Color.FromArgb(40, 0, 0, 0), 1f))
            {
                for (int x = startX; x <= endX; x += grid)
                {
                    PointF p1 = WorldToClient(new PointF(x, startY));
                    PointF p2 = WorldToClient(new PointF(x, endY));
                    g.DrawLine(pen, p1, p2);
                }

                for (int y = startY; y <= endY; y += grid)
                {
                    PointF p1 = WorldToClient(new PointF(startX, y));
                    PointF p2 = WorldToClient(new PointF(endX, y));
                    g.DrawLine(pen, p1, p2);
                }
            }
        }

        private void DrawWires(Graphics g)
        {
            foreach (var w in _wires)
            {
                PointF p1 = w.FromGate.GetPinPosition(w.FromPin);
                PointF p2 = w.ToGate.GetPinPosition(w.ToPin);

                bool value = w.FromPin.Value;
                bool isSelected = (w == _selectedWire);

                Color wireColor = value
                    ? (isSelected ? Color.LimeGreen : Color.FromArgb(200, 120, 220, 120))
                    : (isSelected ? Color.DimGray : Color.FromArgb(120, 150, 150, 150));

                using (var pen = new Pen(wireColor, isSelected ? 9f : 6f))
                {
                    float midX = (p1.X + p2.X) / 2f;
                    PointF c1 = new PointF(midX, p1.Y);
                    PointF c2 = new PointF(midX, p2.Y);

                    g.DrawBezier(pen, p1, c1, c2, p2);
                }
            }
        }

        private void DrawWirePreview(Graphics g)
        {
            if (_wireStart == null || _wirePreviewEndWorld == null)
                return;

            var start = _wireStart.Value;
            PointF p1 = start.gate.GetPinPosition(start.pin);
            PointF p2 = _wirePreviewEndWorld.Value;

            using (var pen = new Pen(Color.FromArgb(120, 0, 120, 200), 2f))
            {
                pen.DashStyle = DashStyle.Dash;

                float midX = (p1.X + p2.X) / 2f;
                PointF c1 = new PointF(midX, p1.Y);
                PointF c2 = new PointF(midX, p2.Y);

                g.DrawBezier(pen, p1, c1, c2, p2);
            }
        }

        private void DrawGates(Graphics g)
        {
            foreach (var gate in _gates)
                DrawGate(g, gate);
        }

        private GraphicsPath RoundedRect(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2;

            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();

            return path;
        }

        private Color LerpColor(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));

            int A = (int)(a.A + (b.A - a.A) * t);
            int R = (int)(a.R + (b.R - a.R) * t);
            int G = (int)(a.G + (b.G - a.G) * t);
            int B = (int)(a.B + (b.B - a.B) * t);

            return Color.FromArgb(A, R, G, B);
        }

        private RectangleF GetInputSwitchRect(RectangleF innerRect)
        {
            // Внутри прямоугольника вентиля выделяем зону тумблера
            float w = innerRect.Width * 0.6f;
            float h = innerRect.Height * 0.35f;

            float x = innerRect.X + (innerRect.Width - w) / 2f;
            float y = innerRect.Y + (innerRect.Height - h) / 2f;

            return new RectangleF(x, y, w, h);
        }

        private RectangleF GetInputSwitchRect(GateVisual gate)
        {
            // innerRect — то же, что мы используем в DrawGate
            RectangleF inner = RectangleF.Inflate(gate.Bounds, -10, -10);
            return GetInputSwitchRect(inner);
        }


        private void DrawGate(Graphics g, GateVisual gate)
        {
            var rect = gate.Bounds;
            bool isSelected = (gate == _selectedGate);

            // Плавная подсветка OUTPUT
            Color bgColor = Color.White;

            if (gate.Model.Type == GateType.Output && gate.Model.Inputs.Count > 0)
            {
                Color offColor = Color.FromArgb(255, 240, 240, 240);
                Color onColor = Color.FromArgb(160, 200, 255, 200);

                bgColor = LerpColor(offColor, onColor, gate.OutputGlow);
            }

            using (var bg = new SolidBrush(bgColor))
            using (var pen = new Pen(isSelected ? Color.DeepSkyBlue : Color.Black, isSelected ? 3f : 2f))
            {
                // Тень
                var shadowRect = rect;
                shadowRect.Offset(3, 3);
                using (var shadowBrush = new SolidBrush(Color.FromArgb(40, 0, 0, 0)))
                {
                    g.FillRectangle(shadowBrush, shadowRect);
                }

                // Корпус со скруглением
                using (var path = RoundedRect(rect, 8))
                {
                    g.FillPath(bg, path);
                    g.DrawPath(pen, path);
                }
            }


            // Внутренний отступ, чтобы символ не прилипал к краям
            RectangleF inner = RectangleF.Inflate(rect, -10, -10);

            // Рисуем логический символ (AND/OR/NOT/XOR/...)
            DrawLogicSymbol(g, inner, gate.Model);

            // Дополнительно: текстовое имя маленьким шрифтом в левом верхнем углу
            using (var smallFont = new Font(Font.FontFamily, 7f, FontStyle.Regular))
            {
                string label = gate.Model.Name;
                var size = g.MeasureString(label, smallFont);
                g.DrawString(label, smallFont, Brushes.Gray,
                    rect.X + 4,
                    rect.Y + 4);
            }
                        
            // пины (оставляем как было)
            foreach (var pin in gate.Model.Inputs)
            {
                PointF p = gate.GetPinPosition(pin);
                DrawPin(g, p, pin);
            }

            foreach (var pin in gate.Model.Outputs)
            {
                PointF p = gate.GetPinPosition(pin);
                DrawPin(g, p, pin);
            }
        }

        private void DrawLogicSymbol(Graphics g, RectangleF rect, Gate gateModel)
        {
            using (var pen = new Pen(Color.Black, 2f))
            {
                pen.LineJoin = LineJoin.Round;

                switch (gateModel.Type)
                {
                    case GateType.And:
                    case GateType.Nand:
                        DrawAndSymbol(g, rect, pen);
                        if (gateModel.Type == GateType.Nand)
                            DrawInversionBubble(g, rect, pen);
                        break;

                    case GateType.Or:
                    case GateType.Nor:
                    case GateType.Xor:
                    case GateType.Xnor:
                        DrawOrSymbol(g, rect, pen, gateModel.Type == GateType.Xor || gateModel.Type == GateType.Xnor);
                        if (gateModel.Type == GateType.Nor || gateModel.Type == GateType.Xnor)
                            DrawInversionBubble(g, rect, pen);
                        break;

                    case GateType.Not:
                        DrawNotSymbol(g, rect, pen);
                        break;

                    case GateType.Input:
                        DrawInputSymbol(g, rect, pen, gateModel);
                        break;

                    /*case GateType.Const0:
                    case GateType.Const1:
                        // просто большая цифра 0/1
                        using (var font = new Font(Font.FontFamily, 16f, FontStyle.Bold))
                        {
                            string text = gateModel.Type == GateType.Const0 ? "0" : "1";
                            SizeF size = g.MeasureString(text, font);
                            g.DrawString(text, font, Brushes.Black,
                                rect.X + (rect.Width - size.Width) / 2f,
                                rect.Y + (rect.Height - size.Height) / 2f);
                        }
                        break;*/

                    case GateType.AAndNotB:
                    case GateType.NotAAndB:
                    case GateType.ImplAB:
                    case GateType.ImplBA:
                    /*case GateType.ProjA:
                    case GateType.ProjB:
                        // пока можем показывать короткую текстовую метку,
                        // позже захочешь – нарисуем специальные значки
                        string shortLabel = gateModel.Type.ToString();
                        using (var font = new Font(Font.FontFamily, 8.5f, FontStyle.Bold))
                        {
                            SizeF size = g.MeasureString(shortLabel, font);
                            g.DrawString(shortLabel, font, Brushes.Black,
                                rect.X + (rect.Width - size.Width) / 2f,
                                rect.Y + (rect.Height - size.Height) / 2f);
                        }*/
                        break;
                }
            }
        }

        private void DrawAndSymbol(Graphics g, RectangleF rect, Pen pen)
        {
            // D-образный вентиль AND
            float left = rect.Left;
            float right = rect.Right;
            float top = rect.Top;
            float bottom = rect.Bottom;
            float midX = (left + right) / 2f;
            float radius = (bottom - top) / 2f;

            using (var path = new GraphicsPath())
            {
                path.AddLine(left, top, midX, top);
                path.AddArc(midX - radius, top, radius * 2, bottom - top, 270, 180);
                path.AddLine(midX, bottom, left, bottom);
                path.CloseFigure();

                g.DrawPath(pen, path);
            }
        }

        private void DrawOrSymbol(Graphics g, RectangleF rect, Pen pen, bool isXor)
        {
            // Приближённый символ OR/XOR
            float left = rect.Left;
            float right = rect.Right;
            float top = rect.Top;
            float bottom = rect.Bottom;
            float midY = (top + bottom) / 2f;

            using (var path = new GraphicsPath())
            {
                float ctrlOffsetX = (right - left) * 0.3f;

                // "нос" OR
                path.AddBezier(
                    new PointF(left + ctrlOffsetX, top),
                    new PointF(right - ctrlOffsetX, top),
                    new PointF(right, midY - (bottom - top) * 0.15f),
                    new PointF(right, midY));

                path.AddBezier(
                    new PointF(right, midY),
                    new PointF(right, midY + (bottom - top) * 0.15f),
                    new PointF(right - ctrlOffsetX, bottom),
                    new PointF(left + ctrlOffsetX, bottom));

                // задняя дуга
                path.AddBezier(
                    new PointF(left + ctrlOffsetX, bottom),
                    new PointF(left, midY + (bottom - top) * 0.15f),
                    new PointF(left, midY - (bottom - top) * 0.15f),
                    new PointF(left + ctrlOffsetX, top));

                path.CloseFigure();

                g.DrawPath(pen, path);
            }

            if (isXor)
            {
                // Дополнительная линия для XOR (сзади)
                float offset = 4f;
                using (var path2 = new GraphicsPath())
                {
                    float ctrlOffsetX = (right - left) * 0.3f;

                    path2.AddBezier(
                        new PointF(left + ctrlOffsetX - offset, top),
                        new PointF(left - offset, midY - (bottom - top) * 0.15f),
                        new PointF(left - offset, midY + (bottom - top) * 0.15f),
                        new PointF(left + ctrlOffsetX - offset, bottom));

                    g.DrawPath(pen, path2);
                }
            }
        }

        private void DrawNotSymbol(Graphics g, RectangleF rect, Pen pen)
        {
            // Треугольник NOT + инвертирующий кружок
            PointF p1 = new PointF(rect.Left, rect.Top);
            PointF p2 = new PointF(rect.Left, rect.Bottom);
            PointF p3 = new PointF(rect.Right - 8, (rect.Top + rect.Bottom) / 2f);

            using (var path = new GraphicsPath())
            {
                path.AddPolygon(new[] { p1, p2, p3 });
                g.DrawPath(pen, path);
            }

            // пузырёк инверсии на выходе
            float bubbleRadius = 4f;
            var center = new PointF(rect.Right - 2, (rect.Top + rect.Bottom) / 2f);
            var bubbleRect = new RectangleF(
                center.X - bubbleRadius,
                center.Y - bubbleRadius,
                bubbleRadius * 2,
                bubbleRadius * 2);

            g.DrawEllipse(pen, bubbleRect);
        }

        private void DrawInversionBubble(Graphics g, RectangleF rect, Pen pen)
        {
            float bubbleRadius = 4f;
            var center = new PointF(rect.Right + 2, (rect.Top + rect.Bottom) / 2f);
            var bubbleRect = new RectangleF(
                center.X - bubbleRadius,
                center.Y - bubbleRadius,
                bubbleRadius * 2,
                bubbleRadius * 2);

            g.DrawEllipse(pen, bubbleRect);
        }

        private void DrawInputSymbol(Graphics g, RectangleF rect, Pen pen, Gate gateModel)
        {
            // Рисуем "тумблер" внутри вентиля
            bool value = gateModel.Outputs.Count > 0 && gateModel.Outputs[0].Value;

            RectangleF switchRect = GetInputSwitchRect(rect);

            // фон тумблера
            using (var bg = new SolidBrush(Color.FromArgb(235, 235, 235)))
            using (var border = new Pen(Color.Gray, 1.5f))
            {
                var path = RoundedRect(switchRect, 6);
                g.FillPath(bg, path);
                g.DrawPath(border, path);
                path.Dispose();
            }

            // сам "ползунок" (кнопка)
            float knobMargin = 3f;
            float knobWidth = (switchRect.Width / 2f) - knobMargin;
            float knobHeight = switchRect.Height - knobMargin * 2;

            float knobX = value
                ? switchRect.Left + switchRect.Width / 2f + knobMargin / 2f  // справа (ON)
                : switchRect.Left + knobMargin;                              // слева (OFF);

            float knobY = switchRect.Top + knobMargin;

            var knobRect = new RectangleF(knobX, knobY, knobWidth, knobHeight);

            Color knobColor = value
                ? Color.FromArgb(160, 80, 200, 80)   // зелёный (ON)
                : Color.FromArgb(180, 200, 80, 80);  // красный (OFF)

            using (var knobBrush = new SolidBrush(knobColor))
            using (var knobBorder = new Pen(Color.FromArgb(120, 60, 60, 60), 1f))
            {
                var path = RoundedRect(knobRect, 5);
                g.FillPath(knobBrush, path);
                g.DrawPath(knobBorder, path);
                path.Dispose();
            }

            // Небольшая подпись "0"/"1" по центру
            using (var font = new Font(Font.FontFamily, 7.5f, FontStyle.Bold))
            {
                string text = value ? "1" : "0";
                SizeF size = g.MeasureString(text, font);
                var textPos = new PointF(
                    switchRect.X + (switchRect.Width - size.Width) / 2f,
                    switchRect.Y + (switchRect.Height - size.Height) / 2f);

                g.DrawString(text, font, Brushes.Black, textPos);
            }
        }

        private void DrawPin(Graphics g, PointF center, Pin pin)
        {
            float r = PinRadius;

            var rect = new RectangleF(
                center.X - r,
                center.Y - r,
                r * 2,
                r * 2);

            bool isOutput = pin.Direction == PinDirection.Output;
            bool isActive = pin.Value;

            Color fillColor;

            if (isOutput)
            {
                fillColor = isActive
                    ? Color.FromArgb(120, 220, 120)
                    : Color.FromArgb(200, 230, 200);
            }
            else
            {
                fillColor = Color.FromArgb(245, 245, 245);
            }

            using (var brush = new SolidBrush(fillColor))
            using (var pen = new Pen(Color.Black, 1f))
            {
                g.FillEllipse(brush, rect);
                g.DrawEllipse(pen, rect);
            }
        }

        private GateType ParseGateType(string name)
        {
            switch (name.ToUpperInvariant())
            {
                case "INPUT": return GateType.Input;
                case "OUTPUT": return GateType.Output;

                case "AND": return GateType.And;
                case "OR": return GateType.Or;
                case "NOT": return GateType.Not;
                case "XOR": return GateType.Xor;
                case "XNOR": return GateType.Xnor;
                case "NAND": return GateType.Nand;
                case "NOR": return GateType.Nor;

                case "A_AND_NOT_B": return GateType.AAndNotB;
                case "NOT_A_AND_B": return GateType.NotAAndB;
                case "IMPL_AB": return GateType.ImplAB;
                case "IMPL_BA": return GateType.ImplBA;

                //case "PROJ_A": return GateType.ProjA;
                //case "PROJ_B": return GateType.ProjB;

                //case "CONST0": return GateType.Const0;
                //case "CONST1": return GateType.Const1;

                default:
                    return GateType.And;
            }
        }

        private void ToggleInputGate(GateVisual gate)
        {
            if (gate == null) return;
            if (gate.Model.Type != GateType.Input) return;
            if (gate.Model.Outputs.Count == 0) return;

            // первый выходной пин INPUT-а хранит его состояние
            var pin = gate.Model.Outputs[0];
            pin.Value = !pin.Value;

            // здесь вызываем пересчёт схемы
            // если твой метод называется иначе – подставь его
            RecalculateLogic();

            Invalidate();
        }

        // Публичный метод: установить значение входного вентиля из инспектора
        public void SetInputValue(GateVisual gate, bool value)
        {
            if (gate == null) return;
            if (gate.Model.Type != GateType.Input) return;
            if (gate.Model.Outputs.Count == 0) return;

            gate.Model.Outputs[0].Value = value;

            RecalculateLogic();
            Invalidate();
        }

    }
}
