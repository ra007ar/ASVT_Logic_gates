using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Моделирование_логических_вентилей.Core
{
    public enum GateType
    {
        Input,
        Output,

        // базовые
        And,
        Or,
        Not,
        Xor,
        Xnor,
        Nand,
        Nor,

        // специальные
        AAndNotB,
        NotAAndB,
        ImplAB,
        ImplBA,

        /*// проекции
        ProjA,
        ProjB,

        // константы
        Const0,
        Const1*/
    }

    public enum PinDirection
    {
        Input,
        Output
    }
    public class Pin
    {
        public Guid Id { get; } = Guid.NewGuid();

        public PinDirection Direction { get; }
        public string Name { get; }
        public bool Value { get; set; }

        public int Index { get; }

        public Pin(PinDirection direction, string name, int index)
        {
            Direction = direction;
            Name = name;
            Index = index;
        }
    }

    public class Gate
    {
        public Guid Id { get; } = Guid.NewGuid();

        public GateType Type { get; }

        // Имя вентиля (можно будет редактировать в инспекторе)
        public string Name { get; set; }

        // ➜ НОВОЕ СВОЙСТВО ДЛЯ ИНСПЕКТОРА
        public string LabelSuffix { get; set; } = "";

        public IReadOnlyList<Pin> Inputs => _inputs;
        public IReadOnlyList<Pin> Outputs => _outputs;

        private readonly List<Pin> _inputs = new List<Pin>();
        private readonly List<Pin> _outputs = new List<Pin>();

        public Gate(GateType type, string name = null)
        {
            Type = type;
            Name = name ?? type.ToString().ToUpperInvariant();

            InitializePins();
        }

        private void InitializePins()
        {
            switch (Type)
            {
                case GateType.Input:
                    _outputs.Add(new Pin(PinDirection.Output, "Out", 0));
                    break;

                case GateType.Output:
                    _inputs.Add(new Pin(PinDirection.Input, "In", 0));
                    break;

                case GateType.Not:
                    _inputs.Add(new Pin(PinDirection.Input, "A", 0));
                    _outputs.Add(new Pin(PinDirection.Output, "Y", 0));
                    break;

                // Все двувходовые вентили: AND, OR, XOR, XNOR, NAND, NOR,
                // спец. (A_AND_NOT_B, NOT_A_AND_B, импликации, проекции)
                case GateType.And:
                case GateType.Or:
                case GateType.Xor:
                case GateType.Xnor:
                case GateType.Nand:
                case GateType.Nor:
                case GateType.AAndNotB:
                case GateType.NotAAndB:
                case GateType.ImplAB:
                case GateType.ImplBA:
                //case GateType.ProjA:
                //case GateType.ProjB:
                    _inputs.Add(new Pin(PinDirection.Input, "A", 0));
                    _inputs.Add(new Pin(PinDirection.Input, "B", 1));
                    _outputs.Add(new Pin(PinDirection.Output, "Y", 0));
                    break;

                /*// константы: только выход
                case GateType.Const0:
                case GateType.Const1:
                    _outputs.Add(new Pin(PinDirection.Output, "Y", 0));
                    break;*/
            }
        }


        public void Evaluate()
        {
            bool A = Inputs.Count > 0 ? Inputs[0].Value : false;
            bool B = Inputs.Count > 1 ? Inputs[1].Value : false;

            switch (Type)
            {
                case GateType.Input:
                    // значение задаётся пользователем (тумблером),
                    // Evaluate ничего не меняет
                    break;

                case GateType.Output:
                    // просто пробрасываем первый вход на «выход»,
                    // чтобы можно было смотреть значение
                    if (Inputs.Count > 0 && Outputs.Count > 0)
                        Outputs[0].Value = Inputs[0].Value;
                    break;

                case GateType.Not:
                    if (Outputs.Count > 0)
                        Outputs[0].Value = !A;
                    break;

                case GateType.And:
                    if (Outputs.Count > 0)
                        Outputs[0].Value = A && B;
                    break;

                case GateType.Or:
                    if (Outputs.Count > 0)
                        Outputs[0].Value = A || B;
                    break;

                case GateType.Xor:
                    if (Outputs.Count > 0)
                        Outputs[0].Value = A ^ B;
                    break;

                case GateType.Xnor:
                    if (Outputs.Count > 0)
                        Outputs[0].Value = !(A ^ B);
                    break;

                case GateType.Nand:
                    if (Outputs.Count > 0)
                        Outputs[0].Value = !(A && B);
                    break;

                case GateType.Nor:
                    if (Outputs.Count > 0)
                        Outputs[0].Value = !(A || B);
                    break;

                // спец. вентили
                case GateType.AAndNotB:
                    if (Outputs.Count > 0)
                        Outputs[0].Value = A && !B;  // A ∧ ¬B
                    break;

                case GateType.NotAAndB:
                    if (Outputs.Count > 0)
                        Outputs[0].Value = !A && B;  // ¬A ∧ B
                    break;

                case GateType.ImplAB:
                    if (Outputs.Count > 0)
                        Outputs[0].Value = !A || B;  // A → B = ¬A ∨ B
                    break;

                case GateType.ImplBA:
                    if (Outputs.Count > 0)
                        Outputs[0].Value = !B || A;  // B → A = ¬B ∨ A
                    break;

                /*// проекции
                case GateType.ProjA:
                    if (Outputs.Count > 0)
                        Outputs[0].Value = A;        // выдаём A
                    break;

                case GateType.ProjB:
                    if (Outputs.Count > 0)
                        Outputs[0].Value = B;        // выдаём B
                    break;

                // константы
                case GateType.Const0:
                    if (Outputs.Count > 0)
                        Outputs[0].Value = false;
                    break;

                case GateType.Const1:
                    if (Outputs.Count > 0)
                        Outputs[0].Value = true;
                    break;*/
            }
        }
    }
}


