using System.Linq;
using Assets.Scripts;
using Assets.Scripts.Objects;
using Assets.Scripts.Objects.Electrical;
using Assets.Scripts.Objects.Motherboards;
using Assets.Scripts.UI;
using HarmonyLib;

namespace MoreModularConsoleDevices
{
    /// <summary>
    /// The memory instructions on the Stationpedia page of the segmented gauges. The game's own list is made from numbered operation
    /// codes, which these gauges don't have: every address holds a split.
    /// </summary>
    [HarmonyPatch(typeof(Stationpedia), "AddInstructionInfo")]
    public static class GaugeMemoryPage
    {
        [HarmonyPostfix]
        public static void Postfix(Thing prefab, ref StationpediaPage page)
        {
            if (!(prefab is StructureConsoleSegmentedGauge)) return;
            const int last = StructureConsoleSegmentedGauge.Splits - 1;
            var address = $"0 TO {last}";
            // The same table of bits as on the pages of the game's own devices, such as the Autolathe.
            var bits = LogicStack.FormatInstruction(0, last, new LogicStack.InstructionFormat("Color", typeof(byte)),
                new LogicStack.InstructionFormat("Start", typeof(int)));
            Add(page, "SetSplit", address, bits,
                "Makes the band this color from Start upwards. Each address holds one split, in any order.",
                "Packed value = Start * 256 + Color. Yellow (5) from 20: 20 * 256 + 5 = 5125",
                Code("put d0 0 5125"),
                "With Start in r0:",
                Code("sll r1 r0 8"),
                Code("or r1 r1 5"),
                Code("put d0 0 r1"));
            Add(page, "RemoveSplit", address,
                Code("put d0 0 pinf") + " removes the split at address 0.",
                Code("clr d0") + " removes all splits.");
            Add(page, "ReadSplit", address, bits,
                "Gives the packed value, or nan if the address holds no split. With the value in r0:",
                Code("and r1 r0 255") + " gives the color.",
                Code("sra r2 r0 8") + " gives the start.");
            Add(page, "Colors", null,
                string.Join(", ", Enumerable.Range(0, GameManager.ColorCount).Where(GameManager.IsLogicSelectableColor).Select(i => $"{i} {(ColorType)i}")),
                "The band before the first split has the color set with the logic value Color.");
        }

        static void Add(StationpediaPage page, string name, string address, params string[] lines)
        {
            page.LogicInstructions.Add(new StationInstruction
            {
                Text = $"<color=#20B2AA>{name}</color>" + (address == null ? "" : $" <color=grey>ADDRESS: {address}</color>"),
                Info = "<color=white>" + string.Join("\n", lines) + "</color>",
                Index = (page.LogicInstructions.Count + 1).ToString("X")
            });
        }

        static string Code(string code) => $"<color=yellow>{code}</color>";
    }
}
