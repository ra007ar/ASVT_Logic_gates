using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Моделирование_логических_вентилей.Core;


namespace Моделирование_логических_вентилей.UI
{
    public partial class MainForm : Form
    {
        // Левый сайдбар
        private Panel _sidebarPanel;
        private FlowLayoutPanel _sidebarContent;

        // Канвас
        private CanvasControl _canvas;

        // Правый инспектор
        private Panel _inspectorPanel;
        private Label _gateTypeCaption;
        private Label _gateTypeValue;

        private Label _descriptionCaption;
        private TextBox _descriptionTextBox;

        private Label _truthTableCaption;
        private DataGridView _truthTableGrid;

        // НОВОЕ: таблица цепочки сигналов
        private Label _signalPathCaption;
        private DataGridView _signalPathGrid;

        private Label _inputValueCaption;
        private RadioButton _inputFalseRadio;
        private RadioButton _inputTrueRadio;
        private Panel _inputValuePanel;

        // Текущий инспектируемый вентиль
        private GateVisual _inspectedGate;

        // Нижние кнопки инспектора
        private Button _btnClearAll;
        private Button _btnSaveScheme;
        private Button _btnLoadScheme;


        public MainForm()
        {
            Text = "Моделирование логических вентилей";
            // желаемый стартовый размер окна
            Size = new Size(1800, 900);
            MinimumSize = new Size(1200, 650);
            StartPosition = FormStartPosition.CenterScreen;

            InitializeLayout();   // ← обязательно должна вызываться
        }

        private void InitializeLayout()
        {
            SuspendLayout();
            

            // ───────────────────── ЛЕВАЯ ПАНЕЛЬ ─────────────────────
            _sidebarPanel = new Panel
            {
                Dock = DockStyle.Left,
                Width = 260,
                BackColor = Color.FromArgb(245, 247, 250)
            };
            Controls.Add(_sidebarPanel);

            var header = new Label
            {
                Text = "Элементы",
                Dock = DockStyle.Top,
                Height = 52,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                Padding = new Padding(16, 0, 0, 0)
            };
            _sidebarPanel.Controls.Add(header);

            _sidebarContent = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(12, 8, 12, 12),
                BackColor = Color.FromArgb(245, 247, 250)
            };
            _sidebarPanel.Controls.Add(_sidebarContent);
            _sidebarContent.BringToFront();

            // ───────────────────── ПРАВАЯ ПАНЕЛЬ (ИНСПЕКТОР) ─────────────────────
            _inspectorPanel = new Panel
            {
                Dock = DockStyle.Right,
                Width = 360,
                BackColor = Color.FromArgb(248, 249, 252),
                Padding = new Padding(10, 10, 10, 10)
            };
            Controls.Add(_inspectorPanel);

            // ───────────────────── КНОПКИ ВНИЗУ ИНСПЕКТОРА ─────────────────────
            var bottomButtonsPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 40,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 4, 0, 0),
                Margin = new Padding(0)
            };

            _btnClearAll = new Button
            {
                Text = "Очистить все",
                AutoSize = true,
                Margin = new Padding(3, 0, 3, 0)
            };

            _btnSaveScheme = new Button
            {
                Text = "Сохранить",
                AutoSize = true,
                Margin = new Padding(3, 0, 3, 0)
            };

            _btnLoadScheme = new Button
            {
                Text = "Загрузить",
                AutoSize = true,
                Margin = new Padding(3, 0, 3, 0)
            };

            _btnClearAll.Click += BtnClearAll_Click;
            _btnSaveScheme.Click += BtnSaveScheme_Click;
            _btnLoadScheme.Click += BtnLoadScheme_Click;

            bottomButtonsPanel.Controls.Add(_btnClearAll);
            bottomButtonsPanel.Controls.Add(_btnSaveScheme);
            bottomButtonsPanel.Controls.Add(_btnLoadScheme);

            // добавляем кнопку-панель вниз инспектора
            _inspectorPanel.Controls.Add(bottomButtonsPanel);

            // Используем TableLayoutPanel для аккуратного расположения
            var inspLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 8,
                AutoSize = true
            };
            inspLayout.RowStyles.Clear();
            for (int i = 0; i < 8; i++)
            {
                inspLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }
            _inspectorPanel.Controls.Add(inspLayout);

            // Gate Type
            _gateTypeCaption = new Label
            {
                Text = "Тип элемента",
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                Dock = DockStyle.Top,
                Height = 18
            };
            _gateTypeValue = new Label
            {
                Text = "-",
                Font = new Font("Segoe UI", 10, FontStyle.Regular),
                Dock = DockStyle.Top,
                Height = 24
            };

            var gateTypePanel = new Panel { Dock = DockStyle.Top, Height = 42 };
            gateTypePanel.Controls.Add(_gateTypeValue);
            gateTypePanel.Controls.Add(_gateTypeCaption);
            _gateTypeValue.Top = _gateTypeCaption.Bottom;

            // Description
            _descriptionCaption = new Label
            {
                Text = "Описание",
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                Dock = DockStyle.Top,
                Height = 18
            };
            _descriptionTextBox = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = _inspectorPanel.BackColor,
                Dock = DockStyle.Fill,
                Height = 60
            };
            var descPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 80
            };
            descPanel.Controls.Add(_descriptionTextBox);
            descPanel.Controls.Add(_descriptionCaption);
            _descriptionTextBox.Top = _descriptionCaption.Bottom + 2;

            // Truth table (уже есть)
            _truthTableCaption = new Label
            {
                Text = "Таблица истинности",
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                Dock = DockStyle.Top,
                Height = 18
            };
            _truthTableGrid = new DataGridView
            {
                Dock = DockStyle.Top,
                Height = 150,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToResizeColumns = false,
                RowHeadersVisible = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            _truthTableGrid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _truthTableGrid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _truthTableGrid.CellFormatting += TruthTableGrid_CellFormatting;

            var ttPanel = new Panel { Dock = DockStyle.Top, Height = 170 };
            ttPanel.Controls.Add(_truthTableGrid);
            ttPanel.Controls.Add(_truthTableCaption);
            _truthTableGrid.Top = _truthTableCaption.Bottom + 2;

            // НОВОЕ: таблица цепочки сигналов
            _signalPathCaption = new Label
            {
                Text = "Цепочка сигналов (INPUT → ... → OUTPUT)",
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                Dock = DockStyle.Top,
                Height = 18
            };
            _signalPathGrid = new DataGridView
            {
                Dock = DockStyle.Top,
                Height = 150,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToResizeColumns = false,
                RowHeadersVisible = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            _signalPathGrid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _signalPathGrid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            var pathPanel = new Panel { Dock = DockStyle.Top, Height = 170 };
            pathPanel.Controls.Add(_signalPathGrid);
            pathPanel.Controls.Add(_signalPathCaption);
            _signalPathGrid.Top = _signalPathCaption.Bottom + 2;

            // добавляем блоки в инспектор
            inspLayout.Controls.Add(gateTypePanel);
            inspLayout.Controls.Add(descPanel);
            inspLayout.Controls.Add(ttPanel);        // уже было
            inspLayout.Controls.Add(pathPanel);      // НОВОЕ
            inspLayout.Controls.Add(_inputValuePanel);

            // Input value (для INPUT)
            _inputValueCaption = new Label
            {
                Text = "Значение входа",
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                Dock = DockStyle.Top,
                Height = 18
            };
            _inputFalseRadio = new RadioButton
            {
                Text = "0 (False)",
                AutoSize = true,
                Left = 0,
                Top = 22
            };
            _inputTrueRadio = new RadioButton
            {
                Text = "1 (True)",
                AutoSize = true,
                Left = 100,
                Top = 22
            };
            _inputFalseRadio.CheckedChanged += InputRadio_CheckedChanged;
            _inputTrueRadio.CheckedChanged += InputRadio_CheckedChanged;

            _inputValuePanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 50,
                Visible = false
            };
            _inputValuePanel.Controls.Add(_inputTrueRadio);
            _inputValuePanel.Controls.Add(_inputFalseRadio);
            _inputValuePanel.Controls.Add(_inputValueCaption);

            // добавляем блоки в инспектор
            inspLayout.Controls.Add(gateTypePanel);
            inspLayout.Controls.Add(descPanel);
            inspLayout.Controls.Add(ttPanel);
            inspLayout.Controls.Add(_inputValuePanel);

            // ───────────────────── Сайдбарные карточки ─────────────────────
            AddGroupHeader("ВХОД / ВЫХОД");
            AddGateCard("Input", "Вход", "Источник входного сигнала (0/1)",
                Color.FromArgb(80, 200, 120), Color.FromArgb(230, 255, 240));

            AddGateCard("Output", "Выход", "Отображает итоговое значение сигнала",
                Color.FromArgb(70, 140, 230), Color.FromArgb(230, 240, 255));

            AddGroupHeader("БАЗОВЫЕ ВЕНТИЛИ");
            AddGateCard("AND", "AND (И)", "Результат 1, когда все входы равны 1",
                Color.FromArgb(184, 84, 212), Color.FromArgb(245, 230, 255));

            AddGateCard("OR", "OR (ИЛИ)", "Результат 1, когда хотя бы один вход 1",
                Color.FromArgb(255, 163, 72), Color.FromArgb(255, 243, 224));

            AddGateCard("NOT", "NOT (НЕ)", "Инвертирует входной сигнал",
                Color.FromArgb(240, 86, 86), Color.FromArgb(255, 235, 235));

            AddGroupHeader("ПРОДВИНУТЫЕ ВЕНТИЛИ");
            AddGateCard("XOR", "XOR", "1, когда входы различаются",
                Color.FromArgb(244, 67, 98), Color.FromArgb(255, 235, 241));
            AddGateCard("XNOR", "XNOR", "1, когда входы равны",
                Color.FromArgb(142, 36, 170), Color.FromArgb(243, 229, 245));
            AddGateCard("NAND", "NAND (НЕ-И)", "Инверсия результата AND",
                Color.FromArgb(76, 175, 80), Color.FromArgb(232, 245, 233));
            AddGateCard("NOR", "NOR (НЕ-ИЛИ)", "Инверсия результата OR",
                Color.FromArgb(3, 169, 244), Color.FromArgb(227, 242, 253));

            AddGroupHeader("СПЕЦИАЛЬНЫЕ ВЕНТИЛИ");
            AddGateCard("A_AND_NOT_B", "A ∧ ¬B", "1, когда A = 1 и B = 0",
                Color.FromArgb(0, 188, 212), Color.FromArgb(224, 247, 250));
            AddGateCard("NOT_A_AND_B", "¬A ∧ B", "1, когда A = 0 и B = 1",
                Color.FromArgb(121, 85, 72), Color.FromArgb(239, 235, 233));
            AddGateCard("IMPL_AB", "A → B", "Импликация A в B",
                Color.FromArgb(255, 193, 7), Color.FromArgb(255, 249, 196));
            AddGateCard("IMPL_BA", "B → A", "Импликация B в A",
                Color.FromArgb(158, 158, 158), Color.FromArgb(250, 250, 250));

            /*AddGroupHeader("ПРОЕКЦИИ");
            AddGateCard("PROJ_A", "proj A", "Возвращает только вход A",
                Color.FromArgb(171, 71, 188), Color.FromArgb(243, 229, 245));
            AddGateCard("PROJ_B", "proj B", "Возвращает только вход B",
                Color.FromArgb(63, 81, 181), Color.FromArgb(232, 234, 246));

            AddGroupHeader("КОНСТАНТЫ");
            AddGateCard("CONST0", "CONST 0", "Постоянный 0 (FALSE)",
                Color.FromArgb(55, 71, 79), Color.FromArgb(236, 239, 241));
            AddGateCard("CONST1", "CONST 1", "Постоянный 1 (TRUE)",
                Color.FromArgb(255, 255, 255), Color.FromArgb(245, 245, 245));*/

            // ───────────────────── КАНВАС ─────────────────────
            _canvas = new CanvasControl
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                AllowDrop = true
            };
            _canvas.DragEnter += Canvas_DragEnter;
            _canvas.DragDrop += Canvas_DragDrop;

            // ПКМ по вентилю → обновить инспектор
            _canvas.GateRightClicked += Canvas_GateRightClicked;

            Controls.Add(_canvas);
            _canvas.BringToFront();

            ResumeLayout();
        }

        // ───────────────────── Сайдбарные карточки ─────────────────────

        private void AddGroupHeader(string text)
        {
            var label = new Label
            {
                AutoSize = false,
                Width = _sidebarContent.ClientSize.Width - 24,
                Height = 26,
                Text = text.ToUpperInvariant(),
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                ForeColor = Color.FromArgb(130, 140, 160),
                Margin = new Padding(0, 10, 0, 4),
                Padding = new Padding(2, 6, 0, 0)
            };

            _sidebarContent.Controls.Add(label);
        }

        private void AddGateCard(string gateKey, string title, string description,
                         Color iconColor, Color badgeColor)
        {
            const int CardHeight = 70; // одна высота для всех карточек

            // сама карточка
            var card = new Panel
            {
                Width = _sidebarContent.ClientSize.Width - 24,
                Height = CardHeight,                 // фиксированная высота
                AutoSize = false,                    // НЕТ авторазмера
                BackColor = Color.White,
                Margin = new Padding(0, 6, 0, 0),
                Padding = new Padding(8, 6, 8, 6),
                Cursor = Cursors.Hand,
                Tag = gateKey
            };

            // иконка слева
            var icon = new Panel
            {
                Size = new Size(24, 24),
                BackColor = badgeColor,
                Location = new Point(4, 8)          // чуть отступили сверху
            };
            icon.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var brush = new SolidBrush(iconColor))
                {
                    var rect = new Rectangle(3, 3, icon.Width - 6, icon.Height - 6);
                    g.FillEllipse(brush, rect);
                }
            };

            // заголовок
            var titleLabel = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                ForeColor = Color.FromArgb(40, 40, 50),
                AutoSize = true,
                Location = new Point(icon.Right + 8, 6)
            };

            // описание
            var descLabel = new Label
            {
                Text = description,
                Font = new Font("Segoe UI", 8, FontStyle.Regular),
                ForeColor = Color.FromArgb(110, 115, 130),
                AutoSize = true,
                MaximumSize = new Size(card.Width - icon.Right - 16, 0),
                Location = new Point(icon.Right + 8, titleLabel.Bottom + 2)
            };

            card.Controls.Add(icon);
            card.Controls.Add(titleLabel);
            card.Controls.Add(descLabel);

            foreach (Control ctl in new Control[] { card, icon, titleLabel, descLabel })
            {
                ctl.Tag = gateKey;
                ctl.MouseDown += GateCard_MouseDown;
            }

            _sidebarContent.Controls.Add(card);
        }

        private void GateCard_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (sender is Control ctrl)
            {
                string gateKey = ctrl.Tag as string ?? ctrl.Parent?.Tag as string;
                if (string.IsNullOrEmpty(gateKey)) return;

                DoDragDrop(gateKey, DragDropEffects.Copy);
            }
        }

        // ───────────────────── Drag&Drop на канвас ─────────────────────

        private void Canvas_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(typeof(string)))
                e.Effect = DragDropEffects.Copy;
        }

        private void Canvas_DragDrop(object sender, DragEventArgs e)
        {
            string name = (string)e.Data.GetData(typeof(string));
            Point pos = _canvas.PointToClient(new Point(e.X, e.Y));
            _canvas.AddGateAt(name, pos);
        }

        // ───────────────────── Инспектор: заполнение ─────────────────────

        private void Canvas_GateRightClicked(GateVisual gateVisual)
        {
            _inspectedGate = gateVisual;
            var model = gateVisual.Model;

            _gateTypeValue.Text = model.Type.ToString().ToUpperInvariant();
            _descriptionTextBox.Text = GetDescriptionForType(model.Type);

            // первая таблица (локальная)
            _truthTableCaption.Text = $"Таблица истинности: {model.Name}";
            DataTable table = BuildTruthTable(model.Type, model.Inputs.Count);
            _truthTableGrid.DataSource = table;

            // вторая таблица – цепочка сигналов
            _signalPathGrid.DataSource = null;

            if (model.Type == GateType.Output)
            {
                var chain = _canvas.GetSignalChain(gateVisual);

                var dt = new DataTable();
                dt.Columns.Add("№", typeof(int));
                dt.Columns.Add("Элемент", typeof(string));
                dt.Columns.Add("Тип", typeof(string));
                dt.Columns.Add("In0", typeof(string));
                dt.Columns.Add("In1", typeof(string));
                dt.Columns.Add("Out", typeof(string));

                for (int i = 0; i < chain.Count; i++)
                {
                    var c = chain[i];
                    dt.Rows.Add(
                        i + 1,
                        c.Name,
                        c.Type.ToString(),
                        c.In0.HasValue ? (c.In0.Value ? "1" : "0") : "",
                        c.In1.HasValue ? (c.In1.Value ? "1" : "0") : "",
                        c.Out ? "1" : "0");
                }

                _signalPathGrid.DataSource = dt;

                _signalPathGrid.Columns["№"].Width = 30;
                _signalPathGrid.Columns["Элемент"].Width = 80;
                _signalPathGrid.Columns["Тип"].Width = 70;
                _signalPathGrid.Columns["In0"].Width = 40;
                _signalPathGrid.Columns["In1"].Width = 40;
                _signalPathGrid.Columns["Out"].Width = 40;

                _signalPathGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            }

            // блок управления INPUT
            if (model.Type == GateType.Input && model.Outputs.Count > 0)
            {
                bool val = model.Outputs[0].Value;
                _inputFalseRadio.Checked = !val;
                _inputTrueRadio.Checked = val;
                _inputValuePanel.Visible = true;
            }
            else
            {
                _inputValuePanel.Visible = false;
            }
        }

        private string GetDescriptionForType(GateType type)
        {
            switch (type)
            {
                case GateType.Input: return "Вход — задаёт логическое значение (0/1). Используется как источник сигнала.";
                case GateType.Output: return "Выход — отображает итоговый сигнал, приходящий на его вход.";
                case GateType.And: return "AND: Out = 1, если ВСЕ входы равны 1.";
                case GateType.Or: return "OR: Out = 1, если хотя бы один вход равен 1.";
                case GateType.Not: return "NOT: Out = противоположное значение входа.";
                case GateType.Xor: return "XOR: Out = 1, если входы различаются.";
                case GateType.Xnor: return "XNOR: Out = 1, если входы равны.";
                case GateType.Nand: return "NAND: инверсия AND, Out = ¬(A ∧ B).";
                case GateType.Nor: return "NOR: инверсия OR, Out = ¬(A ∨ B).";
                case GateType.AAndNotB: return "A ∧ ¬B: 1, когда A = 1 и B = 0.";
                case GateType.NotAAndB: return "¬A ∧ B: 1, когда A = 0 и B = 1.";
                case GateType.ImplAB: return "Импликация A → B: ложна только если A = 1, B = 0.";
                case GateType.ImplBA: return "Импликация B → A: ложна только если B = 1, A = 0.";
                //case GateType.ProjA: return "Проекция A: Out = A.";
                //case GateType.ProjB: return "Проекция B: Out = B.";
                //case GateType.Const0: return "Константа 0: всегда выдаёт 0.";
                //case GateType.Const1: return "Константа 1: всегда выдаёт 1.";
                default: return "";
            }
        }

        // ───────────────────── Построение truth table ─────────────────────

        private void TruthTableGrid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (_truthTableGrid.Columns[e.ColumnIndex].Name == "Out")
            {
                if (e.Value is int v)
                {
                    if (v == 1)
                    {
                        e.CellStyle.BackColor = Color.FromArgb(210, 245, 220);
                        e.CellStyle.ForeColor = Color.Black;
                    }
                    else
                    {
                        e.CellStyle.BackColor = Color.FromArgb(250, 220, 220);
                        e.CellStyle.ForeColor = Color.Black;
                    }
                }
            }
        }

        private DataTable BuildTruthTable(GateType type, int inputCountFromModel)
        {
            var table = new DataTable();

            if (type == GateType.Input)
            {
                table.Columns.Add("A", typeof(int));
                table.Columns.Add("Out", typeof(int));
                table.Rows.Add(0, 0);
                table.Rows.Add(1, 1);
                return table;
            }

            /*if (type == GateType.Const0 || type == GateType.Const1)
            {
                table.Columns.Add("Out", typeof(int));
                table.Rows.Add(type == GateType.Const1 ? 1 : 0);
                return table;
            }*/

            int inputCount = inputCountFromModel;
            if (inputCount <= 0) inputCount = 1;
            if (inputCount > 2) inputCount = 2;

            for (int i = 0; i < inputCount; i++)
                table.Columns.Add("In" + i, typeof(int));

            var outColumn = table.Columns.Add("Out", typeof(int));
            outColumn.ColumnName = "Out";

            int rows = 1 << inputCount;

            for (int mask = 0; mask < rows; mask++)
            {
                bool[] inputs = new bool[inputCount];
                for (int i = 0; i < inputCount; i++)
                    inputs[i] = ((mask >> i) & 1) == 1;

                bool outVal = EvaluateGateForTruthTable(type, inputs);

                var row = table.NewRow();
                for (int i = 0; i < inputCount; i++)
                    row["In" + i] = inputs[i] ? 1 : 0;
                row["Out"] = outVal ? 1 : 0;

                table.Rows.Add(row);
            }

            return table;
        }

        private bool EvaluateGateForTruthTable(GateType type, bool[] ins)
        {
            bool A = ins.Length > 0 && ins[0];
            bool B = ins.Length > 1 && ins[1];

            switch (type)
            {
                case GateType.Output:
                    return A;

                case GateType.Not: return !A;
                case GateType.And: return A && B;
                case GateType.Or: return A || B;
                case GateType.Xor: return A ^ B;
                case GateType.Xnor: return !(A ^ B);
                case GateType.Nand: return !(A && B);
                case GateType.Nor: return !(A || B);

                case GateType.AAndNotB: return A && !B;
                case GateType.NotAAndB: return !A && B;
                case GateType.ImplAB: return !A || B;
                case GateType.ImplBA: return !B || A;
                //case GateType.ProjA: return A;
                //case GateType.ProjB: return B;

                //case GateType.Const0: return false;
                //case GateType.Const1: return true;

                default: return false;
            }
        }

        // ───────────────────── Обработчики инспектора ─────────────────────

        private void InputRadio_CheckedChanged(object sender, EventArgs e)
        {
            if (_inspectedGate == null) return;
            if (_inspectedGate.Model.Type != GateType.Input) return;

            bool val = _inputTrueRadio.Checked;
            _canvas.SetInputValue(_inspectedGate, val);
        }

        private void BtnClearAll_Click(object sender, EventArgs e)
        {
            _canvas.ClearAll();

            _inspectedGate = null;
            _gateTypeValue.Text = "-";
            _descriptionTextBox.Clear();
            _truthTableGrid.DataSource = null;
            _inputValuePanel.Visible = false;
        }

        private void BtnSaveScheme_Click(object sender, EventArgs e)
        {
            using (var dlg = new SaveFileDialog())
            {
                dlg.Title = "Сохранить схему";
                dlg.Filter = "JSON файл (*.json)|*.json|Все файлы (*.*)|*.*";

                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _canvas.SaveToFile(dlg.FileName);
                }
            }
        }

        private void BtnLoadScheme_Click(object sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "Загрузить схему";
                dlg.Filter = "JSON файл (*.json)|*.json|Все файлы (*.*)|*.*";

                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _canvas.LoadFromFile(dlg.FileName);
                }
            }
        }

    }
}
