namespace Tvxd.Meps
{
    internal static class HtktStandards042
    {
        internal static readonly string[][] Categories = {
            new[] { "HTKT — CỘT ĐÈN", "E-DEN" },
            new[] { "HTKT — ĐÈN PHA", "E-DEN" },
            new[] { "HTKT — TỦ ĐIỆN", "E-TU" },
            new[] { "HTKT — TRẠM BIẾN ÁP", "E-TU" },
            new[] { "HTKT — CỘT ĐIỆN", "E-COT" },
            new[] { "HTKT — BỂ CÁP", "E-BECAP" },
            new[] { "HTKT — TIẾP ĐỊA", "E-TIEPDIA" }
        };

        // ACI 3 and Continuous follow the electrical profile. The lineweights follow
        // the library entries E-X-COT-HT-CH and the V34 cable-pit family.
        internal static readonly string[] Names = { "E-COT", "E-BECAP" };
        internal static readonly string[] Descriptions = { "Cột điện", "Bể cáp" };
        internal static readonly int[] Weights = { 18, 15 };
        internal static readonly string[] Provenance = {
            "TASK-0042: 0.18 mm theo E-X-COT-HT-CH (790cd8f14b2a); ACI 3, Continuous, in.",
            "TASK-0042: 0.15 mm theo nhóm bể cáp V34; ACI 3, Continuous, in."
        };
    }
}
