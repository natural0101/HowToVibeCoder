using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    public sealed partial class Floor3Wayfinding
    {
        private readonly Material[] _bands = new Material[3];
        private readonly Color[] _lastBand = new Color[3];
        private Material _bus;
        private int _busState = -1;

        // The shared paper texture is an NDA from the security floor.
        // Set the fintech sheets with the same atlas as the room directory.
        private void SettlementForms()
        {
            foreach (int side in new[] { -1, 1 })
            {
                var page = Node(transform, "Exchange docket", new(side * 3 + .0304f, 1.1514f, -21.922f));
                page.localRotation = Quaternion.Euler(90, 180, 0);
                page.localScale = Vector3.one * .1f;
                void Row(float x, float y, float width, float height, string a, string b, string c)
                {
                    var line = Node(page, "Print", Vector3.up * y);
                    string Ink(string text) => "<color=#192932>" + text + "</color>";
                    Letter(line, x, width, height, Stop.None, Ink(a), Ink(b), Ink(c));
                }
                Row(-.35f, .750f, 1.98f, .205f, "РАСЧЁТНЫЙ АКТ", "SETTLEMENT", "结算单");
                string number = side < 0 ? "03 / A" : "03 / B";
                Row(1.043f, .750f, .568f, .154f, number, number, number);
                Plate(page, new Vector3(0, .512f, -.002f), 2.69f, .022f, .002f, _trim);
                if (side < 0)
                {
                    Row(0, .268f, 2.68f, .177f, "Фиксированная выплата", "Fixed payout", "固定结算");
                    Row(0, -.076f, 2.68f, .14f, "Курс не влияет на сумму", "Independent of the rate", "金额不受汇率影响");
                }
                else
                {
                    Row(0, .268f, 2.68f, .177f, "Рыночная выплата", "Market payout", "市价结算");
                    Row(0, -.076f, 2.68f, .14f, "Сверь сумму до подписи", "Check the quote first", "签署前核对金额");
                }
                Row(-.937f, -.733f, .806f, .157f, "Подпись", "Signature", "签名");
                Plate(page, new Vector3(.479f, -.846f, -.002f), 1.664f, .013f, .002f, _ink);
            }
        }

        // Section through the computing hall as viewed from the north aisle.
        // The middle branch serves two rows. All four branches of the wall
        // diagram use the same live colours as their physical fan rings.
        private void CoolingGallery()
        {
            if (!_floor.EntryAnchor) return;
            var panel = Node(transform, "Computation gallery", new Vector3(16, 1.764f, 23.8f));
            var p = new ArchitecturalProfiles();
            var porcelain = Finish(new Color32(209, 211, 199, 255), true);
            var black = Finish(new Color32(10, 17, 24, 255), false);
            var rail = Finish(new Color32(117, 129, 143, 255), true);
            var diffuser = Finish(new Color(1.7f, 1.38f, 1.01f), false);
            _bus = Finish(Ivory, false);
            for (int i = 0; i < 3; ++i) _bands[i] = Finish(Ivory, false);

            // Stand-offs on basalt, isolated from the existing handrail.
            foreach (float x in new[] { -5f, -3f, -1f, 1f, 3f, 5f })
                p.Panel(_shell, new(x, 0, .033f), new(.21f, 1.014f, .069f), .031f, .008f);
            p.Panel(rail, new(0, 0, -.014f), new(11.624f, 1.198f, .068f), .122f, .016f);
            p.Panel(_trim, new(0, 0, -.05f), new(11.558f, 1.131f, .019f), .097f, .006f);
            p.Panel(_ink, new(0, 0, -.061f), new(11.514f, 1.087f, .014f), .084f, .005f);
            p.Panel(_shell, new(0, .562f, -.072f), new(11.431f, .051f, .138f), .016f, .008f);
            p.Panel(diffuser, new(0, .537f, -.115f), new(11.348f, .013f, .038f), .006f, .003f);

            void Caption(float x, float y, float w, float h, string ru, string en = null, string zh = null)
            {
                var slot = Node(panel, "Enamel title", new Vector3(x, y, -.072f));
                Letter(slot, 0, w, h, Stop.None, ru, en, zh);
            }
            Caption(-4.269f, .178f, 2.396f, .228f, "КОНТУРЫ GPU", "GPU CIRCUITS", "GPU 冷却回路");
            Caption(-4.019f, -.209f, 1.995f, .173f, "ПИТАНИЕ", "POWER", "电源");
            p.Panel(rail, new(-5.214f, -.207f, -.078f), new(.384f, .158f, .033f), .046f, .007f);
            p.Panel(_bus, new(-5.214f, -.207f, -.096f), new(.331f, .101f, .021f), .025f, .004f);
            p.Panel(_trim, new(-2.87f, 0, -.077f), new(.021f, .879f, .025f), .008f, .003f);

            // A, C, B are cabinet names; I, II, III are valve marks. Row
            // numbering runs from the north glass to the rear service aisle.
            foreach (var (circuit, x, cabinet) in new[] { (0, -2.29f, "A"), (1, .073f, "C"), (2, 3.78f, "B") })
            {
                Caption(x, .192f, .66f, .246f, cabinet);
                Caption(x, -.194f, .62f, .219f, Floor3Director.ValveMark(circuit));
                p.Panel(rail, new(x, 0, -.074f), new(.638f, .012f, .021f), .006f, .002f);
                float span = circuit == 1 ? 2.425f : .91f;
                p.Panel(_bands[circuit], new(x + .244f + span * .5f, -.18f, -.079f),
                    new(span, .034f, .023f), .014f, .005f);
                for (int row = 0; row < (circuit == 1 ? 2 : 1); ++row)
                {
                    float centre = x + 1.087f + 1.515f * row;
                    int number = circuit == 2 ? 4 : circuit + 1 + row;
                    Caption(centre, .276f, 1.25f, .159f, "РЯД 0" + number, "ROW 0" + number, "第 " + number + " 排");
                    p.Panel(rail, new(centre, -.153f, -.084f), new(1.142f, .446f, .046f), .046f, .01f);
                    p.Panel(black, new(centre, -.153f, -.109f), new(1.096f, .399f, .021f), .034f, .007f);
                    for (int rack = 0; rack < 4; ++rack)
                    {
                        float blade = centre + (rack - 1.5f) * .258f;
                        p.Panel(porcelain, new(blade, -.153f, -.124f), new(.223f, .337f, .016f), .022f, .004f);
                        p.Panel(_bands[circuit], new(blade, -.153f, -.136f), new(.187f, .299f, .014f), .017f, .004f);
                    }
                }
            }
            p.Install(panel, "GPU row indicators and grounded supply bus", false);
        }

        private void RefreshGallery()
        {
            var power = _floor.PowerOnline ? 2 : _floor.FuseMask == 7 ? 1 : 0;
            if (power != _busState)
            {
                _busState = power;
                _bus.SetColor("_BaseColor", power == 2 ? new Color(.07f, 1.1f, 1.35f)
                    : power == 1 ? (Color)Amber : new Color(1.18f, .07f, .038f));
            }
            for (int i = 0; i < _bands.Length; ++i)
            {
                var signal = _floor.CircuitSignal(i);
                if (signal == _lastBand[i]) continue;
                _lastBand[i] = signal;
                _bands[i].SetColor("_BaseColor", signal);
            }
        }
    }
}
