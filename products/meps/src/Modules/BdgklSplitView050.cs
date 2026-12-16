using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using CadApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Drawing = System.Drawing;
using Ox = DocumentFormat.OpenXml;
using OxPack = DocumentFormat.OpenXml.Packaging;
using Oxs = DocumentFormat.OpenXml.Spreadsheet;
using OxVal = DocumentFormat.OpenXml.Validation;

namespace Tvxd.Meps
{
    public enum TakeoffSheetKind
    {
        Bdgkl = 0,
        DnTx = 1,
        NdpTx = 2
    }

    public sealed class BdgklRoute050
    {
        public TakeoffSheetKind Sheet;
        public int SampleRow;
        public string ItemDesc;
        public string StartCode;
        public string EndCode;
        public string StartDeviceName;
        public string EndDeviceName;
        public string StartFloorName;
        public string StartRoomName;
        public string EndFloorName;
        public string EndRoomName;
        public string Mode;           // TRẦN | SÀN | TƯỜNG
        public double? HorizontalM;   // F
        public double? KManual;       // K
        public string KFormula;
        public int TailCount;
        public int CableCount;
        public int AkCount;
        public int UnitCount;
        public int PipeUnits;
        public bool IsAirConditioner;
        public string WireCode;
        public string PipeCode;
        public double SharedH;
        public double SharedV;
        public string ExplicitCheckReason;
        public string ExplicitStatus;
        public string ExplicitNote;
        public double? FallbackCeilingM;
        public double? FallbackStartHeightM;
        public double? FallbackEndHeightM;
        public string OutletKind;     // IN | CAM | WIFI
    }

    public sealed class CalculatedRoute050
    {
        public BdgklRoute050 Def;
        public int Stt;
        public string ScopeLabel;
        public string StartFloorLabel;
        public string EndFloorLabel;
        public double? CeilingM;
        public double StartFloorElev;
        public double EndFloorElev;
        public double EndCeilElev;
        public double? StartHeightM;
        public double? EndHeightM;
        public double? StartHeightAbsM;
        public double? EndHeightAbsM;
        public double VerticalM;
        public double KEffective;
        public double TailM;
        public double OneRunM;
        public double TotalWireM;
        public double PipeH;
        public double PipeV;
        public double PipeHideM;
        public double PipeExpM;
        public string Status;         // PASS | CHECK | MISSING_DATA | RECONFIRM_REQUIRED | INVALID
        public string Note;
    }

    public sealed class ThklSummaryRow050
    {
        public int Stt;
        public string Category;
        public string Unit;
        public double TotalValue;
        public string FormulaRef;
    }

    public sealed class TakeoffCalculationResult050
    {
        public List<CalculatedRoute050> BdgklRows = new List<CalculatedRoute050>();
        public List<CalculatedRoute050> DnTxRows = new List<CalculatedRoute050>();
        public List<CalculatedRoute050> NdpTxRows = new List<CalculatedRoute050>();
        public List<ThklSummaryRow050> ThklRows = new List<ThklSummaryRow050>();
        public List<CalculatedRoute050> DiagnosticRows = new List<CalculatedRoute050>();
        public Dictionary<string, int> DistinctOutlets = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public int PassCount;
        public int CheckCount;
        public int MissingCount;
        public double TotalThklMaterialLength;

        public IEnumerable<CalculatedRoute050> AllRoutes()
        {
            foreach (var r in BdgklRows) yield return r;
            foreach (var r in DnTxRows) yield return r;
            foreach (var r in NdpTxRows) yield return r;
        }
    }

    public static class BdgklCalculator050
    {
        public const double DefaultTailPerEndM = 0.25;
        public const double DefaultPanelTailPerEndM = 0.40;
        public const double BendFactor = 1.01;

        public static readonly string[] BdgklWireColumns = new[]
        {
            "2x10+E10", "2x6+E6", "2x4+E4", "2x2.5+E2.5", "2x1.5"
        };

        public static readonly string[] PipeSizeColumns = new[]
        {
            "D32", "D25", "D20", "D16"
        };

        public static Floors054 CreateSeededModel()
        {
            var m = Floors054.New();
            m.floors.Clear();
            m.datum = 0m;

            var f1 = new Floor054
            {
                name = "Tầng 1",
                rise = 0m,
                ceilingHeight = 4.0m,
                routeHeight = 3.6m
            };
            f1.rooms.Add(new Room054 { name = "P101" });
            f1.rooms.Add(new Room054 { name = "P102" });

            var f2 = new Floor054
            {
                name = "Tầng 2",
                rise = 3.6m,
                ceilingHeight = 3.6m,
                routeHeight = 3.2m
            };
            f2.rooms.Add(new Room054 { name = "P201" });

            var f3 = new Floor054
            {
                name = "Tầng 3",
                rise = 3.6m,
                ceilingHeight = 3.6m,
                routeHeight = 3.2m
            };
            f3.rooms.Add(new Room054 { name = "P301" });

            var fRoof = new Floor054
            {
                name = "Mái",
                rise = 3.6m,
                ceilingHeight = 3.2m,
                routeHeight = 2.8m
            };

            m.floors.Add(f1);
            m.floors.Add(f2);
            m.floors.Add(f3);
            m.floors.Add(fRoof);

            m.SeedDevices();

            SetDeviceCommonHeight(m, "Ổ CẮM", 0.4m);
            SetDeviceCommonHeight(m, "CÔNG TẮC", 1.2m);
            SetDeviceCommonHeight(m, "TỦ ĐIỆN", 1.2m);
            SetDeviceCommonHeight(m, "ĐÈN ÂM TRẦN", 3.6m);
            SetDeviceCommonHeight(m, "ĐÈN TƯỜNG", 2.4m);

            var denAmTran = FindDevice(m, "ĐÈN ÂM TRẦN");
            var rP101 = FindRoom(m, "P101");
            var rP102 = FindRoom(m, "P102");
            var rP201 = FindRoom(m, "P201");
            if (denAmTran != null && rP101 != null)
                m.SetHeight(denAmTran.id, rP101.id, 4.0m);

            var dieuHoa = new DeviceHeight055
            {
                name = "ĐIỀU HÒA",
                height = null
            };
            m.devices.Add(dieuHoa);
            if (rP102 != null) m.SetHeight(dieuHoa.id, rP102.id, 3.0m);
            if (rP201 != null) m.SetHeight(dieuHoa.id, rP201.id, 3.0m);

            m.Validate();
            return m;
        }

        public static List<BdgklRoute050> CreateSeededRoutes()
        {
            return new List<BdgklRoute050>
            {
                new BdgklRoute050
                {
                    Sheet = TakeoffSheetKind.Bdgkl,
                    SampleRow = 16,
                    ItemDesc = "Lộ 1 - Chiếu sáng P101",
                    StartCode = "CT",
                    EndCode = "ĐÈN1",
                    StartDeviceName = "CÔNG TẮC",
                    EndDeviceName = "ĐÈN ÂM TRẦN",
                    StartFloorName = "Tầng 1",
                    StartRoomName = "P101",
                    EndFloorName = "Tầng 1",
                    EndRoomName = "P101",
                    Mode = "TRẦN",
                    HorizontalM = 5.0,
                    TailCount = 4,
                    CableCount = 1,
                    AkCount = 1,
                    UnitCount = 1,
                    PipeUnits = 1,
                    WireCode = "2x1.5",
                    PipeCode = "D16"
                },
                new BdgklRoute050
                {
                    Sheet = TakeoffSheetKind.Bdgkl,
                    SampleRow = 24,
                    ItemDesc = "Lộ 2 - Ổ cắm P101 (8 ổ gom)",
                    StartCode = "OCTH1",
                    EndCode = "OCTH1-8",
                    StartDeviceName = "Ổ CẮM",
                    EndDeviceName = "Ổ CẮM",
                    StartFloorName = "Tầng 1",
                    StartRoomName = "P101",
                    EndFloorName = "Tầng 1",
                    EndRoomName = "P101",
                    Mode = "SÀN",
                    HorizontalM = 20.5,
                    KManual = 1.2,
                    KFormula = "0.2*6",
                    TailCount = 14,
                    CableCount = 1,
                    AkCount = 8,
                    UnitCount = 8,
                    PipeUnits = 1,
                    WireCode = "2x4+E4",
                    PipeCode = "D25"
                },
                new BdgklRoute050
                {
                    Sheet = TakeoffSheetKind.Bdgkl,
                    SampleRow = 26,
                    ItemDesc = "Lộ 3 - Chờ điều hòa P102",
                    StartCode = "TĐP",
                    EndCode = "ĐH1",
                    StartDeviceName = "TỦ ĐIỆN",
                    EndDeviceName = "ĐIỀU HÒA",
                    StartFloorName = "Tầng 1",
                    StartRoomName = "P102",
                    EndFloorName = "Tầng 1",
                    EndRoomName = "P102",
                    Mode = "TRẦN",
                    HorizontalM = 7.0,
                    KManual = 0.6,
                    TailCount = 2,
                    CableCount = 1,
                    AkCount = 1,
                    UnitCount = 1,
                    PipeUnits = 1,
                    IsAirConditioner = true,
                    SharedH = 0.0,
                    SharedV = 0.0,
                    WireCode = "2x2.5+E2.5",
                    PipeCode = "D20",
                    ExplicitCheckReason = "K=0.6 m không ghi chú với AK=1; tách khỏi THKL để đối chiếu"
                },
                new BdgklRoute050
                {
                    Sheet = TakeoffSheetKind.Bdgkl,
                    SampleRow = 27,
                    ItemDesc = "Lộ 3 - Điều hòa P101 (chờ cao độ ĐH)",
                    StartCode = "TĐP",
                    EndCode = "ĐH-P101",
                    StartDeviceName = "TỦ ĐIỆN",
                    EndDeviceName = "ĐIỀU HÒA",
                    StartFloorName = "Tầng 1",
                    StartRoomName = "P101",
                    EndFloorName = "Tầng 1",
                    EndRoomName = "P101",
                    Mode = "TRẦN",
                    HorizontalM = 10.5,
                    TailCount = 2,
                    CableCount = 1,
                    AkCount = 1,
                    UnitCount = 1,
                    PipeUnits = 1,
                    IsAirConditioner = true,
                    SharedH = 0.0,
                    SharedV = 0.0,
                    WireCode = "2x2.5+E2.5",
                    PipeCode = "D20"
                },
                new BdgklRoute050
                {
                    Sheet = TakeoffSheetKind.Bdgkl,
                    SampleRow = 28,
                    ItemDesc = "Lộ 4 - Chiếu sáng Tầng 2 (đi tường)",
                    StartCode = "CT",
                    EndCode = "ĐÈN-T2",
                    StartDeviceName = "CÔNG TẮC",
                    EndDeviceName = "ĐÈN ÂM TRẦN",
                    StartFloorName = "Tầng 2",
                    StartRoomName = "P201",
                    EndFloorName = "Tầng 2",
                    EndRoomName = "P201",
                    Mode = "TƯỜNG",
                    HorizontalM = 4.2,
                    TailCount = 4,
                    CableCount = 1,
                    AkCount = 1,
                    UnitCount = 1,
                    PipeUnits = 1,
                    WireCode = "2x1.5",
                    PipeCode = "D16"
                },
                new BdgklRoute050
                {
                    Sheet = TakeoffSheetKind.Bdgkl,
                    SampleRow = 29,
                    ItemDesc = "Lộ 5 - 2 ĐH chung dây (ống riêng từng máy)",
                    StartCode = "TĐP",
                    EndCode = "ĐH2,ĐH3",
                    StartDeviceName = "TỦ ĐIỆN",
                    EndDeviceName = "ĐIỀU HÒA",
                    StartFloorName = "Tầng 1",
                    StartRoomName = "P102",
                    EndFloorName = "Tầng 1",
                    EndRoomName = "P102",
                    Mode = "TRẦN",
                    HorizontalM = 8.5,
                    TailCount = 4,
                    CableCount = 1,
                    AkCount = 2,
                    UnitCount = 2,
                    PipeUnits = 2,
                    IsAirConditioner = true,
                    SharedH = 0.0,
                    SharedV = 0.0,
                    WireCode = "2x2.5+E2.5",
                    PipeCode = "D20"
                },
                new BdgklRoute050
                {
                    Sheet = TakeoffSheetKind.DnTx,
                    SampleRow = 15,
                    ItemDesc = "Mạng LAN tầng 1 (P101)",
                    StartCode = "TĐN",
                    EndCode = "LAN-01",
                    StartDeviceName = "TỦ ĐIỆN",
                    EndDeviceName = "Ổ CẮM",
                    StartFloorName = "Tầng 1",
                    StartRoomName = "P101",
                    EndFloorName = "Tầng 1",
                    EndRoomName = "P101",
                    Mode = "TRẦN",
                    HorizontalM = 9.0,
                    TailCount = 2,
                    CableCount = 1,
                    AkCount = 1,
                    UnitCount = 1,
                    PipeUnits = 1,
                    WireCode = "CAT6E",
                    PipeCode = "D16",
                    OutletKind = "IN"
                },
                new BdgklRoute050
                {
                    Sheet = TakeoffSheetKind.DnTx,
                    SampleRow = 16,
                    ItemDesc = "Mạng liên tầng T1 -> T2 (P201)",
                    StartCode = "TĐN",
                    EndCode = "IN-T2",
                    StartDeviceName = "TỦ ĐIỆN",
                    EndDeviceName = "Ổ CẮM",
                    StartFloorName = "Tầng 1",
                    StartRoomName = "P101",
                    EndFloorName = "Tầng 2",
                    EndRoomName = "P201",
                    Mode = "TRẦN",
                    HorizontalM = 12.0,
                    TailCount = 2,
                    CableCount = 1,
                    AkCount = 1,
                    UnitCount = 1,
                    PipeUnits = 1,
                    WireCode = "CAT6E",
                    PipeCode = "D16",
                    OutletKind = "IN"
                },
                new BdgklRoute050
                {
                    Sheet = TakeoffSheetKind.DnTx,
                    SampleRow = 17,
                    ItemDesc = "Camera liên tầng T1 -> T3 (P301)",
                    StartCode = "TĐN",
                    EndCode = "CAM-T3",
                    StartDeviceName = "TỦ ĐIỆN",
                    EndDeviceName = "ĐÈN ÂM TRẦN",
                    StartFloorName = "Tầng 1",
                    StartRoomName = "P101",
                    EndFloorName = "Tầng 3",
                    EndRoomName = "P301",
                    Mode = "TRẦN",
                    HorizontalM = 14.5,
                    TailCount = 2,
                    CableCount = 2,
                    AkCount = 1,
                    UnitCount = 1,
                    PipeUnits = 1,
                    WireCode = "CAT6E",
                    PipeCode = "D16",
                    OutletKind = "CAM"
                },
                new BdgklRoute050
                {
                    Sheet = TakeoffSheetKind.NdpTx,
                    SampleRow = 15,
                    ItemDesc = "Trục cấp nguồn TĐT-T1 -> TĐP-T2",
                    StartCode = "TĐT-T1",
                    EndCode = "TĐP-T2",
                    StartDeviceName = "TỦ ĐIỆN",
                    EndDeviceName = "TỦ ĐIỆN",
                    StartFloorName = "Tầng 1",
                    StartRoomName = "P101",
                    EndFloorName = "Tầng 2",
                    EndRoomName = "P201",
                    Mode = "TRẦN",
                    HorizontalM = 18.0,
                    TailCount = 2,
                    CableCount = 1,
                    AkCount = 1,
                    UnitCount = 1,
                    PipeUnits = 1,
                    SharedH = 12.0,
                    SharedV = 0.0,
                    WireCode = "2x10+E10",
                    PipeCode = "D32"
                },
                new BdgklRoute050
                {
                    Sheet = TakeoffSheetKind.NdpTx,
                    SampleRow = 16,
                    ItemDesc = "Trục cấp nguồn TĐT-T1 -> TĐP-T3",
                    StartCode = "TĐT-T1",
                    EndCode = "TĐP-T3",
                    StartDeviceName = "TỦ ĐIỆN",
                    EndDeviceName = "TỦ ĐIỆN",
                    StartFloorName = "Tầng 1",
                    StartRoomName = "P101",
                    EndFloorName = "Tầng 3",
                    EndRoomName = "P301",
                    Mode = "TRẦN",
                    HorizontalM = 18.0,
                    TailCount = 2,
                    CableCount = 1,
                    AkCount = 1,
                    UnitCount = 1,
                    PipeUnits = 1,
                    SharedH = 12.0,
                    SharedV = 0.0,
                    WireCode = "2x6+E6",
                    PipeCode = "D25"
                }
            };
        }

        public static TakeoffCalculationResult050 Recalculate(Floors054 model, IList<BdgklRoute050> routes, double panelTailPerEndM)
        {
            if (model == null) throw new ArgumentNullException("model");
            if (model.floors.Count == 0)
            {
                model.floors.Add(new Floor054 { name = "Tầng 1", rise = 0m });
            }
            model.Validate();
            decimal[] elevations = model.Elevations();

            var result = new TakeoffCalculationResult050();
            int sttB = 1, sttD = 1, sttN = 1;

            if (routes != null)
            {
                foreach (var def in routes)
                {
                    if (def == null) continue;
                    var calc = CalculateSingle(model, elevations, def, panelTailPerEndM);
                    if (def.Sheet == TakeoffSheetKind.Bdgkl)
                    {
                        calc.Stt = sttB++;
                        result.BdgklRows.Add(calc);
                    }
                    else if (def.Sheet == TakeoffSheetKind.DnTx)
                    {
                        calc.Stt = sttD++;
                        result.DnTxRows.Add(calc);
                    }
                    else
                    {
                        calc.Stt = sttN++;
                        result.NdpTxRows.Add(calc);
                    }

                    if (calc.Status == "PASS") result.PassCount++;
                    else if (calc.Status == "CHECK" || calc.Status == "RECONFIRM_REQUIRED")
                    {
                        result.CheckCount++;
                        result.DiagnosticRows.Add(calc);
                    }
                    else
                    {
                        result.MissingCount++;
                        result.DiagnosticRows.Add(calc);
                    }
                }
            }

            // Compute distinct outlets dynamically from ĐN.TX rows (C#-computed, no _xlfn.UNIQUE/FILTER)
            var outletSets = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in result.DnTxRows)
            {
                string kind = string.IsNullOrEmpty(r.Def.OutletKind) ? "IN" : r.Def.OutletKind.Trim().ToUpperInvariant();
                HashSet<string> set;
                if (!outletSets.TryGetValue(kind, out set))
                {
                    set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    outletSets[kind] = set;
                }
                string code = !string.IsNullOrEmpty(r.Def.EndCode) ? r.Def.EndCode : ("#" + r.Stt);
                set.Add(code);
            }
            foreach (var kv in outletSets)
            {
                result.DistinctOutlets[kv.Key] = kv.Value.Count;
            }
            if (!result.DistinctOutlets.ContainsKey("IN")) result.DistinctOutlets["IN"] = 0;
            if (!result.DistinctOutlets.ContainsKey("CAM")) result.DistinctOutlets["CAM"] = 0;
            if (!result.DistinctOutlets.ContainsKey("WIFI")) result.DistinctOutlets["WIFI"] = 0;

            BuildThklSummary(result);
            return result;
        }

        private static CalculatedRoute050 CalculateSingle(Floors054 model, decimal[] elevations, BdgklRoute050 def, double panelTailPerEndM)
        {
            int sfIdx = FindFloorIndex(model, def.StartFloorName);
            int efIdx = FindFloorIndex(model, string.IsNullOrEmpty(def.EndFloorName) ? def.StartFloorName : def.EndFloorName);

            Floor054 sf = sfIdx >= 0 ? model.floors[sfIdx] : null;
            Floor054 ef = efIdx >= 0 ? model.floors[efIdx] : null;
            Room054 sr = sf != null ? FindRoomOnFloor(sf, def.StartRoomName) : null;
            Room054 er = ef != null ? FindRoomOnFloor(ef, string.IsNullOrEmpty(def.EndRoomName) ? def.StartRoomName : def.EndRoomName) : null;

            double sfElev = sfIdx >= 0 ? (double)elevations[sfIdx] : 0.0;
            double efElev = efIdx >= 0 ? (double)elevations[efIdx] : 0.0;

            double? ceilEnd = null;
            if (ef != null)
            {
                decimal? cVal = model.CeilingHeight(ef.id, er != null ? er.id : null);
                if (cVal.HasValue) ceilEnd = (double)cVal.Value;
            }
            if (!ceilEnd.HasValue && def.FallbackCeilingM.HasValue)
                ceilEnd = def.FallbackCeilingM.Value;

            double? startH = ResolveDeviceHeight(model, def.StartDeviceName, sr);
            if (!startH.HasValue && def.FallbackStartHeightM.HasValue)
                startH = def.FallbackStartHeightM.Value;

            double? endH = ResolveDeviceHeight(model, def.EndDeviceName, er);
            if (!endH.HasValue && def.FallbackEndHeightM.HasValue)
                endH = def.FallbackEndHeightM.Value;

            var calc = new CalculatedRoute050
            {
                Def = def,
                StartFloorLabel = ShortFloorName(def.StartFloorName),
                EndFloorLabel = ShortFloorName(string.IsNullOrEmpty(def.EndFloorName) ? def.StartFloorName : def.EndFloorName),
                CeilingM = ceilEnd,
                StartFloorElev = sfElev,
                EndFloorElev = efElev,
                EndCeilElev = ceilEnd.HasValue ? efElev + ceilEnd.Value : efElev,
                StartHeightM = startH,
                EndHeightM = endH,
                StartHeightAbsM = startH.HasValue ? (double?)(sfElev + startH.Value) : null,
                EndHeightAbsM = endH.HasValue ? (double?)(efElev + endH.Value) : null,
                KEffective = def.KManual ?? 0.0
            };

            if (def.Sheet == TakeoffSheetKind.Bdgkl)
            {
                string flTxt = string.IsNullOrEmpty(def.StartFloorName) ? "(Chưa gán tầng)" : def.StartFloorName;
                string rmTxt = string.IsNullOrEmpty(def.StartRoomName) ? "" : (" · " + def.StartRoomName);
                calc.ScopeLabel = flTxt + rmTxt;
            }
            else
            {
                string sl = string.IsNullOrEmpty(calc.StartFloorLabel) ? "?" : calc.StartFloorLabel;
                string el = string.IsNullOrEmpty(calc.EndFloorLabel) ? sl : calc.EndFloorLabel;
                calc.ScopeLabel = string.Format("{0} → {1}", sl, el);
            }

            var missingFields = new List<string>();
            if (string.IsNullOrEmpty(def.StartCode)) missingFields.Add("Điểm đầu");
            if (string.IsNullOrEmpty(def.EndCode)) missingFields.Add("Điểm cuối");
            if (string.IsNullOrEmpty(def.Mode)) missingFields.Add("Hướng đi");
            if (!def.HorizontalM.HasValue) missingFields.Add("KC mặt bằng F");
            if (string.IsNullOrEmpty(def.WireCode)) missingFields.Add("Loại dây");
            if (!startH.HasValue) missingFields.Add("Cao độ " + (string.IsNullOrEmpty(def.StartDeviceName) ? "đầu" : def.StartDeviceName));
            if (!endH.HasValue) missingFields.Add("Cao độ " + (string.IsNullOrEmpty(def.EndDeviceName) ? "cuối" : def.EndDeviceName));
            if (def.Mode == "TRẦN" && !ceilEnd.HasValue) missingFields.Add("H sàn→trần");

            double tailPerEnd = def.Sheet == TakeoffSheetKind.NdpTx ? panelTailPerEndM : DefaultTailPerEndM;
            calc.TailM = def.HorizontalM.HasValue ? def.TailCount * tailPerEnd : 0.0;

            if (missingFields.Count == 0)
            {
                double horiz = def.HorizontalM.Value;
                if (def.Sheet == TakeoffSheetKind.Bdgkl)
                {
                    double g = ceilEnd ?? 0.0;
                    double h = startH.Value;
                    double eEnd = endH.Value;
                    int ak = Math.Max(1, def.AkCount);

                    if (def.Mode == "TRẦN")
                    {
                        calc.VerticalM = (g - h) + (g - eEnd) + (ak > 1 ? (ak - 1) * 2.0 * (g - eEnd) : 0.0) + calc.KEffective;
                    }
                    else if (def.Mode == "SÀN")
                    {
                        calc.VerticalM = (h + eEnd) + (ak > 1 ? (ak - 1) * 2.0 * eEnd : 0.0) + calc.KEffective;
                    }
                    else // TƯỜNG
                    {
                        calc.VerticalM = Math.Abs(h - eEnd) + calc.KEffective;
                    }
                }
                else
                {
                    double lCeilAbs = calc.EndCeilElev;
                    double mStartAbs = calc.StartHeightAbsM.Value;
                    double nEndAbs = calc.EndHeightAbsM.Value;
                    calc.VerticalM = (lCeilAbs - mStartAbs) + (lCeilAbs - nEndAbs) + calc.KEffective;
                }

                calc.OneRunM = horiz + calc.VerticalM + calc.TailM;
                int cables = Math.Max(1, def.CableCount);
                calc.TotalWireM = calc.OneRunM * cables;

                double effSharedH = def.IsAirConditioner ? 0.0 : def.SharedH;
                double effSharedV = def.IsAirConditioner ? 0.0 : def.SharedV;
                calc.PipeH = horiz - effSharedH;
                calc.PipeV = calc.VerticalM - effSharedV;

                if (def.Mode == "TƯỜNG")
                {
                    calc.PipeHideM = calc.PipeV + calc.PipeH;
                    calc.PipeExpM = 0.0;
                }
                else
                {
                    calc.PipeHideM = calc.PipeV;
                    calc.PipeExpM = calc.PipeH;
                }
            }

            if (!string.IsNullOrEmpty(def.ExplicitStatus) && def.ExplicitStatus != "OK" && def.ExplicitStatus != "PASS")
            {
                calc.Status = def.ExplicitStatus;
                if (missingFields.Count > 0 && def.ExplicitStatus == "MISSING_DATA")
                {
                    calc.Note = "Thiếu: " + string.Join(", ", missingFields.ToArray());
                }
                else
                {
                    calc.Note = !string.IsNullOrEmpty(def.ExplicitNote)
                        ? def.ExplicitNote
                        : (!string.IsNullOrEmpty(def.ExplicitCheckReason) ? def.ExplicitCheckReason : def.ExplicitStatus);
                }
            }
            else if (missingFields.Count > 0)
            {
                calc.Status = "MISSING_DATA";
                calc.Note = "Thiếu: " + string.Join(", ", missingFields.ToArray());
                if (def.KManual.HasValue)
                    calc.Note += string.Format(CultureInfo.InvariantCulture, " (có K={0:0.##}m)", def.KManual.Value);
            }
            else if (calc.PipeH < 0 || calc.PipeV < 0)
            {
                calc.Status = "CHECK";
                calc.Note = "Ống trùng vượt quá chiều dài tuyến (PipeH/PipeV < 0)";
            }
            else if (def.KManual.HasValue && def.AkCount <= 1)
            {
                calc.Status = "CHECK";
                calc.Note = string.IsNullOrEmpty(def.ExplicitCheckReason)
                    ? string.Format(CultureInfo.InvariantCulture, "K={0:0.##}m với AK=1 chưa rõ ghi chú", def.KManual.Value)
                    : def.ExplicitCheckReason;
            }
            else
            {
                calc.Status = "PASS";
                if (def.IsAirConditioner && def.PipeUnits > 1)
                {
                    calc.Note = string.Format("{0} ống ĐH độc lập (SharedH=0, SharedV=0)", def.PipeUnits);
                }
                else if (def.IsAirConditioner)
                {
                    calc.Note = "Ống ĐH độc lập (SharedH=0, SharedV=0)";
                }
                else if (def.Sheet == TakeoffSheetKind.NdpTx && def.SharedH > 0)
                {
                    calc.Note = string.Format(CultureInfo.InvariantCulture, "Trừ máng trùng {0:0.##}m; đầu tủ {1:0.##}m/đầu", def.SharedH, tailPerEnd);
                }
                else if (!string.IsNullOrEmpty(def.KFormula))
                {
                    calc.Note = string.Format("K={0}={1:0.##}m (AK={2})", def.KFormula, def.KManual ?? 0.0, def.AkCount);
                }
                else if (def.Mode == "TƯỜNG")
                {
                    calc.Note = "Đi chìm tường hoàn toàn (ống ngang+đứng vào chìm)";
                }
                else
                {
                    calc.Note = "Đạt chuẩn — tính vào THKL";
                }
            }

            return calc;
        }

        private static void BuildThklSummary(TakeoffCalculationResult050 result)
        {
            int stt = 1;
            double totalSum = 0.0;

            var allPass = result.AllRoutes().Where(r => r.Status == "PASS").ToList();

            var wireOrder = new List<string> { "2x10+E10", "2x6+E6", "2x4+E4", "2x2.5+E2.5", "2x1.5", "CAT6E" };
            var seenWires = new HashSet<string>(wireOrder, StringComparer.OrdinalIgnoreCase);
            foreach (var r in allPass)
            {
                if (!string.IsNullOrEmpty(r.Def.WireCode) && seenWires.Add(r.Def.WireCode))
                    wireOrder.Add(r.Def.WireCode);
            }

            foreach (var w in wireOrder)
            {
                double sum = allPass.Where(r => string.Equals(r.Def.WireCode, w, StringComparison.OrdinalIgnoreCase))
                    .Sum(r => r.TotalWireM);
                if (sum <= 0.000001) continue;
                string label = string.Equals(w, "CAT6E", StringComparison.OrdinalIgnoreCase)
                    ? "CÁP MẠNG CAT6E 4 ĐÔI (ĐN.TX PASS)"
                    : "DÂY CU/PVC/PVC " + w + " (PASS)";
                result.ThklRows.Add(new ThklSummaryRow050
                {
                    Stt = stt++,
                    Category = label,
                    Unit = "M",
                    TotalValue = sum,
                    FormulaRef = "WIRE:" + w
                });
                totalSum += sum;
            }

            var pipeOrder = new List<string>(PipeSizeColumns);
            var seenPipes = new HashSet<string>(pipeOrder, StringComparer.OrdinalIgnoreCase);
            foreach (var r in allPass)
            {
                if (!string.IsNullOrEmpty(r.Def.PipeCode) && seenPipes.Add(r.Def.PipeCode))
                    pipeOrder.Add(r.Def.PipeCode);
            }

            foreach (var p in pipeOrder)
            {
                double hideSum = allPass.Where(r => string.Equals(r.Def.PipeCode, p, StringComparison.OrdinalIgnoreCase))
                    .Sum(r => r.PipeHideM);
                if (hideSum > 0.000001)
                {
                    result.ThklRows.Add(new ThklSummaryRow050
                    {
                        Stt = stt++,
                        Category = "ỐNG PVC " + p + " ĐI CHÌM (PASS)",
                        Unit = "M",
                        TotalValue = hideSum,
                        FormulaRef = "PIPE_HIDE:" + p
                    });
                    totalSum += hideSum;
                }

                double expSum = allPass.Where(r => string.Equals(r.Def.PipeCode, p, StringComparison.OrdinalIgnoreCase))
                    .Sum(r => r.PipeExpM);
                if (expSum > 0.000001)
                {
                    result.ThklRows.Add(new ThklSummaryRow050
                    {
                        Stt = stt++,
                        Category = "ỐNG PVC " + p + " ĐI NỔI (PASS)",
                        Unit = "M",
                        TotalValue = expSum,
                        FormulaRef = "PIPE_EXP:" + p
                    });
                    totalSum += expSum;
                }
            }

            result.TotalThklMaterialLength = totalSum;
        }

        public static DeviceHeight055 FindDevice(Floors054 model, string deviceName)
        {
            if (model == null || model.devices == null || string.IsNullOrEmpty(deviceName)) return null;
            return model.devices.FirstOrDefault(d => string.Equals(d.name, deviceName, StringComparison.OrdinalIgnoreCase));
        }

        public static Room054 FindRoom(Floors054 model, string roomName)
        {
            if (model == null || model.floors == null || string.IsNullOrEmpty(roomName)) return null;
            return model.floors.SelectMany(f => f.rooms)
                .FirstOrDefault(r => string.Equals(r.name, roomName, StringComparison.OrdinalIgnoreCase));
        }

        private static int FindFloorIndex(Floors054 model, string floorName)
        {
            if (model == null || string.IsNullOrEmpty(floorName)) return -1;
            for (int i = 0; i < model.floors.Count; i++)
            {
                if (string.Equals(model.floors[i].name, floorName, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        private static Room054 FindRoomOnFloor(Floor054 floor, string roomName)
        {
            if (floor == null || string.IsNullOrEmpty(roomName)) return null;
            return floor.rooms.FirstOrDefault(r => string.Equals(r.name, roomName, StringComparison.OrdinalIgnoreCase));
        }

        private static double? ResolveDeviceHeight(Floors054 model, string deviceName, Room054 room)
        {
            var dev = FindDevice(model, deviceName);
            if (dev == null) return null;
            decimal? h = model.Height(dev.id, room != null ? room.id : null);
            return h.HasValue ? (double?)h.Value : null;
        }

        private static void SetDeviceCommonHeight(Floors054 model, string deviceName, decimal value)
        {
            var d = FindDevice(model, deviceName);
            if (d != null) model.SetHeight(d.id, null, value);
        }

        private static string ShortFloorName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            if (name.StartsWith("Tầng ", StringComparison.OrdinalIgnoreCase))
                return "T" + name.Substring(5).Trim();
            return name;
        }
    }

    internal sealed class ZonePolygon050
    {
        public string FloorId;
        public string RoomId;
        public string RoomName;
        public Extents3d Bounds;
        public Point2d[] PolyPoints;
    }

    internal sealed class BlockPlacement050
    {
        public Point3d Position;
        public string Name;
    }

    public static class BdgklCadAdapter050
    {
        public static void LoadFromDrawing(
            Database db,
            out Floors054 floors,
            out string rawFloors,
            out List<BdgklRoute050> routes,
            out string sourceNote,
            out List<PipeRule057> pipeRules)
        {
            if (db == null) throw new ArgumentNullException("db");

            string catalogPath = BdgklInputTab.ResolveCatalogPath();
            pipeRules = BdgklInputTab.LoadCatalogPipeRules(catalogPath);
            BdgklPipeBindings bindings = null;
            if (!string.IsNullOrEmpty(catalogPath) && File.Exists(catalogPath))
            {
                try { bindings = new BdgklPipeBindings(catalogPath, db); }
                catch { bindings = null; }
            }

            var zones = new List<ZonePolygon050>();
            var blocks = new List<BlockPlacement050>();

            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                rawFloors = FloorsCad054.Read(db, tr);
                floors = string.IsNullOrEmpty(rawFloors) ? Floors054.New() : Floors054.Decode(rawFloors);
                floors.SeedDevices();
                if (floors.floors.Count == 0)
                {
                    floors.floors.Add(new Floor054 { name = "Tầng 1", rise = 0m });
                }
                floors.Validate();

                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                if (bt.Has(BlockTableRecord.ModelSpace))
                {
                    var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                    foreach (ObjectId id in ms)
                    {
                        var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (ent == null || ent.IsErased) continue;

                        var pl = ent as Polyline;
                        if (pl != null && pl.NumberOfVertices >= 3)
                        {
                            string[] tag = null;
                            try { tag = BdgklZones042.ReadTag(pl); }
                            catch { tag = null; }
                            if (tag != null && tag.Length >= 5 && tag[0] == "BOUNDARY")
                            {
                                try
                                {
                                    var pts = new Point2d[pl.NumberOfVertices];
                                    for (int vi = 0; vi < pl.NumberOfVertices; vi++)
                                        pts[vi] = pl.GetPoint2dAt(vi);
                                    zones.Add(new ZonePolygon050
                                    {
                                        FloorId = tag[1],
                                        RoomId = tag[3],
                                        RoomName = tag[4],
                                        Bounds = pl.GeometricExtents,
                                        PolyPoints = pts
                                    });
                                }
                                catch { }
                            }
                            continue;
                        }

                        var br = ent as BlockReference;
                        if (br != null)
                        {
                            string bname = ReadBlockEffectiveName(tr, br);
                            if (!string.IsNullOrEmpty(bname))
                            {
                                blocks.Add(new BlockPlacement050
                                {
                                    Position = br.Position,
                                    Name = bname
                                });
                            }
                        }
                    }
                }

                tr.Commit();
            }

            routes = new List<BdgklRoute050>();

            // Priority A: Saved BdgklCad034 routes
            BdgklScan034 scan = null;
            try { scan = BdgklCad034.ScanModel(db); }
            catch { scan = null; }

            if (scan != null && scan.rows != null && scan.rows.Count > 0)
            {
                double upmA = GetUnitsPerMetreCad034(db.Insunits);
                int idxA = 1;
                foreach (var row in scan.rows)
                {
                    if (row == null) continue;
                    routes.Add(ConvertRow034(row, idxA++, floors, zones, pipeRules, bindings, upmA));
                }
                EnsureExtraDevicesFromRoutes(floors, routes);
                sourceNote = string.Format("Quét BdgklCad034: {0} tuyến (INSUNITS={1})", routes.Count, db.Insunits);
                return;
            }

            // Priority B: Live DWG wire scan
            double unitsPerMetre = db.Insunits == UnitsValue.Millimeters
                ? 1000.0
                : (db.Insunits == UnitsValue.Meters ? 1.0 : 0.0);

            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                if (bt.Has(BlockTableRecord.ModelSpace))
                {
                    var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                    int wireIdx = 1;
                    foreach (ObjectId id in ms)
                    {
                        if (routes.Count >= 500) break;
                        var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (ent == null || ent.IsErased) continue;

                        if (!IsCandidateWireLayer(ent.Layer)) continue;

                        // Never scan zone boundary polygons
                        string[] ztag = null;
                        try { ztag = BdgklZones042.ReadTag(ent); }
                        catch { ztag = null; }
                        if (ztag != null) continue;

                        double nativeLen = 0.0;
                        Point3d midPt = Point3d.Origin;
                        Point3d startPt = Point3d.Origin;
                        Point3d endPt = Point3d.Origin;

                        var ln = ent as Line;
                        var pl = ent as Polyline;
                        if (ln != null)
                        {
                            nativeLen = ln.Length;
                            if (nativeLen <= 1e-6) continue;
                            startPt = ln.StartPoint;
                            endPt = ln.EndPoint;
                            midPt = new Point3d((startPt.X + endPt.X) * 0.5, (startPt.Y + endPt.Y) * 0.5, 0.0);
                        }
                        else if (pl != null)
                        {
                            if (pl.NumberOfVertices < 2) continue;
                            nativeLen = pl.Length;
                            if (nativeLen <= 1e-6) continue;
                            startPt = pl.StartPoint;
                            endPt = pl.EndPoint;
                            try { midPt = pl.GetPointAtDist(nativeLen * 0.5); }
                            catch { midPt = startPt; }
                        }
                        else
                        {
                            continue;
                        }

                        string xdataText = ReadAllXDataStrings(ent);
                        var route = BuildRouteFromLiveEntity(
                            wireIdx++, ent.Layer, xdataText, nativeLen, unitsPerMetre,
                            midPt, startPt, endPt, floors, zones, blocks, pipeRules, bindings);
                        routes.Add(route);
                    }
                }
                tr.Commit();
            }

            if (routes.Count == 0)
            {
                sourceNote = "Chưa có tuyến dây được gắn trên bản vẽ — bấm 'NẠP MẪU A1' để xem thử hoặc dùng quét tuyến.";
            }
            else
            {
                EnsureExtraDevicesFromRoutes(floors, routes);
                sourceNote = string.Format("Quét DWG thật: {0} tuyến (INSUNITS={1})", routes.Count, db.Insunits);
            }
        }

        private static void EnsureExtraDevicesFromRoutes(Floors054 floors, List<BdgklRoute050> routes)
        {
            if (floors == null || routes == null) return;
            foreach (var r in routes)
            {
                if (!string.IsNullOrEmpty(r.StartDeviceName) && BdgklCalculator050.FindDevice(floors, r.StartDeviceName) == null)
                    floors.devices.Add(new DeviceHeight055 { name = r.StartDeviceName, height = null });
                if (!string.IsNullOrEmpty(r.EndDeviceName) && BdgklCalculator050.FindDevice(floors, r.EndDeviceName) == null)
                    floors.devices.Add(new DeviceHeight055 { name = r.EndDeviceName, height = null });
            }
        }

        private static BdgklRoute050 ConvertRow034(
            BdgklRow034 row,
            int index,
            Floors054 floors,
            List<ZonePolygon050> zones,
            List<PipeRule057> pipeRules,
            BdgklPipeBindings bindings,
            double fallbackUpm)
        {
            var inp = row.input;
            var rec = row.record;
            var res = row.result;
            var cfg = rec != null ? rec.config : null;

            string wireRaw = FirstNonEmpty(inp != null ? inp.assemblyCode : null, cfg != null ? cfg.assemblyCode : null);
            string pipeRaw = FirstNonEmpty(inp != null ? inp.conduitCode : null, cfg != null ? cfg.conduitCode : null);
            string circuitId = FirstNonEmpty(inp != null ? inp.circuitId : null, cfg != null ? cfg.circuitId : null);
            string routeKey = FirstNonEmpty(inp != null ? inp.routeKey : null, row.routeHandle);

            string startLabel = FirstNonEmpty(
                inp != null ? inp.startLabel : null,
                rec != null ? rec.startLabel : null,
                row.startLabel,
                inp != null ? inp.startKey : null);
            string endLabel = FirstNonEmpty(
                inp != null ? inp.endLabel : null,
                rec != null ? rec.endLabel : null,
                row.endLabel,
                inp != null ? inp.endKey : null);

            string startBlk = rec != null ? rec.startBlock : null;
            string endBlk = rec != null ? rec.endBlock : null;

            string normWire = NormalizeWireCode(wireRaw);
            TakeoffSheetKind sheet = ClassifySheet(wireRaw + " " + circuitId + " " + startLabel + " " + endLabel);
            if (sheet == TakeoffSheetKind.DnTx && string.IsNullOrEmpty(normWire)) normWire = "CAT6E";

            string pipeCode = !string.IsNullOrEmpty(pipeRaw)
                ? pipeRaw.Trim()
                : ResolvePipeCode(normWire, sheet == TakeoffSheetKind.DnTx ? "D16" : "D20", pipeRules, bindings);

            double upm = (res != null && res.unitsPerMetre.HasValue && res.unitsPerMetre.Value > 0)
                ? res.unitsPerMetre.Value
                : fallbackUpm;

            double? horizM = null;
            if (res != null && res.horizontalM.HasValue)
            {
                horizM = res.horizontalM.Value;
            }
            else if (inp != null && inp.nativeLength.HasValue && upm > 0.0)
            {
                horizM = Math.Round(inp.nativeLength.Value / upm, 3);
            }
            else if (row.liveLength.HasValue && upm > 0.0)
            {
                horizM = Math.Round(row.liveLength.Value / upm, 3);
            }

            string modeRaw = FirstNonEmpty(inp != null ? inp.routingMode : null, cfg != null ? cfg.routingMode : null, res != null ? res.routingMode : null);
            string mode = NormalizeRoutingMode(modeRaw);

            string floorId = FirstNonEmpty(inp != null ? inp.floorId : null, cfg != null ? cfg.floorId : null);
            string areaId = FirstNonEmpty(inp != null ? inp.areaId : null, cfg != null ? cfg.areaId : null);
            string floorName = ResolveFloorName(floors, floorId);
            string roomName = ResolveRoomName(floors, zones, floorId, areaId);
            if (string.IsNullOrEmpty(floorName) && floors.floors.Count == 1)
                floorName = floors.floors[0].name;

            string combinedMeta = (wireRaw + " " + circuitId + " " + startBlk + " " + startLabel + " " + endBlk + " " + endLabel).ToUpperInvariant();
            bool isAc = (cfg != null && cfg.noSharedConduit) || ContainsAcToken(combinedMeta);

            double sharedH = isAc ? 0.0 : ((inp != null && inp.sharedHorizontal.HasValue) ? inp.sharedHorizontal.Value : (rec != null ? rec.sharedHorizontal : 0.0));
            double sharedV = isAc ? 0.0 : ((inp != null && inp.sharedVertical.HasValue) ? inp.sharedVertical.Value : (rec != null ? rec.sharedVertical : 0.0));

            int tailCount = (inp != null && inp.tailCount.HasValue && inp.tailCount.Value > 0)
                ? inp.tailCount.Value
                : ((cfg != null && cfg.tailCount.HasValue && cfg.tailCount.Value > 0) ? cfg.tailCount.Value : 2);

            string startDev = InferDeviceName(startBlk + " " + startLabel, "TỦ ĐIỆN");
            string endDev = isAc
                ? "ĐIỀU HÒA"
                : InferDeviceName(endBlk + " " + endLabel, sheet == TakeoffSheetKind.NdpTx ? "TỦ ĐIỆN" : "Ổ CẮM");

            string rawStatus = FirstNonEmpty(row.status, res != null ? res.status : null);
            string mappedStatus = MapStatus034(rawStatus);
            string note = FirstNonEmpty(row.reason, row.warning);

            string outletKind = null;
            if (sheet == TakeoffSheetKind.DnTx)
            {
                if (combinedMeta.Contains("CAM")) outletKind = "CAM";
                else if (combinedMeta.Contains("WIFI")) outletKind = "WIFI";
                else outletKind = "IN";
            }

            return new BdgklRoute050
            {
                Sheet = sheet,
                SampleRow = index,
                ItemDesc = !string.IsNullOrEmpty(circuitId) ? circuitId : string.Format("Tuyến #{0} ({1} → {2})", index, startLabel ?? "?", endLabel ?? "?"),
                StartCode = startLabel,
                EndCode = endLabel,
                StartDeviceName = startDev,
                EndDeviceName = endDev,
                StartFloorName = floorName,
                StartRoomName = roomName,
                EndFloorName = floorName,
                EndRoomName = roomName,
                Mode = mode,
                HorizontalM = horizM,
                TailCount = tailCount,
                CableCount = 1,
                AkCount = 1,
                UnitCount = 1,
                PipeUnits = 1,
                IsAirConditioner = isAc,
                SharedH = sharedH,
                SharedV = sharedV,
                WireCode = normWire,
                PipeCode = pipeCode,
                ExplicitStatus = mappedStatus,
                ExplicitNote = note,
                FallbackCeilingM = res != null && res.ceilingHeightM.HasValue ? res.ceilingHeightM : (inp != null ? inp.ceilingHeight : null),
                FallbackStartHeightM = res != null && res.startHeightM.HasValue ? res.startHeightM : (inp != null ? inp.startFixedHeight : null),
                FallbackEndHeightM = res != null && res.endHeightM.HasValue ? res.endHeightM : (inp != null ? inp.endFixedHeight : null),
                OutletKind = outletKind
            };
        }

        private static BdgklRoute050 BuildRouteFromLiveEntity(
            int wireIdx,
            string layer,
            string xdataText,
            double nativeLen,
            double unitsPerMetre,
            Point3d midPt,
            Point3d startPt,
            Point3d endPt,
            Floors054 floors,
            List<ZonePolygon050> zones,
            List<BlockPlacement050> blocks,
            List<PipeRule057> pipeRules,
            BdgklPipeBindings bindings)
        {
            double? horizM = unitsPerMetre > 0.0 ? (double?)Math.Round(nativeLen / unitsPerMetre, 3) : null;

            string upper = ((layer ?? "") + " " + (xdataText ?? "")).ToUpperInvariant();
            TakeoffSheetKind sheet = ClassifySheet(upper);

            string startBlock = FindNearestBlockName(blocks, startPt, unitsPerMetre);
            string endBlock = FindNearestBlockName(blocks, endPt, unitsPerMetre);
            string blockMeta = ((startBlock ?? "") + " " + (endBlock ?? "")).ToUpperInvariant();

            bool isAc = ContainsAcToken(upper) || ContainsAcToken(blockMeta);

            string wireCode = ExtractWireCode(sheet, layer, upper);
            string pipeCode;
            string outletKind = null;

            if (sheet == TakeoffSheetKind.DnTx)
            {
                wireCode = "CAT6E";
                pipeCode = ResolvePipeCode(wireCode, "D16", pipeRules, bindings);
                if (upper.Contains("CAM") || blockMeta.Contains("CAM")) outletKind = "CAM";
                else if (upper.Contains("WIFI") || blockMeta.Contains("WIFI")) outletKind = "WIFI";
                else outletKind = "IN";
            }
            else if (sheet == TakeoffSheetKind.NdpTx)
            {
                pipeCode = ResolvePipeCode(wireCode, DefaultPipeFallback(wireCode, "D32"), pipeRules, bindings);
            }
            else
            {
                pipeCode = ResolvePipeCode(wireCode, DefaultPipeFallback(wireCode, "D20"), pipeRules, bindings);
            }

            // Room resolution via saved TVXD_BKL_ZONE_042 polygon containing midpoint
            string floorName = null;
            string roomName = null;
            var pt2d = new Point2d(midPt.X, midPt.Y);
            foreach (var z in zones)
            {
                if (PointInPolygon(pt2d, z))
                {
                    floorName = ResolveFloorName(floors, z.FloorId);
                    roomName = ResolveRoomName(floors, zones, z.FloorId, z.RoomId);
                    if (string.IsNullOrEmpty(roomName)) roomName = z.RoomName;
                    break;
                }
            }
            if (string.IsNullOrEmpty(floorName) && floors.floors.Count == 1)
            {
                floorName = floors.floors[0].name;
            }

            string startDev;
            string endDev;
            string startCode;
            string endCode;

            if (isAc)
            {
                startDev = !string.IsNullOrEmpty(startBlock) ? InferDeviceName(startBlock, "TỦ ĐIỆN") : "TỦ ĐIỆN";
                endDev = "ĐIỀU HÒA";
                startCode = !string.IsNullOrEmpty(startBlock) ? ShortCode(startBlock, "TĐP") : "TĐP";
                endCode = !string.IsNullOrEmpty(endBlock) ? ShortCode(endBlock, "ĐH-" + wireIdx) : ("ĐH-" + wireIdx);
            }
            else if (sheet == TakeoffSheetKind.DnTx)
            {
                startDev = !string.IsNullOrEmpty(startBlock) ? InferDeviceName(startBlock, "TỦ ĐIỆN") : "TỦ ĐIỆN";
                endDev = (outletKind == "CAM" || outletKind == "WIFI")
                    ? (!string.IsNullOrEmpty(endBlock) ? InferDeviceName(endBlock, "ĐÈN ÂM TRẦN") : "ĐÈN ÂM TRẦN")
                    : (!string.IsNullOrEmpty(endBlock) ? InferDeviceName(endBlock, "Ổ CẮM") : "Ổ CẮM");
                startCode = !string.IsNullOrEmpty(startBlock) ? ShortCode(startBlock, "TĐN") : "TĐN";
                endCode = !string.IsNullOrEmpty(endBlock) ? ShortCode(endBlock, outletKind + "-" + wireIdx) : (outletKind + "-" + wireIdx);
            }
            else if (sheet == TakeoffSheetKind.NdpTx)
            {
                startDev = "TỦ ĐIỆN";
                endDev = "TỦ ĐIỆN";
                startCode = !string.IsNullOrEmpty(startBlock) ? ShortCode(startBlock, "TĐT") : "TĐT";
                endCode = !string.IsNullOrEmpty(endBlock) ? ShortCode(endBlock, "TĐP-" + wireIdx) : ("TĐP-" + wireIdx);
            }
            else
            {
                bool isLight = upper.Contains("DEN") || upper.Contains("ĐÈN") || upper.Contains("CS") || upper.Contains("LIGHT") || wireCode == "2x1.5";
                startDev = !string.IsNullOrEmpty(startBlock) ? InferDeviceName(startBlock, isLight ? "CÔNG TẮC" : "TỦ ĐIỆN") : (isLight ? "CÔNG TẮC" : "TỦ ĐIỆN");
                endDev = !string.IsNullOrEmpty(endBlock) ? InferDeviceName(endBlock, isLight ? "ĐÈN ÂM TRẦN" : "Ổ CẮM") : (isLight ? "ĐÈN ÂM TRẦN" : "Ổ CẮM");
                startCode = !string.IsNullOrEmpty(startBlock) ? ShortCode(startBlock, isLight ? "CT" : "TĐP") : (isLight ? "CT" : "TĐP");
                endCode = !string.IsNullOrEmpty(endBlock) ? ShortCode(endBlock, (isLight ? "ĐÈN-" : "OC-") + wireIdx) : ((isLight ? "ĐÈN-" : "OC-") + wireIdx);
            }

            string mode = "TRẦN";
            if (upper.Contains("SAN") || upper.Contains("SÀN") || upper.Contains("FLOOR")) mode = "SÀN";
            else if (upper.Contains("TUONG") || upper.Contains("TƯỜNG") || upper.Contains("WALL")) mode = "TƯỜNG";

            string desc = string.Format("Tuyến #{0} ({1})", wireIdx, layer);
            string explicitNote = unitsPerMetre <= 0.0
                ? "INSUNITS=" + "không hỗ trợ (cần mm hoặc m)"
                : null;

            return new BdgklRoute050
            {
                Sheet = sheet,
                SampleRow = wireIdx,
                ItemDesc = desc,
                StartCode = startCode,
                EndCode = endCode,
                StartDeviceName = startDev,
                EndDeviceName = endDev,
                StartFloorName = floorName,
                StartRoomName = roomName,
                EndFloorName = floorName,
                EndRoomName = roomName,
                Mode = mode,
                HorizontalM = horizM,
                TailCount = isAc ? 2 : (sheet == TakeoffSheetKind.Bdgkl ? 2 : 2),
                CableCount = 1,
                AkCount = 1,
                UnitCount = 1,
                PipeUnits = 1,
                IsAirConditioner = isAc,
                SharedH = 0.0,
                SharedV = 0.0,
                WireCode = wireCode,
                PipeCode = pipeCode,
                ExplicitNote = explicitNote,
                OutletKind = outletKind
            };
        }

        private static bool IsCandidateWireLayer(string layer)
        {
            if (string.IsNullOrWhiteSpace(layer)) return false;
            string u = layer.Trim().ToUpperInvariant();
            if (u == BdgklZones042.LayerName || u == "RP_OUT" || u == "RP_PREVIEW" || u == "0" || u == "DEFPOINTS")
                return false;
            if (u.Contains("RANH") || u.Contains("ZONE") || u.Contains("TEXT") || u.Contains("DIM") || u.Contains("HATCH"))
                return false;
            if (u.StartsWith("E-DAY-") || u.StartsWith("E-CAP-") || u.StartsWith("DAY") || u.StartsWith("CAP") || u.StartsWith("E-") || u.StartsWith("TVXD"))
                return true;
            return u.Contains("DAY") || u.Contains("WIRE") || u.Contains("CAP") || u.Contains("DN") || u.Contains("LAN") || u.Contains("CAM");
        }

        private static TakeoffSheetKind ClassifySheet(string upperText)
        {
            if (string.IsNullOrEmpty(upperText)) return TakeoffSheetKind.Bdgkl;
            string u = upperText.ToUpperInvariant();
            if (u.Contains("CAT6") || u.Contains("LAN") || u.Contains("CAM") || u.Contains("WIFI") ||
                Regex.IsMatch(u, @"(^|[^A-Z0-9])(DN|TTLL)([^A-Z0-9]|$)"))
                return TakeoffSheetKind.DnTx;

            if (u.Contains("XLPE") || u.Contains("TDT") || u.Contains("NDP") || u.Contains("4X"))
                return TakeoffSheetKind.NdpTx;

            return TakeoffSheetKind.Bdgkl;
        }

        private static string ExtractWireCode(TakeoffSheetKind sheet, string rawLayer, string upper)
        {
            if (sheet == TakeoffSheetKind.DnTx) return "CAT6E";

            if (sheet == TakeoffSheetKind.NdpTx)
            {
                var m4 = Regex.Match(upper, @"(\d+\s*[Xx]\s*\d+(?:\.\d+)?(?:\s*\+\s*1?[XxEe]?\d+(?:\.\d+)?)?)");
                if (m4.Success)
                {
                    return m4.Groups[1].Value.Replace(" ", "").Replace("X", "x");
                }
                if (Regex.IsMatch(upper, @"(^|[^0-9])10([^0-9]|$)")) return "2x10+E10";
                if (Regex.IsMatch(upper, @"(^|[^0-9])6([^0-9]|$)")) return "2x6+E6";
                return ExtractLayerSuffix(rawLayer);
            }

            if (upper.Contains("1P5") || upper.Contains("1.5")) return "2x1.5";
            if (upper.Contains("2P5") || upper.Contains("2.5")) return "2x2.5+E2.5";
            if (Regex.IsMatch(upper, @"(^|[^0-9.])10([^0-9.]|$)")) return "2x10+E10";
            if (Regex.IsMatch(upper, @"(^|[^0-9.])6([^0-9.]|$)")) return "2x6+E6";
            if (Regex.IsMatch(upper, @"(^|[^0-9.])4([^0-9.]|$)")) return "2x4+E4";
            return ExtractLayerSuffix(rawLayer);
        }

        private static string ExtractLayerSuffix(string layer)
        {
            if (string.IsNullOrWhiteSpace(layer)) return "2x2.5+E2.5";
            int dash = layer.LastIndexOf('-');
            if (dash >= 0 && dash < layer.Length - 1)
                return layer.Substring(dash + 1).Trim();
            int under = layer.LastIndexOf('_');
            if (under >= 0 && under < layer.Length - 1)
                return layer.Substring(under + 1).Trim();
            return layer.Trim();
        }

        private static string NormalizeWireCode(string wireRaw)
        {
            if (string.IsNullOrWhiteSpace(wireRaw)) return "";
            string u = wireRaw.Trim().ToUpperInvariant();
            if (u.Contains("CAT6")) return "CAT6E";
            if (u.Contains("2X10+E10") || u.Contains("2X(1X10)-E10") || u.Contains("PVC_10") || u == "10") return "2x10+E10";
            if (u.Contains("2X6+E6") || u.Contains("2X(1X6)-E6") || u.Contains("PVC_6") || u == "6") return "2x6+E6";
            if (u.Contains("2X4+E4") || u.Contains("2X(1X4)-E4") || u.Contains("PVC_4") || u == "4") return "2x4+E4";
            if (u.Contains("2X2.5+E2.5") || u.Contains("2X(1X2.5)-E2.5") || u.Contains("2P5") || u == "2.5") return "2x2.5+E2.5";
            if (u.Contains("2X1.5") || u.Contains("2X(1X1.5)") || u.Contains("1P5") || u == "1.5") return "2x1.5";
            return wireRaw.Trim();
        }

        private static string ResolvePipeCode(string wireCode, string fallbackPipe, List<PipeRule057> pipeRules, BdgklPipeBindings bindings)
        {
            if (bindings != null && !string.IsNullOrEmpty(wireCode))
            {
                var b = bindings.Resolve(wireCode, "");
                if (b != null && !string.IsNullOrEmpty(b.Pipe)) return b.Pipe;
            }
            if (pipeRules != null && !string.IsNullOrEmpty(wireCode))
            {
                string key = PipeRules057.Key(wireCode);
                foreach (var r in pipeRules)
                {
                    if (r == null || string.IsNullOrEmpty(r.wire) || string.IsNullOrEmpty(r.pipe)) continue;
                    string rk = PipeRules057.Key(r.wire);
                    if (rk == key) return r.pipe;
                }
                foreach (var r in pipeRules)
                {
                    if (r == null || string.IsNullOrEmpty(r.wire) || string.IsNullOrEmpty(r.pipe)) continue;
                    string rk = PipeRules057.Key(r.wire);
                    if (!string.IsNullOrEmpty(key) && rk.Contains(key))
                        return r.pipe;
                }
            }
            return fallbackPipe;
        }

        private static string DefaultPipeFallback(string wireCode, string fallback)
        {
            if (string.IsNullOrEmpty(wireCode)) return fallback;
            string u = wireCode.ToUpperInvariant();
            if (u.Contains("1.5") || u.Contains("CAT6")) return "D16";
            if (u.Contains("2.5")) return "D20";
            if (u.Contains("4X6") || u.Contains("4X10") || u.Contains("2X10") || u.Contains("3X10")) return "D32";
            if (u.Contains("4X16") || u.Contains("3X16")) return "D40";
            if (u.Contains("4") || u.Contains("6")) return "D25";
            return fallback;
        }

        private static bool ContainsAcToken(string upperText)
        {
            if (string.IsNullOrEmpty(upperText)) return false;
            return upperText.Contains("ĐH") || upperText.Contains("DIEU HOA") || upperText.Contains("ĐIỀU HÒA") ||
                Regex.IsMatch(upperText, @"(^|[^A-Z0-9])(AC|DH)([^A-Z0-9]|$)");
        }

        private static string InferDeviceName(string text, string fallback)
        {
            if (string.IsNullOrWhiteSpace(text)) return fallback;
            string u = text.ToUpperInvariant();
            if (ContainsAcToken(u)) return "ĐIỀU HÒA";
            if (u.Contains("TỦ") || u.Contains("TĐT") || u.Contains("TĐP") || u.Contains("TĐN") ||
                Regex.IsMatch(u, @"(^|[^A-Z0-9])(TD|TDP|TDT|DB|MDB)([^A-Z0-9]|$)"))
                return "TỦ ĐIỆN";
            if (u.Contains("CÔNG TẮC") || u.Contains("CONG TAC") || Regex.IsMatch(u, @"(^|[^A-Z0-9])(CT|SW)([^A-Z0-9]|$)"))
                return "CÔNG TẮC";
            if (u.Contains("ĐÈN TƯỜNG") || u.Contains("WALL")) return "ĐÈN TƯỜNG";
            if (u.Contains("ỐP TRẦN") || u.Contains("OP TRAN")) return "ĐÈN ỐP TRẦN";
            if (u.Contains("ĐÈN TREO") || u.Contains("PENDANT")) return "ĐÈN TREO";
            if (u.Contains("ĐÈN") || u.Contains("DEN") || u.Contains("LIGHT") || Regex.IsMatch(u, @"(^|[^A-Z0-9])(DL|LT)([^A-Z0-9]|$)"))
                return "ĐÈN ÂM TRẦN";
            if (u.Contains("Ổ CẮM") || u.Contains("O CAM") || u.Contains("SOCKET") || u.Contains("LAN") ||
                Regex.IsMatch(u, @"(^|[^A-Z0-9])(OC|SK)([^A-Z0-9]|$)"))
                return "Ổ CẮM";
            return fallback;
        }

        private static string ShortCode(string blockName, string fallback)
        {
            if (string.IsNullOrWhiteSpace(blockName)) return fallback;
            string trimmed = blockName.Trim();
            return trimmed.Length <= 24 ? trimmed : trimmed.Substring(0, 24);
        }

        private static string ReadBlockEffectiveName(Transaction tr, BlockReference br)
        {
            try
            {
                ObjectId btrId = br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord;
                if (btrId.IsNull) return br.Name;
                var btr = tr.GetObject(btrId, OpenMode.ForRead) as BlockTableRecord;
                return btr != null ? btr.Name : br.Name;
            }
            catch
            {
                return br.Name;
            }
        }

        private static string FindNearestBlockName(List<BlockPlacement050> blocks, Point3d pt, double unitsPerMetre)
        {
            if (blocks == null || blocks.Count == 0) return null;
            double tol = unitsPerMetre > 0.0 ? 1.5 * unitsPerMetre : 1500.0;
            double tolSq = tol * tol;
            double bestSq = tolSq;
            string bestName = null;
            foreach (var b in blocks)
            {
                double dx = b.Position.X - pt.X;
                double dy = b.Position.Y - pt.Y;
                double dSq = dx * dx + dy * dy;
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    bestName = b.Name;
                }
            }
            return bestName;
        }

        private static string ReadAllXDataStrings(Entity ent)
        {
            try
            {
                using (var rb = ent.XData)
                {
                    if (rb == null) return "";
                    var sb = new StringBuilder();
                    foreach (TypedValue tv in rb)
                    {
                        if (tv.Value != null)
                        {
                            if (sb.Length > 0) sb.Append(' ');
                            sb.Append(tv.Value.ToString());
                        }
                    }
                    return sb.ToString();
                }
            }
            catch
            {
                return "";
            }
        }

        private static bool PointInPolygon(Point2d pt, ZonePolygon050 zone)
        {
            if (zone == null || zone.PolyPoints == null || zone.PolyPoints.Length < 3) return false;
            if (pt.X < zone.Bounds.MinPoint.X - 1e-6 || pt.X > zone.Bounds.MaxPoint.X + 1e-6 ||
                pt.Y < zone.Bounds.MinPoint.Y - 1e-6 || pt.Y > zone.Bounds.MaxPoint.Y + 1e-6)
                return false;

            bool inside = false;
            var pts = zone.PolyPoints;
            int n = pts.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                double xi = pts[i].X, yi = pts[i].Y;
                double xj = pts[j].X, yj = pts[j].Y;
                bool intersect = ((yi > pt.Y) != (yj > pt.Y)) &&
                    (pt.X < (xj - xi) * (pt.Y - yi) / ((yj - yi) == 0.0 ? 1e-12 : (yj - yi)) + xi);
                if (intersect) inside = !inside;
            }
            return inside;
        }

        private static string ResolveFloorName(Floors054 floors, string floorId)
        {
            if (floors == null || string.IsNullOrEmpty(floorId)) return null;
            var fl = floors.floors.FirstOrDefault(f => string.Equals(f.id, floorId, StringComparison.OrdinalIgnoreCase) ||
                                                       string.Equals(f.name, floorId, StringComparison.OrdinalIgnoreCase));
            return fl != null ? fl.name : null;
        }

        private static string ResolveRoomName(Floors054 floors, List<ZonePolygon050> zones, string floorId, string roomId)
        {
            if (floors != null && !string.IsNullOrEmpty(roomId))
            {
                foreach (var fl in floors.floors)
                {
                    if (!string.IsNullOrEmpty(floorId) && !string.Equals(fl.id, floorId, StringComparison.OrdinalIgnoreCase))
                        continue;
                    var rm = fl.rooms.FirstOrDefault(r => string.Equals(r.id, roomId, StringComparison.OrdinalIgnoreCase) ||
                                                          string.Equals(r.name, roomId, StringComparison.OrdinalIgnoreCase));
                    if (rm != null) return rm.name;
                }
            }
            if (zones != null && !string.IsNullOrEmpty(roomId))
            {
                var z = zones.FirstOrDefault(x => string.Equals(x.RoomId, roomId, StringComparison.OrdinalIgnoreCase));
                if (z != null && !string.IsNullOrEmpty(z.RoomName)) return z.RoomName;
            }
            return null;
        }

        private static string NormalizeRoutingMode(string modeRaw)
        {
            if (string.IsNullOrWhiteSpace(modeRaw)) return "TRẦN";
            string u = modeRaw.Trim().ToUpperInvariant();
            if (u == "CEILING" || u == "TRẦN" || u == "TRAN") return "TRẦN";
            if (u == "FLOOR" || u == "SÀN" || u == "SAN") return "SÀN";
            if (u == "WALL" || u == "TƯỜNG" || u == "TUONG") return "TƯỜNG";
            return modeRaw.Trim();
        }

        private static string MapStatus034(string status)
        {
            if (string.IsNullOrEmpty(status)) return null;
            string u = status.Trim().ToUpperInvariant();
            if (u == "OK" || u == "PASS") return "PASS";
            return u;
        }

        private static double GetUnitsPerMetreCad034(UnitsValue unit)
        {
            if (unit == UnitsValue.Millimeters) return 1000.0;
            if (unit == UnitsValue.Centimeters) return 100.0;
            if (unit == UnitsValue.Meters) return 1.0;
            return 0.0;
        }

        private static string FirstNonEmpty(params string[] values)
        {
            if (values == null) return null;
            foreach (var v in values)
            {
                if (!string.IsNullOrWhiteSpace(v)) return v.Trim();
            }
            return null;
        }
    }

    public static class BdgklOpenXmlExporter050
    {
        public static void ExportWorkbook(string path, Floors054 model, TakeoffCalculationResult050 calc, double panelTailPerEndM)
        {
            BdgklSplitView050.EnsureOpenXmlResolver();
            BdgklOpenXmlWorker050.ExportWorkbookInternal(path, model, calc, panelTailPerEndM);
        }

        public static List<string> ValidateWorkbook(string path)
        {
            BdgklSplitView050.EnsureOpenXmlResolver();
            return BdgklOpenXmlWorker050.ValidateWorkbookInternal(path);
        }
    }

    internal static class BdgklOpenXmlWorker050
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string Num(double v) { return v.ToString("0.########", Inv); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ExportWorkbookInternal(string path, Floors054 model, TakeoffCalculationResult050 calc, double panelTailPerEndM)
        {
            if (model == null) throw new ArgumentNullException("model");
            if (calc == null) throw new ArgumentNullException("calc");

            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (File.Exists(path)) File.Delete(path);

            using (var doc = OxPack.SpreadsheetDocument.Create(path, Ox.SpreadsheetDocumentType.Workbook))
            {
                var wbPart = doc.AddWorkbookPart();
                wbPart.Workbook = new Oxs.Workbook();

                var styles = wbPart.AddNewPart<OxPack.WorkbookStylesPart>();
                styles.Stylesheet = BuildStylesheet();
                styles.Stylesheet.Save();

                var sheets = wbPart.Workbook.AppendChild(new Oxs.Sheets());
                uint sid = 1;

                AddDmDiemSheet(wbPart, sheets, ref sid, model);
                AddBdgklSheet(wbPart, sheets, ref sid, model, calc.BdgklRows);
                AddDnTxSheet(wbPart, sheets, ref sid, calc.DnTxRows, calc.DistinctOutlets);
                AddNdpTxSheet(wbPart, sheets, ref sid, calc.NdpTxRows, panelTailPerEndM);
                AddThklSheet(wbPart, sheets, ref sid, calc);

                wbPart.Workbook.CalculationProperties = new Oxs.CalculationProperties
                {
                    CalculationId = 191029U,
                    FullCalculationOnLoad = true
                };
                wbPart.Workbook.Save();
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static List<string> ValidateWorkbookInternal(string path)
        {
            var errors = new List<string>();
            using (var doc = OxPack.SpreadsheetDocument.Open(path, false))
            {
                var validator = new OxVal.OpenXmlValidator(Ox.FileFormatVersions.Office2016);
                foreach (var e in validator.Validate(doc))
                {
                    errors.Add((e.Path != null ? e.Path.XPath : "") + " | " + e.Description);
                }
            }
            return errors;
        }

        private static Oxs.Stylesheet BuildStylesheet()
        {
            var numFmts = new Oxs.NumberingFormats(
                new Oxs.NumberingFormat { NumberFormatId = 164U, FormatCode = "0.00" }
            );
            var fonts = new Oxs.Fonts(
                new Oxs.Font(new Oxs.FontSize { Val = 9.5 }, new Oxs.FontName { Val = "Times New Roman" }),
                new Oxs.Font(new Oxs.Bold(), new Oxs.FontSize { Val = 12 }, new Oxs.Color { Rgb = "FF1F4E78" }, new Oxs.FontName { Val = "Times New Roman" }),
                new Oxs.Font(new Oxs.Bold(), new Oxs.FontSize { Val = 9 }, new Oxs.Color { Rgb = "FFFFFFFF" }, new Oxs.FontName { Val = "Times New Roman" }),
                new Oxs.Font(new Oxs.Bold(), new Oxs.FontSize { Val = 9.5 }, new Oxs.Color { Rgb = "FF1F4E78" }, new Oxs.FontName { Val = "Times New Roman" }),
                new Oxs.Font(new Oxs.Bold(), new Oxs.FontSize { Val = 9 }, new Oxs.Color { Rgb = "FF9C0006" }, new Oxs.FontName { Val = "Times New Roman" }),
                new Oxs.Font(new Oxs.FontSize { Val = 9.5 }, new Oxs.Color { Rgb = "FF0055AA" }, new Oxs.FontName { Val = "Times New Roman" }),
                new Oxs.Font(new Oxs.Bold(), new Oxs.FontSize { Val = 9 }, new Oxs.Color { Rgb = "FF276221" }, new Oxs.FontName { Val = "Times New Roman" })
            );
            var fills = new Oxs.Fills(
                new Oxs.Fill(new Oxs.PatternFill { PatternType = Oxs.PatternValues.None }),
                new Oxs.Fill(new Oxs.PatternFill { PatternType = Oxs.PatternValues.Gray125 }),
                new Oxs.Fill(new Oxs.PatternFill(new Oxs.ForegroundColor { Rgb = "FF1F4E78" }) { PatternType = Oxs.PatternValues.Solid }),
                new Oxs.Fill(new Oxs.PatternFill(new Oxs.ForegroundColor { Rgb = "FFD9E1F2" }) { PatternType = Oxs.PatternValues.Solid }),
                new Oxs.Fill(new Oxs.PatternFill(new Oxs.ForegroundColor { Rgb = "FFFFF2CC" }) { PatternType = Oxs.PatternValues.Solid }),
                new Oxs.Fill(new Oxs.PatternFill(new Oxs.ForegroundColor { Rgb = "FF186677" }) { PatternType = Oxs.PatternValues.Solid }),
                new Oxs.Fill(new Oxs.PatternFill(new Oxs.ForegroundColor { Rgb = "FF2E6B4E" }) { PatternType = Oxs.PatternValues.Solid }),
                new Oxs.Fill(new Oxs.PatternFill(new Oxs.ForegroundColor { Rgb = "FF8C6200" }) { PatternType = Oxs.PatternValues.Solid }),
                new Oxs.Fill(new Oxs.PatternFill(new Oxs.ForegroundColor { Rgb = "FFE2EFDA" }) { PatternType = Oxs.PatternValues.Solid })
            );
            var thinSide = new Ox.EnumValue<Oxs.BorderStyleValues>(Oxs.BorderStyleValues.Thin);
            var thinColor = new Oxs.Color { Rgb = "FFBFBFBF" };
            var borders = new Oxs.Borders(
                new Oxs.Border(new Oxs.LeftBorder(), new Oxs.RightBorder(), new Oxs.TopBorder(), new Oxs.BottomBorder(), new Oxs.DiagonalBorder()),
                new Oxs.Border(
                    new Oxs.LeftBorder((Oxs.Color)thinColor.CloneNode(true)) { Style = thinSide },
                    new Oxs.RightBorder((Oxs.Color)thinColor.CloneNode(true)) { Style = thinSide },
                    new Oxs.TopBorder((Oxs.Color)thinColor.CloneNode(true)) { Style = thinSide },
                    new Oxs.BottomBorder((Oxs.Color)thinColor.CloneNode(true)) { Style = thinSide },
                    new Oxs.DiagonalBorder()
                )
            );
            var cellStyleXfs = new Oxs.CellStyleFormats(
                new Oxs.CellFormat { NumberFormatId = 0U, FontId = 0U, FillId = 0U, BorderId = 0U }
            );
            var cellXfs = new Oxs.CellFormats(
                new Oxs.CellFormat { NumberFormatId = 0U, FontId = 0U, FillId = 0U, BorderId = 0U, FormatId = 0U },
                new Oxs.CellFormat { NumberFormatId = 0U, FontId = 1U, FillId = 0U, BorderId = 0U, FormatId = 0U, ApplyFont = true },
                new Oxs.CellFormat { NumberFormatId = 0U, FontId = 2U, FillId = 2U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyFill = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Oxs.Alignment { Horizontal = Oxs.HorizontalAlignmentValues.Center, Vertical = Oxs.VerticalAlignmentValues.Center, WrapText = true } },
                new Oxs.CellFormat { NumberFormatId = 0U, FontId = 3U, FillId = 3U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyFill = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Oxs.Alignment { Horizontal = Oxs.HorizontalAlignmentValues.Left, Vertical = Oxs.VerticalAlignmentValues.Center, WrapText = true } },
                new Oxs.CellFormat { NumberFormatId = 0U, FontId = 0U, FillId = 0U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Oxs.Alignment { Horizontal = Oxs.HorizontalAlignmentValues.Left, Vertical = Oxs.VerticalAlignmentValues.Center, WrapText = true } },
                new Oxs.CellFormat { NumberFormatId = 0U, FontId = 0U, FillId = 0U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Oxs.Alignment { Horizontal = Oxs.HorizontalAlignmentValues.Center, Vertical = Oxs.VerticalAlignmentValues.Center } },
                new Oxs.CellFormat { NumberFormatId = 164U, FontId = 0U, FillId = 0U, BorderId = 1U, FormatId = 0U, ApplyNumberFormat = true, ApplyFont = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Oxs.Alignment { Horizontal = Oxs.HorizontalAlignmentValues.Right, Vertical = Oxs.VerticalAlignmentValues.Center } },
                new Oxs.CellFormat { NumberFormatId = 1U, FontId = 0U, FillId = 0U, BorderId = 1U, FormatId = 0U, ApplyNumberFormat = true, ApplyFont = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Oxs.Alignment { Horizontal = Oxs.HorizontalAlignmentValues.Center, Vertical = Oxs.VerticalAlignmentValues.Center } },
                new Oxs.CellFormat { NumberFormatId = 0U, FontId = 4U, FillId = 4U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyFill = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Oxs.Alignment { Horizontal = Oxs.HorizontalAlignmentValues.Center, Vertical = Oxs.VerticalAlignmentValues.Center } },
                new Oxs.CellFormat { NumberFormatId = 0U, FontId = 2U, FillId = 5U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyFill = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Oxs.Alignment { Horizontal = Oxs.HorizontalAlignmentValues.Center, Vertical = Oxs.VerticalAlignmentValues.Center, WrapText = true } },
                new Oxs.CellFormat { NumberFormatId = 0U, FontId = 2U, FillId = 6U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyFill = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Oxs.Alignment { Horizontal = Oxs.HorizontalAlignmentValues.Center, Vertical = Oxs.VerticalAlignmentValues.Center, WrapText = true } },
                new Oxs.CellFormat { NumberFormatId = 0U, FontId = 2U, FillId = 7U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyFill = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Oxs.Alignment { Horizontal = Oxs.HorizontalAlignmentValues.Center, Vertical = Oxs.VerticalAlignmentValues.Center, WrapText = true } },
                new Oxs.CellFormat { NumberFormatId = 0U, FontId = 5U, FillId = 0U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Oxs.Alignment { Horizontal = Oxs.HorizontalAlignmentValues.Center, Vertical = Oxs.VerticalAlignmentValues.Center } },
                new Oxs.CellFormat { NumberFormatId = 164U, FontId = 5U, FillId = 0U, BorderId = 1U, FormatId = 0U, ApplyNumberFormat = true, ApplyFont = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Oxs.Alignment { Horizontal = Oxs.HorizontalAlignmentValues.Right, Vertical = Oxs.VerticalAlignmentValues.Center } },
                new Oxs.CellFormat { NumberFormatId = 0U, FontId = 6U, FillId = 8U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyFill = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Oxs.Alignment { Horizontal = Oxs.HorizontalAlignmentValues.Center, Vertical = Oxs.VerticalAlignmentValues.Center } }
            );
            var cellStyles = new Oxs.CellStyles(
                new Oxs.CellStyle { Name = "Normal", FormatId = 0U, BuiltinId = 0U }
            );
            return new Oxs.Stylesheet(numFmts, fonts, fills, borders, cellStyleXfs, cellXfs, cellStyles);
        }

        private static OxPack.WorksheetPart CreateSheet(OxPack.WorkbookPart wbPart, Oxs.Sheets sheets, ref uint sid, string name, double[] colWidths, out Oxs.SheetData data, out Oxs.MergeCells merges)
        {
            var part = wbPart.AddNewPart<OxPack.WorksheetPart>();
            var ws = new Oxs.Worksheet();
            if (colWidths != null && colWidths.Length > 0)
            {
                var cols = new Oxs.Columns();
                for (int i = 0; i < colWidths.Length; i++)
                {
                    if (colWidths[i] <= 0) continue;
                    cols.Append(new Oxs.Column { Min = (uint)(i + 1), Max = (uint)(i + 1), Width = colWidths[i], CustomWidth = true });
                }
                ws.Append(cols);
            }
            data = new Oxs.SheetData();
            ws.Append(data);
            merges = new Oxs.MergeCells();
            ws.Append(merges);
            part.Worksheet = ws;
            sheets.Append(new Oxs.Sheet { Id = wbPart.GetIdOfPart(part), SheetId = sid++, Name = name });
            return part;
        }

        private static void AddMerge(Oxs.MergeCells merges, string range)
        {
            merges.Append(new Oxs.MergeCell { Reference = range });
        }

        private static void FinalizeMerges(OxPack.WorksheetPart part, Oxs.MergeCells merges)
        {
            if (merges.Count() == 0) merges.Remove();
            else merges.Count = (uint)merges.Count();
            part.Worksheet.Save();
        }

        private static Oxs.Row EnsureRow(Oxs.SheetData data, uint rowIndex, double? height)
        {
            var r = new Oxs.Row { RowIndex = rowIndex };
            if (height.HasValue) { r.Height = height.Value; r.CustomHeight = true; }
            data.Append(r);
            return r;
        }

        private static void SetText(Oxs.Row row, string col, string val, uint style)
        {
            row.Append(new Oxs.Cell
            {
                CellReference = col + row.RowIndex.Value,
                DataType = Oxs.CellValues.InlineString,
                StyleIndex = style,
                InlineString = new Oxs.InlineString(new Oxs.Text(val ?? ""))
            });
        }

        private static void SetNum(Oxs.Row row, string col, double val, uint style)
        {
            row.Append(new Oxs.Cell
            {
                CellReference = col + row.RowIndex.Value,
                DataType = Oxs.CellValues.Number,
                StyleIndex = style,
                CellValue = new Oxs.CellValue(Num(val))
            });
        }

        private static void SetFormulaNum(Oxs.Row row, string col, string formula, double cached, uint style)
        {
            row.Append(new Oxs.Cell
            {
                CellReference = col + row.RowIndex.Value,
                StyleIndex = style,
                CellFormula = new Oxs.CellFormula(formula),
                CellValue = new Oxs.CellValue(Num(cached))
            });
        }

        private static void SetFormulaText(Oxs.Row row, string col, string formula, string cached, uint style)
        {
            row.Append(new Oxs.Cell
            {
                CellReference = col + row.RowIndex.Value,
                DataType = Oxs.CellValues.String,
                StyleIndex = style,
                CellFormula = new Oxs.CellFormula(formula),
                CellValue = new Oxs.CellValue(cached ?? "")
            });
        }

        private static void AddDmDiemSheet(OxPack.WorkbookPart wbPart, Oxs.Sheets sheets, ref uint sid, Floors054 model)
        {
            Oxs.SheetData d; Oxs.MergeCells merges;
            double[] widths = { 11.4, 30.0, 15.3, 15.0, 15.0, 12.0, 10.0, 10.0, 4.0, 12.0, 11.4, 15.0, 15.0, 15.0 };
            var part = CreateSheet(wbPart, sheets, ref sid, "DM.DIEM", widths, out d, out merges);

            var r1 = EnsureRow(d, 1, 24);
            SetText(r1, "A", "DANH MỤC THIẾT BỊ & CAO ĐỘ TẦNG ĐỒNG BỘ TỪ FLOORS054 (TASK-0050)", 1);
            AddMerge(merges, "A1:N1");

            var r5 = EnsureRow(d, 5, 26);
            SetText(r5, "A", "Mã", 2);
            SetText(r5, "B", "Tên thiết bị (Floors054)", 2);
            SetText(r5, "C", "Cách lấy cao độ", 2);
            SetText(r5, "D", "Cao độ chung (m)", 2);
            SetText(r5, "E", "Ghi chú riêng phòng", 2);
            SetText(r5, "J", "Tầng", 2);
            SetText(r5, "K", "Sử dụng", 2);
            SetText(r5, "L", "H sàn → trần (m)", 2);
            SetText(r5, "M", "Cao độ sàn HT (m)", 2);
            SetText(r5, "N", "Cao độ tuyến ngang (m)", 2);

            decimal[] elevs = model.Elevations();
            int rowCount = Math.Max(model.devices.Count, model.floors.Count);
            for (int i = 0; i < rowCount; i++)
            {
                var r = EnsureRow(d, (uint)(6 + i), 20);
                if (i < model.devices.Count)
                {
                    var dev = model.devices[i];
                    var styleInfo = DeviceHeightsPanel033.ClassifyDevice(dev.name);
                    var roomOverrides = new List<string>();
                    foreach (var fl in model.floors)
                    {
                        foreach (var rm in fl.rooms)
                        {
                            decimal rh;
                            if (rm.heights.TryGetValue(dev.id, out rh))
                                roomOverrides.Add(string.Format(Inv, "{0}:{1:0.##}m", rm.name, rh));
                        }
                    }

                    SetText(r, "A", styleInfo.Code, 5);
                    SetText(r, "B", dev.name, 4);
                    SetText(r, "C", dev.height.HasValue ? "CỐ ĐỊNH" : (roomOverrides.Count > 0 ? "THEO PHÒNG" : "CHƯA GÁN"), dev.height.HasValue ? 5U : 8U);
                    if (dev.height.HasValue) SetNum(r, "D", (double)dev.height.Value, 13);
                    else SetText(r, "D", "", 8);
                    SetText(r, "E", roomOverrides.Count > 0 ? string.Join(", ", roomOverrides.ToArray()) : "Mặc định chung", 4);
                }

                if (i < model.floors.Count)
                {
                    var fl = model.floors[i];
                    SetText(r, "J", fl.name, 5);
                    SetText(r, "K", "CÓ", 5);
                    if (fl.ceilingHeight.HasValue) SetNum(r, "L", (double)fl.ceilingHeight.Value, 13);
                    else SetText(r, "L", "", 8);
                    SetNum(r, "M", (double)elevs[i], 6);
                    if (fl.routeHeight.HasValue) SetNum(r, "N", (double)fl.routeHeight.Value, 13);
                    else SetText(r, "N", "", 4);
                }
            }

            FinalizeMerges(part, merges);
        }

        private static void AddBdgklSheet(OxPack.WorkbookPart wbPart, Oxs.Sheets sheets, ref uint sid, Floors054 model, List<CalculatedRoute050> rows)
        {
            Oxs.SheetData d; Oxs.MergeCells merges;
            double[] widths = {
                7.6, 34.0, 9.5, 10.5, 10.4, 10.5, 10.5, 10.5, 10.5, 11.1, 9.5, 8.6, 9.5, 11.5, 12.0,
                11.1, 11.1, 11.1, 12.4, 11.1, 9.7, 10.6, 9.9, 10.4, 11.1,
                9.9, 9.9, 9.9, 9.9, 9.9, 9.9, 9.9, 9.9, 16.1, 11.0, 34.0, 11.4
            };
            var part = CreateSheet(wbPart, sheets, ref sid, "BDGKL", widths, out d, out merges);

            var r1 = EnsureRow(d, 1, 24);
            SetText(r1, "A", "BẢNG DIỄN GIẢI KHỐI LƯỢNG DÂY DẪN VÀ ỐNG LUỒN (BDGKL - TASK-0050)", 1);
            AddMerge(merges, "A1:AK1");

            var r4 = EnsureRow(d, 4, 20);
            SetText(r4, "B", "H sàn → trần Tầng 1 (m)", 3);
            if (model.floors.Count > 0 && model.floors[0].ceilingHeight.HasValue)
                SetFormulaNum(r4, "C", "'DM.DIEM'!L6", (double)model.floors[0].ceilingHeight.Value, 6);
            else
                SetText(r4, "C", "", 8);

            var r5 = EnsureRow(d, 5, 20);
            SetText(r5, "B", "H sàn → trần Tầng 2 (m)", 3);
            if (model.floors.Count > 1 && model.floors[1].ceilingHeight.HasValue)
                SetFormulaNum(r5, "C", "'DM.DIEM'!L7", (double)model.floors[1].ceilingHeight.Value, 6);
            else
                SetText(r5, "C", "", 8);

            var r7 = EnsureRow(d, 7, 20);
            SetText(r7, "B", "Chiều dài 1 đầu dây chờ (m)", 3); SetNum(r7, "C", BdgklCalculator050.DefaultTailPerEndM, 6);
            var r8 = EnsureRow(d, 8, 20);
            SetText(r8, "B", "Hệ số uốn cong", 3); SetNum(r8, "C", BdgklCalculator050.BendFactor, 6);

            var r10 = EnsureRow(d, 10, 30);
            string[] h10 = {
                "STT","Hạng mục / Diễn giải","Điểm đầu","Điểm cuối","Hướng đi","KC mặt bằng (m)",
                "H sàn→trần (m)","Cao độ đầu (m)","Cao độ cuối (m)","Đoạn đứng (m)","K bổ sung (m)",
                "Số đầu chờ","Dây chờ (m)","Tổng dài tuyến (m)","Loại dây",
                "DÂY DẪN Cu/PVC (m tuyến)","","","","",
                "Cỡ ống","Trùng ngang (m)","Trùng đứng (m)","Ống ngang (m)","Ống đứng (m)",
                "ỐNG ĐI CHÌM – ÂM TƯỜNG","","","",
                "ỐNG ĐI NỔI – TRÊN TRẦN/SÀN","","","",
                "Trạng thái","J hình học C# (m)","Chênh K / Ghi chú","Số ổ gom (AK)"
            };
            string[] cols = {
                "A","B","C","D","E","F","G","H","I","J","K","L","M","N","O",
                "P","Q","R","S","T","U","V","W","X","Y","Z","AA","AB","AC","AD","AE","AF","AG",
                "AH","AI","AJ","AK"
            };
            for (int i = 0; i < h10.Length; i++)
            {
                uint hs = (i >= 15 && i <= 19) ? 9U : (i >= 25 && i <= 28) ? 10U : (i >= 29 && i <= 32) ? 11U : 2U;
                SetText(r10, cols[i], h10[i], hs);
            }

            var r11 = EnsureRow(d, 11, 20);
            var sub11 = new Dictionary<string, string> {
                {"P","2x10+E10"},{"Q","2x6+E6"},{"R","2x4+E4"},{"S","2x2.5+E2.5"},{"T","2x1.5"},
                {"Z","D32"},{"AA","D25"},{"AB","D20"},{"AC","D16"},
                {"AD","D32"},{"AE","D25"},{"AF","D20"},{"AG","D16"}
            };
            for (int i = 0; i < cols.Length; i++)
            {
                uint hs = (i >= 15 && i <= 19) ? 9U : (i >= 25 && i <= 28) ? 10U : (i >= 29 && i <= 32) ? 11U : 2U;
                string txt = sub11.ContainsKey(cols[i]) ? sub11[cols[i]] : "";
                SetText(r11, cols[i], txt, hs);
            }

            foreach (var m in new[] {
                "A10:A11","B10:B11","C10:C11","D10:D11","E10:E11","F10:F11","G10:G11","H10:H11","I10:I11","J10:J11","K10:K11","L10:L11","M10:M11","N10:N11","O10:O11",
                "P10:T10","U10:U11","V10:V11","W10:W11","X10:X11","Y10:Y11","Z10:AC10","AD10:AG10","AH10:AH11","AI10:AI11","AJ10:AJ11","AK10:AK11"
            })
                AddMerge(merges, m);

            for (int idx = 0; idx < rows.Count; idx++)
            {
                var calc = rows[idx];
                var c = calc.Def;
                uint n = (uint)(15 + idx);
                var r = EnsureRow(d, n, 19);

                SetNum(r, "A", calc.Stt, 7);
                SetText(r, "B", c.ItemDesc, 4);
                SetText(r, "C", c.StartCode, 12);
                SetText(r, "D", c.EndCode, 12);
                SetText(r, "E", c.Mode, 12);
                if (c.HorizontalM.HasValue) SetNum(r, "F", c.HorizontalM.Value, 13); else SetText(r, "F", "", 8);
                if (calc.CeilingM.HasValue) SetNum(r, "G", calc.CeilingM.Value, 6); else SetText(r, "G", "", 8);
                if (calc.StartHeightM.HasValue) SetNum(r, "H", calc.StartHeightM.Value, 6); else SetText(r, "H", "", 8);
                if (calc.EndHeightM.HasValue) SetNum(r, "I", calc.EndHeightM.Value, 6); else SetText(r, "I", "", 8);

                string jFormula = string.Format(Inv,
                    "IF(OR(F{0}=\"\",NOT(ISNUMBER(H{0})),NOT(ISNUMBER(I{0})),AND(E{0}=\"TRẦN\",NOT(ISNUMBER(G{0})))),0," +
                    "IF(E{0}=\"TRẦN\",(G{0}-H{0})+(G{0}-I{0}),IF(E{0}=\"SÀN\",H{0}+I{0},IF(E{0}=\"TƯỜNG\",ABS(H{0}-I{0}),0)))+" +
                    "IF(N(AK{0})>1,(AK{0}-1)*IF(E{0}=\"SÀN\",2*I{0},IF(E{0}=\"TRẦN\",2*(G{0}-I{0}),0)),0)+IF(K{0}=\"\",0,K{0}))", n);
                SetFormulaNum(r, "J", jFormula, calc.VerticalM, 6);

                if (!string.IsNullOrEmpty(c.KFormula)) SetFormulaNum(r, "K", c.KFormula, c.KManual ?? 0.0, 13);
                else if (c.KManual.HasValue) SetNum(r, "K", c.KManual.Value, 13);
                else SetText(r, "K", "", 4);

                SetNum(r, "L", c.TailCount, 7);
                SetFormulaNum(r, "M", string.Format(Inv, "IF(F{0}=\"\",0,L{0}*$C$7)", n), calc.TailM, 6);
                SetFormulaNum(r, "N", string.Format(Inv, "IF(F{0}=\"\",0,F{0}+J{0}+M{0})", n), calc.OneRunM, 6);
                SetText(r, "O", c.WireCode, 5);

                string[] wireCols = { "P", "Q", "R", "S", "T" };
                for (int w = 0; w < wireCols.Length; w++)
                {
                    double wVal = (calc.Status == "PASS" && string.Equals(c.WireCode, BdgklCalculator050.BdgklWireColumns[w], StringComparison.OrdinalIgnoreCase)) ? calc.TotalWireM : 0.0;
                    SetFormulaNum(r, wireCols[w], string.Format(Inv, "IF(AND($AH{0}=\"PASS\",$O{0}={1}$11),$N{0},0)", n, wireCols[w]), wVal, 6);
                }

                SetText(r, "U", c.PipeCode, 5);
                SetNum(r, "V", c.IsAirConditioner ? 0.0 : c.SharedH, 6);
                SetNum(r, "W", c.IsAirConditioner ? 0.0 : c.SharedV, 6);

                SetFormulaNum(r, "X", string.Format(Inv, "IF(F{0}=\"\",0,F{0}-V{0})", n), calc.PipeH, 6);
                SetFormulaNum(r, "Y", string.Format(Inv, "IF(OR(F{0}=\"\",NOT(ISNUMBER(H{0})),NOT(ISNUMBER(I{0})),AND(E{0}=\"TRẦN\",NOT(ISNUMBER(G{0})))),0,J{0}-W{0})", n), calc.PipeV, 6);

                string[] hideCols = { "Z", "AA", "AB", "AC" };
                string[] expCols = { "AD", "AE", "AF", "AG" };
                for (int p = 0; p < 4; p++)
                {
                    double hv = (calc.Status == "PASS" && string.Equals(c.PipeCode, BdgklCalculator050.PipeSizeColumns[p], StringComparison.OrdinalIgnoreCase)) ? calc.PipeHideM : 0.0;
                    SetFormulaNum(r, hideCols[p], string.Format(Inv, "IF(AND($AH{0}=\"PASS\",$U{0}={1}$11),$Y{0}+IF($E{0}=\"TƯỜNG\",$X{0},0),0)", n, hideCols[p]), hv, 6);
                }
                for (int p = 0; p < 4; p++)
                {
                    double ev = (calc.Status == "PASS" && string.Equals(c.PipeCode, BdgklCalculator050.PipeSizeColumns[p], StringComparison.OrdinalIgnoreCase) && c.Mode != "TƯỜNG") ? calc.PipeExpM : 0.0;
                    SetFormulaNum(r, expCols[p], string.Format(Inv, "IF(AND($AH{0}=\"PASS\",$U{0}={1}$11,$E{0}<>\"TƯỜNG\"),$X{0},0)", n, expCols[p]), ev, 6);
                }

                if (!string.IsNullOrEmpty(c.ExplicitStatus) && c.ExplicitStatus != "OK" && c.ExplicitStatus != "PASS")
                {
                    SetText(r, "AH", calc.Status, 8U);
                }
                else
                {
                    string ahFormula = string.Format(Inv,
                        "IF(OR(C{0}=\"\",D{0}=\"\",E{0}=\"\",F{0}=\"\",O{0}=\"\",NOT(ISNUMBER(H{0})),NOT(ISNUMBER(I{0})),AND(E{0}=\"TRẦN\",NOT(ISNUMBER(G{0})))),\"MISSING_DATA\"," +
                        "IF(OR(X{0}<0,Y{0}<0,AND(K{0}<>\"\",AK{0}=1)),\"CHECK\",\"PASS\"))", n);
                    SetFormulaText(r, "AH", ahFormula, calc.Status, calc.Status == "PASS" ? 14U : 8U);
                }
                SetNum(r, "AI", calc.VerticalM - calc.KEffective, 6);
                SetText(r, "AJ", calc.Note, 4);
                SetNum(r, "AK", c.AkCount, 7);
            }

            uint lastDataRow = (uint)(14 + rows.Count);
            uint sumRowIdx = (rows.Count > 0 ? lastDataRow : 14U) + 1U;
            var rSum = EnsureRow(d, sumRowIdx, 22);
            SetText(rSum, "B", "TỔNG CỘNG (CHỈ TÍNH DÒNG PASS)", 3);

            double passRunTotal = rows.Where(x => x.Status == "PASS").Sum(x => x.OneRunM);
            if (rows.Count > 0)
                SetFormulaNum(rSum, "N", string.Format(Inv, "SUMIF($AH$15:$AH${0},\"PASS\",N15:N{0})", lastDataRow), passRunTotal, 3);
            else
                SetNum(rSum, "N", 0.0, 3);

            string[] sumCols = { "P", "Q", "R", "S", "T", "Z", "AA", "AB", "AC", "AD", "AE", "AF", "AG" };
            foreach (var col in sumCols)
            {
                double cached = ComputeBdgklColumnSum(rows, col);
                if (rows.Count > 0)
                    SetFormulaNum(rSum, col, string.Format(Inv, "SUM({1}15:{1}{0})", lastDataRow, col), cached, 3);
                else
                    SetNum(rSum, col, 0.0, 3);
            }

            FinalizeMerges(part, merges);
        }

        private static double ComputeBdgklColumnSum(List<CalculatedRoute050> rows, string col)
        {
            var pass = rows.Where(r => r.Status == "PASS");
            if (col == "P") return pass.Where(r => r.Def.WireCode == "2x10+E10").Sum(r => r.TotalWireM);
            if (col == "Q") return pass.Where(r => r.Def.WireCode == "2x6+E6").Sum(r => r.TotalWireM);
            if (col == "R") return pass.Where(r => r.Def.WireCode == "2x4+E4").Sum(r => r.TotalWireM);
            if (col == "S") return pass.Where(r => r.Def.WireCode == "2x2.5+E2.5").Sum(r => r.TotalWireM);
            if (col == "T") return pass.Where(r => r.Def.WireCode == "2x1.5").Sum(r => r.TotalWireM);
            if (col == "Z") return pass.Where(r => r.Def.PipeCode == "D32").Sum(r => r.PipeHideM);
            if (col == "AA") return pass.Where(r => r.Def.PipeCode == "D25").Sum(r => r.PipeHideM);
            if (col == "AB") return pass.Where(r => r.Def.PipeCode == "D20").Sum(r => r.PipeHideM);
            if (col == "AC") return pass.Where(r => r.Def.PipeCode == "D16").Sum(r => r.PipeHideM);
            if (col == "AD") return pass.Where(r => r.Def.PipeCode == "D32").Sum(r => r.PipeExpM);
            if (col == "AE") return pass.Where(r => r.Def.PipeCode == "D25").Sum(r => r.PipeExpM);
            if (col == "AF") return pass.Where(r => r.Def.PipeCode == "D20").Sum(r => r.PipeExpM);
            if (col == "AG") return pass.Where(r => r.Def.PipeCode == "D16").Sum(r => r.PipeExpM);
            return 0.0;
        }

        private static void AddDnTxSheet(OxPack.WorkbookPart wbPart, Oxs.Sheets sheets, ref uint sid, List<CalculatedRoute050> rows, Dictionary<string, int> distinctOutlets)
        {
            Oxs.SheetData d; Oxs.MergeCells merges;
            double[] widths = {
                6.9, 30.0, 10.3, 11.4, 10.3, 10.3, 6.9, 9.1, 6.9,
                10.3, 10.3, 10.3, 10.3, 10.3, 10.3, 6.9, 8.0, 10.3, 11.4, 8.0,
                9.1, 9.1, 9.1, 9.1, 9.5, 9.5, 9.5, 9.5, 9.5, 9.5, 16.0
            };
            var part = CreateSheet(wbPart, sheets, ref sid, "ĐN.TX", widths, out d, out merges);

            var r1 = EnsureRow(d, 1, 24);
            SetText(r1, "A", "BẢNG DIỄN GIẢI KHỐI LƯỢNG CÁP VÀ ỐNG ĐIỆN NHẸ (ĐN.TX - TASK-0050)", 1);
            AddMerge(merges, "A1:AE1");
            var r4 = EnsureRow(d, 4, 20); SetText(r4, "E", "Cáp chờ 1 đầu (m)", 3); SetNum(r4, "G", BdgklCalculator050.DefaultTailPerEndM, 6);
            var r5 = EnsureRow(d, 5, 20); SetText(r5, "E", "Hệ số uốn cong", 3); SetNum(r5, "G", BdgklCalculator050.BendFactor, 6);

            string[] cols = {
                "A","B","C","D","E","F","G","H","I","J","K","L","M","N","O","P","Q","R","S","T",
                "U","V","W","X","Y","Z","AA","AB","AC","AD","AE"
            };
            string[] h10 = {
                "STT","Hạng mục","Điểm đầu","Điểm cuối","Hướng đi","KC mặt bằng (m)","Số cáp",
                "Tầng đầu","Tầng cuối","Sàn đầu (m)","Sàn cuối (m)","Trần cuối (m)",
                "Cao độ đầu (m)","Cao độ cuối (m)","Đoạn đứng (m)","Số đầu chờ","Cáp chờ (m)",
                "Dài 1 tuyến (m)","CÁP CAT6E (m)","Cỡ ống","Trùng ngang","Trùng đứng",
                "Ống ngang","Ống đứng","ỐNG ĐI CHÌM","","","ỐNG ĐI NỔI","","","Trạng thái"
            };
            string[] sub11 = {
                "","","","","","","","","","","","","","","","","","","","",
                "","","","","D25","D20","D16","D25","D20","D16",""
            };

            var r10 = EnsureRow(d, 10, 30);
            var r11 = EnsureRow(d, 11, 22);
            for (int i = 0; i < cols.Length; i++)
            {
                uint hs = (i == 18) ? 9U : (i >= 24 && i <= 26) ? 10U : (i >= 27 && i <= 29) ? 11U : 2U;
                SetText(r10, cols[i], h10[i], hs);
                SetText(r11, cols[i], sub11[i], hs);
            }
            foreach (var m in new[] {
                "A10:A11","B10:B11","C10:C11","D10:D11","E10:E11","F10:F11","G10:G11","H10:H11","I10:I11",
                "J10:J11","K10:K11","L10:L11","M10:M11","N10:N11","O10:O11","P10:P11","Q10:Q11","R10:R11",
                "S10:S11","T10:T11","U10:U11","V10:V11","W10:W11","X10:X11","Y10:AA10","AB10:AD10","AE10:AE11"
            })
                AddMerge(merges, m);

            for (int idx = 0; idx < rows.Count; idx++)
            {
                var calc = rows[idx];
                var c = calc.Def;
                uint n = (uint)(15 + idx);
                var r = EnsureRow(d, n, 22);

                SetNum(r, "A", calc.Stt, 7);
                SetText(r, "B", c.ItemDesc, 4);
                SetText(r, "C", c.StartCode, 12);
                SetText(r, "D", c.EndCode, 12);
                SetText(r, "E", c.Mode, 12);
                if (c.HorizontalM.HasValue) SetNum(r, "F", c.HorizontalM.Value, 13); else SetText(r, "F", "", 8);
                SetNum(r, "G", c.CableCount, 7);
                SetText(r, "H", calc.StartFloorLabel, 5);
                SetText(r, "I", calc.EndFloorLabel, 5);
                SetNum(r, "J", calc.StartFloorElev, 6);
                SetNum(r, "K", calc.EndFloorElev, 6);
                SetNum(r, "L", calc.EndCeilElev, 6);
                if (calc.StartHeightAbsM.HasValue) SetNum(r, "M", calc.StartHeightAbsM.Value, 6); else SetText(r, "M", "", 8);
                if (calc.EndHeightAbsM.HasValue) SetNum(r, "N", calc.EndHeightAbsM.Value, 6); else SetText(r, "N", "", 8);

                SetFormulaNum(r, "O", string.Format(Inv, "IF(OR(F{0}=\"\",NOT(ISNUMBER(M{0})),NOT(ISNUMBER(N{0}))),0,(L{0}-M{0})+(L{0}-N{0}))", n), calc.VerticalM, 6);
                SetNum(r, "P", c.TailCount, 7);
                SetFormulaNum(r, "Q", string.Format(Inv, "IF(F{0}=\"\",0,P{0}*$G$4)", n), calc.TailM, 6);
                SetFormulaNum(r, "R", string.Format(Inv, "IF(F{0}=\"\",0,F{0}+O{0}+Q{0})", n), calc.OneRunM, 6);
                SetFormulaNum(r, "S", string.Format(Inv, "IF($AE{0}=\"PASS\",R{0}*G{0},0)", n), calc.Status == "PASS" ? calc.TotalWireM : 0.0, 6);
                SetText(r, "T", c.PipeCode, 5);
                SetNum(r, "U", c.SharedH, 6);
                SetNum(r, "V", c.SharedV, 6);
                SetFormulaNum(r, "W", string.Format(Inv, "IF(F{0}=\"\",0,F{0}-U{0})", n), calc.PipeH, 6);
                SetFormulaNum(r, "X", string.Format(Inv, "IF(OR(F{0}=\"\",NOT(ISNUMBER(M{0})),NOT(ISNUMBER(N{0}))),0,O{0}-V{0})", n), calc.PipeV, 6);

                string[] hideCols = { "Y", "Z", "AA" };
                string[] expCols = { "AB", "AC", "AD" };
                string[] pipeNames = { "D25", "D20", "D16" };
                for (int p = 0; p < 3; p++)
                {
                    double hv = (calc.Status == "PASS" && string.Equals(c.PipeCode, pipeNames[p], StringComparison.OrdinalIgnoreCase)) ? calc.PipeHideM : 0.0;
                    SetFormulaNum(r, hideCols[p], string.Format(Inv, "IF(AND($AE{0}=\"PASS\",$T{0}={1}$11),$X{0}+IF($E{0}=\"TƯỜNG\",$W{0},0),0)", n, hideCols[p]), hv, 6);
                }
                for (int p = 0; p < 3; p++)
                {
                    double ev = (calc.Status == "PASS" && string.Equals(c.PipeCode, pipeNames[p], StringComparison.OrdinalIgnoreCase) && c.Mode != "TƯỜNG") ? calc.PipeExpM : 0.0;
                    SetFormulaNum(r, expCols[p], string.Format(Inv, "IF(AND($AE{0}=\"PASS\",$T{0}={1}$11,$E{0}<>\"TƯỜNG\"),$W{0},0)", n, expCols[p]), ev, 6);
                }
                SetText(r, "AE", calc.Status, calc.Status == "PASS" ? 14U : 8U);
            }

            uint lastDataRow = (uint)(14 + rows.Count);
            uint sumRowIdx = (rows.Count > 0 ? lastDataRow : 14U) + 1U;
            var rSum = EnsureRow(d, sumRowIdx, 22);
            SetText(rSum, "B", "TỔNG CỘNG ĐN.TX (PASS)", 3);
            if (rows.Count > 0)
                SetFormulaNum(rSum, "S", string.Format(Inv, "SUM(S15:S{0})", lastDataRow), rows.Where(x => x.Status == "PASS").Sum(x => x.TotalWireM), 3);
            else
                SetNum(rSum, "S", 0.0, 3);

            foreach (var col in new[] { "Y", "Z", "AA", "AB", "AC", "AD" })
            {
                string sz = (col == "Y" || col == "AB") ? "D25" : (col == "Z" || col == "AC") ? "D20" : "D16";
                bool isHide = (col == "Y" || col == "Z" || col == "AA");
                double cached = rows.Where(x => x.Status == "PASS" && string.Equals(x.Def.PipeCode, sz, StringComparison.OrdinalIgnoreCase))
                    .Sum(x => isHide ? x.PipeHideM : x.PipeExpM);
                if (rows.Count > 0)
                    SetFormulaNum(rSum, col, string.Format(Inv, "SUM({1}15:{1}{0})", lastDataRow, col), cached, 3);
                else
                    SetNum(rSum, col, 0.0, 3);
            }

            uint distHeader = sumRowIdx + 2;
            var rDh = EnsureRow(d, distHeader, 22);
            SetText(rDh, "B", "Đếm đầu ra phân biệt (C# tính sẵn, không dùng _xlfn.UNIQUE/FILTER)", 3);
            AddMerge(merges, string.Format(Inv, "B{0}:D{0}", distHeader));
            uint k = 1;
            foreach (var kv in distinctOutlets)
            {
                var rOut = EnsureRow(d, distHeader + k, 20);
                SetText(rOut, "C", kv.Key, 5);
                SetNum(rOut, "D", kv.Value, 7);
                k++;
            }

            FinalizeMerges(part, merges);
        }

        private static void AddNdpTxSheet(OxPack.WorkbookPart wbPart, Oxs.Sheets sheets, ref uint sid, List<CalculatedRoute050> rows, double panelTailPerEndM)
        {
            Oxs.SheetData d; Oxs.MergeCells merges;
            double[] widths = {
                7.0, 32.0, 11.0, 11.0, 10.0, 11.0, 10.0, 10.0, 10.0, 10.5, 10.5, 10.5, 10.5, 10.5,
                10.5, 9.0, 10.5, 11.5, 12.0, 11.5, 11.5, 9.5, 10.5, 10.5, 10.5, 10.5, 10.5, 10.5, 10.5, 10.5, 14.0, 28.0
            };
            var part = CreateSheet(wbPart, sheets, ref sid, "NĐP.TX", widths, out d, out merges);

            var r1 = EnsureRow(d, 1, 24);
            SetText(r1, "A", "BẢNG DIỄN GIẢI KHỐI LƯỢNG TRỤC CẤP NGUỒN TĐT → TĐP (NĐP.TX - TASK-0050)", 1);
            AddMerge(merges, "A1:AF1");

            var r5 = EnsureRow(d, 5, 20);
            SetText(r5, "B", "Chiều dài đầu tủ mỗi đầu (m)", 3);
            SetNum(r5, "C", panelTailPerEndM, 13);

            string[] cols = {
                "A","B","C","D","E","F","G","H","I","J","K","L","M","N","O","P","Q","R","S","T",
                "U","V","W","X","Y","Z","AA","AB","AC","AD","AE","AF"
            };
            string[] h10Fixed = {
                "STT","Hạng mục trục nguồn","Điểm đầu","Điểm cuối","Hướng đi","KC mặt bằng F (m)",
                "Trùng máng H (m)","Ống ngang X (m)","Tầng đầu","Tầng cuối","Sàn đầu (m)","Sàn cuối (m)","Trần cuối (m)",
                "Cao độ đầu (m)","Cao độ cuối (m)","Đoạn đứng J (m)","Số đầu tủ","Dây đầu tủ (m)","Tổng dài tuyến (m)","Loại dây",
                "DÂY TRỤC NGUỒN","","Cỡ ống","Trùng đứng (m)","Ống đứng Y (m)",
                "ỐNG ĐI CHÌM","","","ỐNG ĐI NỔI","","Trạng thái","Ghi chú"
            };
            string[] sub11 = {
                "","","","","","","","","","","","","","","","","","","","",
                "2x10+E10","2x6+E6","","","",
                "D32","D25","D20","D32","D25","",""
            };

            var r10 = EnsureRow(d, 10, 30);
            var r11 = EnsureRow(d, 11, 22);
            for (int i = 0; i < cols.Length; i++)
            {
                uint hs = (i == 20 || i == 21) ? 9U : (i >= 25 && i <= 27) ? 10U : (i == 28 || i == 29) ? 11U : 2U;
                SetText(r10, cols[i], h10Fixed[i], hs);
                SetText(r11, cols[i], sub11[i], hs);
            }
            foreach (var m in new[] {
                "A10:A11","B10:B11","C10:C11","D10:D11","E10:E11","F10:F11","G10:G11","H10:H11","I10:I11",
                "J10:J11","K10:K11","L10:L11","M10:M11","N10:N11","O10:O11","P10:P11","Q10:Q11","R10:R11",
                "S10:S11","T10:T11","U10:V10","W10:W11","X10:X11","Y10:Y11","Z10:AB10","AC10:AD10","AE10:AE11","AF10:AF11"
            })
                AddMerge(merges, m);

            for (int idx = 0; idx < rows.Count; idx++)
            {
                var calc = rows[idx];
                var c = calc.Def;
                uint n = (uint)(15 + idx);
                var r = EnsureRow(d, n, 20);

                SetNum(r, "A", calc.Stt, 7);
                SetText(r, "B", c.ItemDesc, 4);
                SetText(r, "C", c.StartCode, 12);
                SetText(r, "D", c.EndCode, 12);
                SetText(r, "E", c.Mode, 12);
                if (c.HorizontalM.HasValue) SetNum(r, "F", c.HorizontalM.Value, 13); else SetText(r, "F", "", 8);
                SetNum(r, "G", c.SharedH, 13);
                SetFormulaNum(r, "H", string.Format(Inv, "IF(F{0}=\"\",0,F{0}-G{0})", n), calc.PipeH, 6);
                SetText(r, "I", calc.StartFloorLabel, 5);
                SetText(r, "J", calc.EndFloorLabel, 5);
                SetNum(r, "K", calc.StartFloorElev, 6);
                SetNum(r, "L", calc.EndFloorElev, 6);
                SetNum(r, "M", calc.EndCeilElev, 6);
                if (calc.StartHeightAbsM.HasValue) SetNum(r, "N", calc.StartHeightAbsM.Value, 6); else SetText(r, "N", "", 8);
                if (calc.EndHeightAbsM.HasValue) SetNum(r, "O", calc.EndHeightAbsM.Value, 6); else SetText(r, "O", "", 8);
                SetFormulaNum(r, "P", string.Format(Inv, "IF(OR(F{0}=\"\",NOT(ISNUMBER(N{0})),NOT(ISNUMBER(O{0}))),0,(M{0}-N{0})+(M{0}-O{0}))", n), calc.VerticalM, 6);
                SetNum(r, "Q", c.TailCount, 7);
                SetFormulaNum(r, "R", string.Format(Inv, "IF(F{0}=\"\",0,Q{0}*$C$5)", n), calc.TailM, 6);
                SetFormulaNum(r, "S", string.Format(Inv, "IF(F{0}=\"\",0,F{0}+P{0}+R{0})", n), calc.OneRunM, 6);
                SetText(r, "T", c.WireCode, 5);

                string[] wireCols = { "U", "V" };
                string[] wireNames = { "2x10+E10", "2x6+E6" };
                for (int w = 0; w < 2; w++)
                {
                    double wv = (calc.Status == "PASS" && string.Equals(c.WireCode, wireNames[w], StringComparison.OrdinalIgnoreCase)) ? calc.TotalWireM : 0.0;
                    SetFormulaNum(r, wireCols[w], string.Format(Inv, "IF(AND($AE{0}=\"PASS\",$T{0}={1}$11),$S{0},0)", n, wireCols[w]), wv, 6);
                }

                SetText(r, "W", c.PipeCode, 5);
                SetNum(r, "X", c.SharedV, 6);
                SetFormulaNum(r, "Y", string.Format(Inv, "IF(OR(F{0}=\"\",NOT(ISNUMBER(N{0})),NOT(ISNUMBER(O{0}))),0,P{0}-X{0})", n), calc.PipeV, 6);

                string[] hideCols = { "Z", "AA", "AB" };
                string[] hidePipes = { "D32", "D25", "D20" };
                for (int p = 0; p < 3; p++)
                {
                    double hv = (calc.Status == "PASS" && string.Equals(c.PipeCode, hidePipes[p], StringComparison.OrdinalIgnoreCase)) ? calc.PipeHideM : 0.0;
                    SetFormulaNum(r, hideCols[p], string.Format(Inv, "IF(AND($AE{0}=\"PASS\",$W{0}={1}$11),$Y{0}+IF($E{0}=\"TƯỜNG\",$H{0},0),0)", n, hideCols[p]), hv, 6);
                }

                string[] expCols = { "AC", "AD" };
                string[] expPipes = { "D32", "D25" };
                for (int p = 0; p < 2; p++)
                {
                    double ev = (calc.Status == "PASS" && string.Equals(c.PipeCode, expPipes[p], StringComparison.OrdinalIgnoreCase) && c.Mode != "TƯỜNG") ? calc.PipeExpM : 0.0;
                    SetFormulaNum(r, expCols[p], string.Format(Inv, "IF(AND($AE{0}=\"PASS\",$W{0}={1}$11,$E{0}<>\"TƯỜNG\"),$H{0},0)", n, expCols[p]), ev, 6);
                }

                SetText(r, "AE", calc.Status, calc.Status == "PASS" ? 14U : 8U);
                SetText(r, "AF", calc.Note, 4);
            }

            uint lastDataRow = (uint)(14 + rows.Count);
            uint sumRowIdx = (rows.Count > 0 ? lastDataRow : 14U) + 1U;
            var rSum = EnsureRow(d, sumRowIdx, 22);
            SetText(rSum, "B", "TỔNG CỘNG NĐP.TX (PASS)", 3);
            if (rows.Count > 0)
                SetFormulaNum(rSum, "S", string.Format(Inv, "SUMIF($AE$15:$AE${0},\"PASS\",S15:S{0})", lastDataRow), rows.Where(x => x.Status == "PASS").Sum(x => x.OneRunM), 3);
            else
                SetNum(rSum, "S", 0.0, 3);

            foreach (var col in new[] { "U", "V", "Z", "AA", "AB", "AC", "AD" })
            {
                double cached = 0.0;
                if (col == "U") cached = rows.Where(x => x.Status == "PASS" && x.Def.WireCode == "2x10+E10").Sum(x => x.TotalWireM);
                else if (col == "V") cached = rows.Where(x => x.Status == "PASS" && x.Def.WireCode == "2x6+E6").Sum(x => x.TotalWireM);
                else if (col == "Z") cached = rows.Where(x => x.Status == "PASS" && x.Def.PipeCode == "D32").Sum(x => x.PipeHideM);
                else if (col == "AA") cached = rows.Where(x => x.Status == "PASS" && x.Def.PipeCode == "D25").Sum(x => x.PipeHideM);
                else if (col == "AB") cached = rows.Where(x => x.Status == "PASS" && x.Def.PipeCode == "D20").Sum(x => x.PipeHideM);
                else if (col == "AC") cached = rows.Where(x => x.Status == "PASS" && x.Def.PipeCode == "D32").Sum(x => x.PipeExpM);
                else if (col == "AD") cached = rows.Where(x => x.Status == "PASS" && x.Def.PipeCode == "D25").Sum(x => x.PipeExpM);
                if (rows.Count > 0)
                    SetFormulaNum(rSum, col, string.Format(Inv, "SUM({1}15:{1}{0})", lastDataRow, col), cached, 3);
                else
                    SetNum(rSum, col, 0.0, 3);
            }

            FinalizeMerges(part, merges);
        }

        private static void AddThklSheet(OxPack.WorkbookPart wbPart, Oxs.Sheets sheets, ref uint sid, TakeoffCalculationResult050 calc)
        {
            Oxs.SheetData d; Oxs.MergeCells merges;
            double[] widths = { 14.0, 68.0, 12.1, 18.1 };
            var part = CreateSheet(wbPart, sheets, ref sid, "THKL", widths, out d, out merges);

            var r1 = EnsureRow(d, 1, 26);
            SetText(r1, "A", "BẢNG TỔNG HỢP KHỐI LƯỢNG VẬT TƯ, THIẾT BỊ (CHỈ CỘNG DÒNG PASS)", 1);
            AddMerge(merges, "A1:D1");

            var r2 = EnsureRow(d, 2, 24);
            SetText(r2, "A", "STT", 2);
            SetText(r2, "B", "HẠNG MỤC", 2);
            SetText(r2, "C", "ĐƠN VỊ TÍNH", 2);
            SetText(r2, "D", "TỔNG", 2);

            var r3 = EnsureRow(d, 3, 22);
            SetText(r3, "A", "D", 3);
            SetText(r3, "B", "CÁP, DÂY DẪN ĐIỆN & ỐNG LUỒN DÂY (BDGKL + ĐN.TX + NĐP.TX PASS)", 3);
            AddMerge(merges, "B3:D3");

            int bCount = calc.BdgklRows.Count;
            int dCount = calc.DnTxRows.Count;
            int nCount = calc.NdpTxRows.Count;

            uint rowCursor = 4;
            foreach (var item in calc.ThklRows)
            {
                var r = EnsureRow(d, rowCursor++, 20);
                SetNum(r, "A", item.Stt, 7);
                SetText(r, "B", item.Category, 4);
                SetText(r, "C", item.Unit, 5);
                string formula = BuildThklExcelFormula(item.FormulaRef, bCount, dCount, nCount);
                if (!string.IsNullOrEmpty(formula))
                    SetFormulaNum(r, "D", formula, item.TotalValue, 6);
                else
                    SetNum(r, "D", item.TotalValue, 6);
            }

            var rTotal = EnsureRow(d, rowCursor++, 22);
            SetText(rTotal, "B", "TỔNG CHIỀU DÀI VẬT TƯ (PASS)", 3);
            SetText(rTotal, "C", "M", 3);
            if (calc.ThklRows.Count > 0)
                SetFormulaNum(rTotal, "D", string.Format(Inv, "SUM(D4:D{0})", rowCursor - 2), calc.TotalThklMaterialLength, 3);
            else
                SetNum(rTotal, "D", 0.0, 3);

            uint diagHeaderRow = rowCursor + 1;
            var rDiagHdr = EnsureRow(d, diagHeaderRow, 22);
            SetText(rDiagHdr, "A", "DANH SÁCH TUYẾN LOẠI KHỎI THKL (CHECK / MISSING_DATA)", 8);
            AddMerge(merges, string.Format(Inv, "A{0}:D{0}", diagHeaderRow));

            uint diagIdx = diagHeaderRow + 1;
            if (calc.DiagnosticRows.Count == 0)
            {
                var rNone = EnsureRow(d, diagIdx, 20);
                SetText(rNone, "A", "PASS", 14);
                SetText(rNone, "B", "Tất cả các tuyến đều đạt PASS và đã được tổng hợp đầy đủ.", 4);
                AddMerge(merges, string.Format(Inv, "B{0}:D{0}", diagIdx));
            }
            else
            {
                foreach (var diag in calc.DiagnosticRows)
                {
                    var rDiag = EnsureRow(d, diagIdx, 22);
                    SetText(rDiag, "A", diag.Status, 8);
                    SetText(rDiag, "B", diag.Def.Sheet.ToString().ToUpperInvariant() + " #" + diag.Stt + ": " + diag.Def.StartCode + " → " + diag.Def.EndCode, 4);
                    SetText(rDiag, "C", diag.Note, 4);
                    AddMerge(merges, string.Format(Inv, "C{0}:D{0}", diagIdx));
                    diagIdx++;
                }
            }

            FinalizeMerges(part, merges);
        }

        private static string BuildThklExcelFormula(string key, int bCount, int dCount, int nCount)
        {
            int bLast = 14 + bCount;
            int dLast = 14 + dCount;
            int nLast = 14 + nCount;
            var parts = new List<string>();

            if (key == "WIRE:2x10+E10")
            {
                if (bCount > 0) parts.Add(string.Format(Inv, "SUM(BDGKL!P15:P{0})", bLast));
                if (nCount > 0) parts.Add(string.Format(Inv, "SUM('NĐP.TX'!U15:U{0})", nLast));
            }
            else if (key == "WIRE:2x6+E6")
            {
                if (bCount > 0) parts.Add(string.Format(Inv, "SUM(BDGKL!Q15:Q{0})", bLast));
                if (nCount > 0) parts.Add(string.Format(Inv, "SUM('NĐP.TX'!V15:V{0})", nLast));
            }
            else if (key == "WIRE:2x4+E4")
            {
                if (bCount > 0) parts.Add(string.Format(Inv, "SUM(BDGKL!R15:R{0})", bLast));
            }
            else if (key == "WIRE:2x2.5+E2.5")
            {
                if (bCount > 0) parts.Add(string.Format(Inv, "SUM(BDGKL!S15:S{0})", bLast));
            }
            else if (key == "WIRE:2x1.5")
            {
                if (bCount > 0) parts.Add(string.Format(Inv, "SUM(BDGKL!T15:T{0})", bLast));
            }
            else if (key == "WIRE:CAT6E")
            {
                if (dCount > 0) parts.Add(string.Format(Inv, "SUM('ĐN.TX'!S15:S{0})", dLast));
            }
            else if (key == "PIPE_HIDE:D32")
            {
                if (bCount > 0) parts.Add(string.Format(Inv, "SUM(BDGKL!Z15:Z{0})", bLast));
                if (nCount > 0) parts.Add(string.Format(Inv, "SUM('NĐP.TX'!Z15:Z{0})", nLast));
            }
            else if (key == "PIPE_HIDE:D25")
            {
                if (bCount > 0) parts.Add(string.Format(Inv, "SUM(BDGKL!AA15:AA{0})", bLast));
                if (dCount > 0) parts.Add(string.Format(Inv, "SUM('ĐN.TX'!Y15:Y{0})", dLast));
                if (nCount > 0) parts.Add(string.Format(Inv, "SUM('NĐP.TX'!AA15:AA{0})", nLast));
            }
            else if (key == "PIPE_HIDE:D20")
            {
                if (bCount > 0) parts.Add(string.Format(Inv, "SUM(BDGKL!AB15:AB{0})", bLast));
                if (dCount > 0) parts.Add(string.Format(Inv, "SUM('ĐN.TX'!Z15:Z{0})", dLast));
                if (nCount > 0) parts.Add(string.Format(Inv, "SUM('NĐP.TX'!AB15:AB{0})", nLast));
            }
            else if (key == "PIPE_HIDE:D16")
            {
                if (bCount > 0) parts.Add(string.Format(Inv, "SUM(BDGKL!AC15:AC{0})", bLast));
                if (dCount > 0) parts.Add(string.Format(Inv, "SUM('ĐN.TX'!AA15:AA{0})", dLast));
            }
            else if (key == "PIPE_EXP:D32")
            {
                if (bCount > 0) parts.Add(string.Format(Inv, "SUM(BDGKL!AD15:AD{0})", bLast));
                if (nCount > 0) parts.Add(string.Format(Inv, "SUM('NĐP.TX'!AC15:AC{0})", nLast));
            }
            else if (key == "PIPE_EXP:D25")
            {
                if (bCount > 0) parts.Add(string.Format(Inv, "SUM(BDGKL!AE15:AE{0})", bLast));
                if (dCount > 0) parts.Add(string.Format(Inv, "SUM('ĐN.TX'!AB15:AB{0})", dLast));
                if (nCount > 0) parts.Add(string.Format(Inv, "SUM('NĐP.TX'!AD15:AD{0})", nLast));
            }
            else if (key == "PIPE_EXP:D20")
            {
                if (bCount > 0) parts.Add(string.Format(Inv, "SUM(BDGKL!AF15:AF{0})", bLast));
                if (dCount > 0) parts.Add(string.Format(Inv, "SUM('ĐN.TX'!AC15:AC{0})", dLast));
            }
            else if (key == "PIPE_EXP:D16")
            {
                if (bCount > 0) parts.Add(string.Format(Inv, "SUM(BDGKL!AG15:AG{0})", bLast));
                if (dCount > 0) parts.Add(string.Format(Inv, "SUM('ĐN.TX'!AD15:AD{0})", dLast));
            }

            return parts.Count > 0 ? string.Join("+", parts.ToArray()) : null;
        }
    }

    internal sealed class BufferedDataGridView050 : DataGridView
    {
        public BufferedDataGridView050()
        {
            DoubleBuffered = true;
        }
    }

    internal sealed class HeaderGroupDef050
    {
        public int StartCol;
        public int EndCol;
        public string Title;
        public Drawing.Color BackColor;
    }

    public sealed class BdgklSplitViewForm050 : Form
    {
        private static readonly Drawing.Color NavyStrip = Drawing.Color.FromArgb(15, 37, 68);
        private static readonly Drawing.Color HeaderNavy = Drawing.Color.FromArgb(31, 78, 120);
        private static readonly Drawing.Color HeaderTeal = Drawing.Color.FromArgb(24, 102, 119);
        private static readonly Drawing.Color HeaderGreen = Drawing.Color.FromArgb(46, 107, 78);
        private static readonly Drawing.Color HeaderGold = Drawing.Color.FromArgb(140, 98, 0);
        private static readonly Drawing.Color TealPrimary = Drawing.Color.FromArgb(15, 118, 110);
        private static readonly Drawing.Color BgSlate = Drawing.Color.FromArgb(240, 245, 249);
        private static readonly Drawing.Color InputBlue = Drawing.Color.FromArgb(0, 85, 170);
        private static readonly Drawing.Color PassFill = Drawing.Color.FromArgb(226, 239, 218);
        private static readonly Drawing.Color PassText = Drawing.Color.FromArgb(39, 98, 33);
        private static readonly Drawing.Color CheckFill = Drawing.Color.FromArgb(255, 242, 204);
        private static readonly Drawing.Color CheckText = Drawing.Color.FromArgb(156, 101, 0);
        private static readonly Drawing.Color MissingFill = Drawing.Color.FromArgb(252, 228, 214);
        private static readonly Drawing.Color MissingText = Drawing.Color.FromArgb(156, 0, 6);

        private readonly Autodesk.AutoCAD.ApplicationServices.Document activeDoc;
        private readonly Database activeDb;
        private Floors054 sharedModel;
        private string rawFloors;
        private string initialLoadedModelFingerprint;
        private List<BdgklRoute050> routeDefs;
        private string sourceNote;
        private List<PipeRule057> pipeRules;
        private TakeoffCalculationResult050 calcResult;
        private double panelTailPerEndM = BdgklCalculator050.DefaultPanelTailPerEndM;

        private string lastSyncedFingerprint;
        private string tab1Fingerprint;
        private string tab2Fingerprint;
        private bool suppressSync;

        private Label activeScopeLabel;
        private Label sourceNoteLabel;
        private Label passBadgeLabel;
        private Label checkBadgeLabel;
        private Label missingBadgeLabel;

        private SplitContainer mainSplit;
        private TabControl topTabs;
        private TabPage tabElevation;
        private TabPage tabDevices;
        private ElevationSectionPanel035 elevationPanel;
        private DeviceHeightsPanel033 deviceHeightsPanel;

        private Button btnTabBdgkl;
        private Button btnTabDnTx;
        private Button btnTabNdpTx;
        private Button btnTabThkl;
        private NumericUpDown numPanelTail;
        private Button btnRescanDwg;
        private Button btnLoadSample;
        private Button btnSaveDwg;
        private Button btnExportXlsx;
        private BufferedDataGridView050 grid;

        private int activeBottomSheetIndex; // 0=BDGKL, 1=ĐN.TX, 2=NĐP.TX, 3=THKL
        private readonly List<HeaderGroupDef050> currentGroups = new List<HeaderGroupDef050>();
        private readonly HashSet<int> currentInputColIndices = new HashSet<int>();
        private int currentStatusColIndex = -1;

        private System.Windows.Forms.Timer syncTimer;

        public bool SavedToDrawing { get; private set; }
        public Floors054 SavedModelSnapshot { get; private set; }

        public BdgklSplitViewForm050(
            Autodesk.AutoCAD.ApplicationServices.Document doc,
            Database db,
            Floors054 model,
            string rawFloorsText,
            List<BdgklRoute050> routes,
            string note,
            List<PipeRule057> rules)
        {
            activeDoc = doc;
            activeDb = db;
            sharedModel = model ?? Floors054.New();
            if (sharedModel.floors.Count == 0)
                sharedModel.floors.Add(new Floor054 { name = "Tầng 1", rise = 0m });
            sharedModel.SeedDevices();
            sharedModel.Validate();

            rawFloors = rawFloorsText;
            routeDefs = routes ?? new List<BdgklRoute050>();
            sourceNote = note ?? "";
            pipeRules = rules ?? new List<PipeRule057>();

            lastSyncedFingerprint = sharedModel.Encode();
            initialLoadedModelFingerprint = lastSyncedFingerprint;
            tab1Fingerprint = lastSyncedFingerprint;
            tab2Fingerprint = lastSyncedFingerprint;

            InitializeFormLayout();
            RecalculateAndBind(false);
            StartLiveSyncTimer();
        }

        public void SelectTopTab(int index)
        {
            if (index >= 0 && index < topTabs.TabCount)
                topTabs.SelectedIndex = index;
        }

        public void SelectBottomSheet(int index)
        {
            if (index >= 0 && index <= 3)
            {
                activeBottomSheetIndex = index;
                UpdateBottomTabButtons();
                BindGridForActiveSheet(false);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && syncTimer != null)
            {
                syncTimer.Stop();
                syncTimer.Dispose();
                syncTimer = null;
            }
            base.Dispose(disposing);
        }

        private void InitializeFormLayout()
        {
            Text = "MEPS · BÓC KHỐI LƯỢNG DÂY & ỐNG (XEM TRƯỚC & XUẤT EXCEL - TASK-0050)";
            Size = new Drawing.Size(1380, 840);
            MinimumSize = new Drawing.Size(1120, 680);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Drawing.Font("Segoe UI", 8.5f);
            BackColor = BgSlate;

            // 1. Top Navy Status Strip
            var topStrip = new System.Windows.Forms.Panel
            {
                Dock = DockStyle.Top,
                Height = 38,
                BackColor = NavyStrip,
                Padding = new Padding(10, 0, 10, 0)
            };

            var leftInfoFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                FlowDirection = System.Windows.Forms.FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = NavyStrip,
                Padding = new Padding(0, 7, 0, 0)
            };

            activeScopeLabel = CreateBadge("Tầng 1", Drawing.Color.FromArgb(30, 58, 95), Drawing.Color.FromArgb(226, 232, 240));
            activeScopeLabel.Margin = new Padding(0, 0, 8, 0);

            sourceNoteLabel = new Label
            {
                Text = sourceNote,
                ForeColor = Drawing.Color.FromArgb(148, 210, 189),
                Font = new Drawing.Font("Segoe UI", 8.5f, Drawing.FontStyle.Bold),
                AutoSize = true,
                MaximumSize = new Drawing.Size(680, 22),
                AutoEllipsis = true,
                UseMnemonic = false,
                Margin = new Padding(4, 3, 8, 0)
            };

            leftInfoFlow.Controls.Add(activeScopeLabel);
            leftInfoFlow.Controls.Add(sourceNoteLabel);

            var badgeFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = System.Windows.Forms.FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = NavyStrip,
                Padding = new Padding(0, 7, 0, 0)
            };

            passBadgeLabel = CreateBadge("PASS: 0", Drawing.Color.FromArgb(20, 83, 45), Drawing.Color.FromArgb(220, 252, 231));
            checkBadgeLabel = CreateBadge("CHECK: 0", Drawing.Color.FromArgb(146, 64, 14), Drawing.Color.FromArgb(254, 243, 199));
            missingBadgeLabel = CreateBadge("THIẾU: 0", Drawing.Color.FromArgb(153, 27, 27), Drawing.Color.FromArgb(254, 226, 226));

            badgeFlow.Controls.AddRange(new Control[] { passBadgeLabel, checkBadgeLabel, missingBadgeLabel });
            topStrip.Controls.Add(badgeFlow);
            topStrip.Controls.Add(leftInfoFlow);

            // 2. Main Horizontal SplitContainer
            mainSplit = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                BackColor = Drawing.Color.FromArgb(203, 213, 225),
                SplitterWidth = 5
            };
            mainSplit.Panel1.BackColor = Drawing.Color.White;
            mainSplit.Panel2.BackColor = BgSlate;

            // Top Tabs (MẶT CẮT TẦNG / CAO ĐỘ THIẾT BỊ)
            topTabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Drawing.Font("Segoe UI", 8.5f, Drawing.FontStyle.Bold)
            };
            tabElevation = new TabPage("MẶT CẮT TẦNG") { BackColor = Drawing.Color.White, Padding = new Padding(0) };
            tabDevices = new TabPage("CAO ĐỘ THIẾT BỊ") { BackColor = Drawing.Color.White, Padding = new Padding(0) };

            RebuildTopPanels();

            topTabs.TabPages.Add(tabElevation);
            topTabs.TabPages.Add(tabDevices);
            topTabs.SelectedIndexChanged += OnTopTabChanged;
            mainSplit.Panel1.Controls.Add(topTabs);

            // Bottom Panel (Action Bar + Grouped DataGridView)
            var bottomActionBar = BuildBottomActionBar();
            grid = BuildDataGridView();

            mainSplit.Panel2.Controls.Add(grid);
            mainSplit.Panel2.Controls.Add(bottomActionBar);

            Controls.Add(mainSplit);
            Controls.Add(topStrip);

            Load += delegate
            {
                if (mainSplit.Height > 600)
                {
                    mainSplit.Panel1MinSize = 240;
                    mainSplit.Panel2MinSize = 220;
                    mainSplit.SplitterDistance = 445;
                }
            };
        }

        private void RebuildTopPanels()
        {
            var oldElev = elevationPanel;
            elevationPanel = new ElevationSectionPanel035(sharedModel, 0) { Dock = DockStyle.Fill };
            tabElevation.Controls.Clear();
            tabElevation.Controls.Add(elevationPanel);
            if (oldElev != null) oldElev.Dispose();

            var oldDev = deviceHeightsPanel;
            string floor1Id = sharedModel.floors.Count > 0 ? sharedModel.floors[0].id : null;
            string room1Id = (sharedModel.floors.Count > 0 && sharedModel.floors[0].rooms.Count > 0)
                ? sharedModel.floors[0].rooms[0].id
                : null;
            deviceHeightsPanel = new DeviceHeightsPanel033(sharedModel, floor1Id, room1Id) { Dock = DockStyle.Fill };
            tabDevices.Controls.Clear();
            tabDevices.Controls.Add(deviceHeightsPanel);
            if (oldDev != null) oldDev.Dispose();
        }

        private System.Windows.Forms.Panel BuildBottomActionBar()
        {
            var bar = new System.Windows.Forms.Panel
            {
                Dock = DockStyle.Top,
                Height = 38,
                BackColor = Drawing.Color.White,
                Padding = new Padding(8, 5, 8, 5)
            };
            bar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var pen = new Drawing.Pen(Drawing.Color.FromArgb(203, 213, 225)))
                    e.Graphics.DrawLine(pen, 0, bar.Height - 1, bar.Width, bar.Height - 1);
            };

            var leftFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                FlowDirection = System.Windows.Forms.FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Drawing.Color.White
            };

            btnTabBdgkl = CreateSheetTabButton("BDGKL", 0);
            btnTabDnTx = CreateSheetTabButton("ĐN.TX", 1);
            btnTabNdpTx = CreateSheetTabButton("NĐP.TX", 2);
            btnTabThkl = CreateSheetTabButton("THKL", 3);
            leftFlow.Controls.AddRange(new Control[] { btnTabBdgkl, btnTabDnTx, btnTabNdpTx, btnTabThkl });

            var rightFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = System.Windows.Forms.FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Drawing.Color.White
            };

            var tailLbl = new Label
            {
                Text = "Đầu tủ NĐP (m):",
                AutoSize = true,
                ForeColor = Drawing.Color.FromArgb(51, 65, 85),
                Font = new Drawing.Font("Segoe UI", 8.5f, Drawing.FontStyle.Bold),
                UseMnemonic = false,
                Margin = new Padding(2, 6, 4, 0)
            };

            numPanelTail = new NumericUpDown
            {
                Minimum = 0.00m,
                Maximum = 5.00m,
                Increment = 0.05m,
                DecimalPlaces = 2,
                Value = (decimal)panelTailPerEndM,
                Width = 56,
                Margin = new Padding(0, 3, 6, 0)
            };
            numPanelTail.ValueChanged += delegate
            {
                panelTailPerEndM = (double)numPanelTail.Value;
                RecalculateAndBind(true);
            };

            btnRescanDwg = CreateActionButton("QUÉT LẠI DWG", Drawing.Color.FromArgb(226, 236, 244), Drawing.Color.FromArgb(15, 23, 42), true);
            btnRescanDwg.Click += OnRescanDwgClicked;

            btnLoadSample = CreateActionButton("NẠP MẪU A1", Drawing.Color.FromArgb(226, 236, 244), Drawing.Color.FromArgb(15, 23, 42), true);
            btnLoadSample.Click += OnLoadSampleClicked;

            btnSaveDwg = CreateActionButton("LƯU INPUT VÀO DWG", HeaderNavy, Drawing.Color.White, false);
            btnSaveDwg.Click += OnSaveInputToDwgClicked;

            btnExportXlsx = CreateActionButton("XUẤT EXCEL (.XLSX)", TealPrimary, Drawing.Color.White, false);
            btnExportXlsx.Margin = new Padding(0, 1, 0, 0);
            btnExportXlsx.Click += OnExportExcelClicked;

            rightFlow.Controls.AddRange(new Control[]
            {
                tailLbl, numPanelTail, btnRescanDwg, btnLoadSample, btnSaveDwg, btnExportXlsx
            });
            bar.Controls.Add(rightFlow);
            bar.Controls.Add(leftFlow);

            UpdateBottomTabButtons();
            return bar;
        }

        private Button CreateActionButton(string text, Drawing.Color back, Drawing.Color fore, bool border)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                Height = 26,
                FlatStyle = FlatStyle.Flat,
                BackColor = back,
                ForeColor = fore,
                Font = new Drawing.Font("Segoe UI", 8.25f, Drawing.FontStyle.Bold),
                UseMnemonic = false,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 5, 0)
            };
            btn.FlatAppearance.BorderSize = border ? 1 : 0;
            if (border)
            {
                btn.FlatAppearance.BorderColor = Drawing.Color.FromArgb(100, 116, 139);
                btn.FlatAppearance.MouseOverBackColor = Drawing.Color.FromArgb(203, 220, 235);
            }
            else
            {
                btn.FlatAppearance.MouseOverBackColor = ControlPaint.Light(back, 0.12f);
            }
            return btn;
        }

        private Button CreateSheetTabButton(string text, int sheetIndex)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                Height = 26,
                FlatStyle = FlatStyle.Flat,
                Font = new Drawing.Font("Segoe UI", 8.5f, Drawing.FontStyle.Bold),
                UseMnemonic = false,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 5, 0)
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.Click += delegate
            {
                activeBottomSheetIndex = sheetIndex;
                UpdateBottomTabButtons();
                BindGridForActiveSheet(false);
            };
            return btn;
        }

        private void UpdateBottomTabButtons()
        {
            Button[] btns = { btnTabBdgkl, btnTabDnTx, btnTabNdpTx, btnTabThkl };
            for (int i = 0; i < btns.Length; i++)
            {
                bool active = i == activeBottomSheetIndex;
                btns[i].BackColor = active ? HeaderNavy : Drawing.Color.FromArgb(226, 232, 240);
                btns[i].ForeColor = active ? Drawing.Color.White : Drawing.Color.FromArgb(15, 23, 42);
                btns[i].FlatAppearance.BorderColor = active ? HeaderNavy : Drawing.Color.FromArgb(100, 116, 139);
                btns[i].FlatAppearance.MouseOverBackColor = active ? HeaderNavy : Drawing.Color.FromArgb(203, 213, 225);
            }
        }

        private BufferedDataGridView050 BuildDataGridView()
        {
            var g = new BufferedDataGridView050
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Drawing.Color.White,
                BorderStyle = BorderStyle.None,
                GridColor = Drawing.Color.FromArgb(215, 222, 232),
                Font = new Drawing.Font("Segoe UI", 8.5f),
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                EnableHeadersVisualStyles = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                ColumnHeadersHeight = 46,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing
            };
            g.RowTemplate.Height = 22;
            g.DefaultCellStyle.SelectionBackColor = Drawing.Color.FromArgb(219, 234, 254);
            g.DefaultCellStyle.SelectionForeColor = Drawing.Color.FromArgb(15, 23, 42);
            g.DataError += delegate(object s, DataGridViewDataErrorEventArgs ev) { ev.ThrowException = false; };
            g.CellPainting += OnGridCellPainting;
            g.CellFormatting += OnGridCellFormatting;
            g.SelectionChanged += OnGridSelectionChanged;
            g.Scroll += delegate { g.Invalidate(new Drawing.Rectangle(0, 0, g.Width, g.ColumnHeadersHeight)); };
            g.ColumnWidthChanged += delegate { g.Invalidate(new Drawing.Rectangle(0, 0, g.Width, g.ColumnHeadersHeight)); };
            return g;
        }

        private void StartLiveSyncTimer()
        {
            syncTimer = new System.Windows.Forms.Timer { Interval = 300 };
            syncTimer.Tick += delegate { SyncActiveTopPanelToModel(false); };
            syncTimer.Start();
        }

        private void SyncActiveTopPanelToModel(bool force)
        {
            if (suppressSync || IsDisposed) return;
            try
            {
                Floors054 candidate = topTabs.SelectedIndex == 0
                    ? (elevationPanel != null ? elevationPanel.ResultModel : null)
                    : (deviceHeightsPanel != null ? deviceHeightsPanel.ResultModel : null);
                if (candidate == null) return;

                string fp = candidate.Encode();
                if (!force && fp == lastSyncedFingerprint) return;

                sharedModel = candidate.Clone();
                lastSyncedFingerprint = fp;
                if (topTabs.SelectedIndex == 0) tab1Fingerprint = fp;
                else tab2Fingerprint = fp;

                RecalculateAndBind(true);
            }
            catch
            {
                // Ignore transient incomplete text while user is typing
            }
        }

        private void OnTopTabChanged(object sender, EventArgs e)
        {
            if (suppressSync) return;
            suppressSync = true;
            try
            {
                Floors054 prevModel = topTabs.SelectedIndex == 1
                    ? (elevationPanel != null ? elevationPanel.ResultModel : null)
                    : (deviceHeightsPanel != null ? deviceHeightsPanel.ResultModel : null);
                if (prevModel != null)
                {
                    try
                    {
                        string prevFp = prevModel.Encode();
                        if (prevFp != lastSyncedFingerprint)
                        {
                            sharedModel = prevModel.Clone();
                            lastSyncedFingerprint = prevFp;
                            if (topTabs.SelectedIndex == 1) tab1Fingerprint = prevFp;
                            else tab2Fingerprint = prevFp;
                            RecalculateAndBind(true);
                        }
                    }
                    catch { }
                }

                if (topTabs.SelectedIndex == 0 && tab1Fingerprint != lastSyncedFingerprint)
                {
                    var old = elevationPanel;
                    elevationPanel = new ElevationSectionPanel035(sharedModel, 0) { Dock = DockStyle.Fill };
                    tabElevation.Controls.Clear();
                    tabElevation.Controls.Add(elevationPanel);
                    if (old != null) old.Dispose();
                    tab1Fingerprint = lastSyncedFingerprint;
                }
                else if (topTabs.SelectedIndex == 1 && tab2Fingerprint != lastSyncedFingerprint)
                {
                    var old = deviceHeightsPanel;
                    string flId = sharedModel.floors.Count > 0 ? sharedModel.floors[0].id : null;
                    string rmId = (sharedModel.floors.Count > 0 && sharedModel.floors[0].rooms.Count > 0)
                        ? sharedModel.floors[0].rooms[0].id
                        : null;
                    deviceHeightsPanel = new DeviceHeightsPanel033(sharedModel, flId, rmId) { Dock = DockStyle.Fill };
                    tabDevices.Controls.Clear();
                    tabDevices.Controls.Add(deviceHeightsPanel);
                    if (old != null) old.Dispose();
                    tab2Fingerprint = lastSyncedFingerprint;
                }
            }
            finally
            {
                suppressSync = false;
            }
        }

        private void RecalculateAndBind(bool preserveSelection)
        {
            calcResult = BdgklCalculator050.Recalculate(sharedModel, routeDefs, panelTailPerEndM);
            UpdateStatusBadges();
            BindGridForActiveSheet(preserveSelection);
        }

        private void UpdateStatusBadges()
        {
            if (calcResult == null) return;
            passBadgeLabel.Text = "PASS: " + calcResult.PassCount;
            checkBadgeLabel.Text = "CHECK: " + calcResult.CheckCount;
            missingBadgeLabel.Text = "THIẾU: " + calcResult.MissingCount;
        }

        private void BindGridForActiveSheet(bool preserveSelection)
        {
            int prevRow = grid.CurrentCell != null ? grid.CurrentCell.RowIndex : -1;
            int prevScroll = grid.FirstDisplayedScrollingRowIndex;

            currentGroups.Clear();
            currentInputColIndices.Clear();
            currentStatusColIndex = -1;

            grid.SuspendLayout();
            grid.DataSource = null;
            grid.Columns.Clear();
            grid.Rows.Clear();

            if (activeBottomSheetIndex == 0) PopulateBdgklGrid();
            else if (activeBottomSheetIndex == 1) PopulateDnTxGrid();
            else if (activeBottomSheetIndex == 2) PopulateNdpTxGrid();
            else PopulateThklGrid();

            ConfigureGridColumns();
            grid.ResumeLayout();

            if (preserveSelection && prevRow >= 0 && prevRow < grid.Rows.Count)
            {
                grid.CurrentCell = grid.Rows[prevRow].Cells[0];
                if (prevScroll >= 0 && prevScroll < grid.Rows.Count)
                    grid.FirstDisplayedScrollingRowIndex = prevScroll;
            }
            else if (grid.Rows.Count > 0)
            {
                grid.CurrentCell = grid.Rows[0].Cells[0];
            }
            UpdateSelectedScopeBadge();
        }

        private void AddGridColumn(string header, Type valueType)
        {
            var col = new DataGridViewTextBoxColumn
            {
                Name = header,
                HeaderText = header,
                ValueType = valueType,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            grid.Columns.Add(col);
        }

        private void PopulateBdgklGrid()
        {
            AddGridColumn("STT", typeof(int));
            AddGridColumn("Hạng mục", typeof(string));
            AddGridColumn("Điểm đầu", typeof(string));
            AddGridColumn("Điểm cuối", typeof(string));
            AddGridColumn("Hướng", typeof(string));
            AddGridColumn("F (m)", typeof(double));
            AddGridColumn("H trần", typeof(double));
            AddGridColumn("Cao độ đầu", typeof(double));
            AddGridColumn("Cao độ cuối", typeof(double));
            AddGridColumn("J (m)", typeof(double));
            AddGridColumn("K (m)", typeof(double));
            AddGridColumn("Chờ (m)", typeof(double));
            AddGridColumn("Tổng (m)", typeof(double));
            AddGridColumn("Loại dây", typeof(string));
            AddGridColumn("2x10+E10", typeof(double));
            AddGridColumn("2x6+E6", typeof(double));
            AddGridColumn("2x4+E4", typeof(double));
            AddGridColumn("2x2.5+E2.5", typeof(double));
            AddGridColumn("2x1.5", typeof(double));
            AddGridColumn("Cỡ ống", typeof(string));
            AddGridColumn("Trùng H", typeof(double));
            AddGridColumn("Trùng V", typeof(double));
            AddGridColumn("Ống H", typeof(double));
            AddGridColumn("Ống V", typeof(double));
            AddGridColumn("Chìm D32", typeof(double));
            AddGridColumn("Chìm D25", typeof(double));
            AddGridColumn("Chìm D20", typeof(double));
            AddGridColumn("Chìm D16", typeof(double));
            AddGridColumn("Nổi D32", typeof(double));
            AddGridColumn("Nổi D25", typeof(double));
            AddGridColumn("Nổi D20", typeof(double));
            AddGridColumn("Nổi D16", typeof(double));
            AddGridColumn("Trạng thái", typeof(string));
            AddGridColumn("AK", typeof(int));
            AddGridColumn("Ghi chú", typeof(string));

            foreach (var r in calcResult.BdgklRows)
            {
                var d = r.Def;
                grid.Rows.Add(
                    r.Stt, d.ItemDesc, d.StartCode, d.EndCode, d.Mode,
                    BoxDouble(d.HorizontalM), BoxDouble(r.CeilingM), BoxDouble(r.StartHeightM), BoxDouble(r.EndHeightM),
                    r.VerticalM, BoxDouble(d.KManual), r.TailM, r.OneRunM, d.WireCode,
                    r.Status == "PASS" && string.Equals(d.WireCode, "2x10+E10", StringComparison.OrdinalIgnoreCase) ? r.TotalWireM : 0.0,
                    r.Status == "PASS" && string.Equals(d.WireCode, "2x6+E6", StringComparison.OrdinalIgnoreCase) ? r.TotalWireM : 0.0,
                    r.Status == "PASS" && string.Equals(d.WireCode, "2x4+E4", StringComparison.OrdinalIgnoreCase) ? r.TotalWireM : 0.0,
                    r.Status == "PASS" && string.Equals(d.WireCode, "2x2.5+E2.5", StringComparison.OrdinalIgnoreCase) ? r.TotalWireM : 0.0,
                    r.Status == "PASS" && string.Equals(d.WireCode, "2x1.5", StringComparison.OrdinalIgnoreCase) ? r.TotalWireM : 0.0,
                    d.PipeCode,
                    d.IsAirConditioner ? 0.0 : d.SharedH,
                    d.IsAirConditioner ? 0.0 : d.SharedV,
                    r.PipeH, r.PipeV,
                    r.Status == "PASS" && string.Equals(d.PipeCode, "D32", StringComparison.OrdinalIgnoreCase) ? r.PipeHideM : 0.0,
                    r.Status == "PASS" && string.Equals(d.PipeCode, "D25", StringComparison.OrdinalIgnoreCase) ? r.PipeHideM : 0.0,
                    r.Status == "PASS" && string.Equals(d.PipeCode, "D20", StringComparison.OrdinalIgnoreCase) ? r.PipeHideM : 0.0,
                    r.Status == "PASS" && string.Equals(d.PipeCode, "D16", StringComparison.OrdinalIgnoreCase) ? r.PipeHideM : 0.0,
                    r.Status == "PASS" && string.Equals(d.PipeCode, "D32", StringComparison.OrdinalIgnoreCase) ? r.PipeExpM : 0.0,
                    r.Status == "PASS" && string.Equals(d.PipeCode, "D25", StringComparison.OrdinalIgnoreCase) ? r.PipeExpM : 0.0,
                    r.Status == "PASS" && string.Equals(d.PipeCode, "D20", StringComparison.OrdinalIgnoreCase) ? r.PipeExpM : 0.0,
                    r.Status == "PASS" && string.Equals(d.PipeCode, "D16", StringComparison.OrdinalIgnoreCase) ? r.PipeExpM : 0.0,
                    r.Status, d.AkCount, r.Note
                );
            }

            currentGroups.Add(new HeaderGroupDef050 { StartCol = 14, EndCol = 18, Title = "DÂY DẪN Cu/PVC (m)", BackColor = HeaderTeal });
            currentGroups.Add(new HeaderGroupDef050 { StartCol = 24, EndCol = 27, Title = "ỐNG ĐI CHÌM – ÂM TƯỜNG", BackColor = HeaderGreen });
            currentGroups.Add(new HeaderGroupDef050 { StartCol = 28, EndCol = 31, Title = "ỐNG ĐI NỔI – TRÊN TRẦN/SÀN", BackColor = HeaderGold });

            foreach (int ci in new[] { 2, 3, 4, 5, 10 }) currentInputColIndices.Add(ci);
            currentStatusColIndex = 32;
        }

        private void PopulateDnTxGrid()
        {
            AddGridColumn("STT", typeof(int));
            AddGridColumn("Hạng mục", typeof(string));
            AddGridColumn("Điểm đầu", typeof(string));
            AddGridColumn("Điểm cuối", typeof(string));
            AddGridColumn("Hướng", typeof(string));
            AddGridColumn("F (m)", typeof(double));
            AddGridColumn("Số cáp", typeof(int));
            AddGridColumn("Tầng đầu", typeof(string));
            AddGridColumn("Tầng cuối", typeof(string));
            AddGridColumn("Sàn đầu", typeof(double));
            AddGridColumn("Sàn cuối", typeof(double));
            AddGridColumn("Trần cuối", typeof(double));
            AddGridColumn("Cao độ đầu", typeof(double));
            AddGridColumn("Cao độ cuối", typeof(double));
            AddGridColumn("Đoạn đứng J", typeof(double));
            AddGridColumn("Cáp chờ", typeof(double));
            AddGridColumn("Dài 1 tuyến", typeof(double));
            AddGridColumn("CÁP CAT6E", typeof(double));
            AddGridColumn("Cỡ ống", typeof(string));
            AddGridColumn("Chìm D25", typeof(double));
            AddGridColumn("Chìm D20", typeof(double));
            AddGridColumn("Chìm D16", typeof(double));
            AddGridColumn("Nổi D25", typeof(double));
            AddGridColumn("Nổi D20", typeof(double));
            AddGridColumn("Nổi D16", typeof(double));
            AddGridColumn("Trạng thái", typeof(string));
            AddGridColumn("Ghi chú", typeof(string));

            foreach (var r in calcResult.DnTxRows)
            {
                var d = r.Def;
                grid.Rows.Add(
                    r.Stt, d.ItemDesc, d.StartCode, d.EndCode, d.Mode,
                    BoxDouble(d.HorizontalM), d.CableCount, r.StartFloorLabel, r.EndFloorLabel,
                    r.StartFloorElev, r.EndFloorElev, r.EndCeilElev,
                    BoxDouble(r.StartHeightAbsM), BoxDouble(r.EndHeightAbsM),
                    r.VerticalM, r.TailM, r.OneRunM,
                    r.Status == "PASS" ? r.TotalWireM : 0.0,
                    d.PipeCode,
                    r.Status == "PASS" && string.Equals(d.PipeCode, "D25", StringComparison.OrdinalIgnoreCase) ? r.PipeHideM : 0.0,
                    r.Status == "PASS" && string.Equals(d.PipeCode, "D20", StringComparison.OrdinalIgnoreCase) ? r.PipeHideM : 0.0,
                    r.Status == "PASS" && string.Equals(d.PipeCode, "D16", StringComparison.OrdinalIgnoreCase) ? r.PipeHideM : 0.0,
                    r.Status == "PASS" && string.Equals(d.PipeCode, "D25", StringComparison.OrdinalIgnoreCase) ? r.PipeExpM : 0.0,
                    r.Status == "PASS" && string.Equals(d.PipeCode, "D20", StringComparison.OrdinalIgnoreCase) ? r.PipeExpM : 0.0,
                    r.Status == "PASS" && string.Equals(d.PipeCode, "D16", StringComparison.OrdinalIgnoreCase) ? r.PipeExpM : 0.0,
                    r.Status, r.Note
                );
            }

            currentGroups.Add(new HeaderGroupDef050 { StartCol = 17, EndCol = 17, Title = "CÁP MẠNG", BackColor = HeaderTeal });
            currentGroups.Add(new HeaderGroupDef050 { StartCol = 19, EndCol = 21, Title = "ỐNG ĐI CHÌM", BackColor = HeaderGreen });
            currentGroups.Add(new HeaderGroupDef050 { StartCol = 22, EndCol = 24, Title = "ỐNG ĐI NỔI", BackColor = HeaderGold });

            foreach (int ci in new[] { 2, 3, 4, 5, 6 }) currentInputColIndices.Add(ci);
            currentStatusColIndex = 25;
        }

        private void PopulateNdpTxGrid()
        {
            AddGridColumn("STT", typeof(int));
            AddGridColumn("Hạng mục trục nguồn", typeof(string));
            AddGridColumn("Điểm đầu", typeof(string));
            AddGridColumn("Điểm cuối", typeof(string));
            AddGridColumn("Hướng", typeof(string));
            AddGridColumn("F (m)", typeof(double));
            AddGridColumn("Trùng máng H", typeof(double));
            AddGridColumn("Ống ngang X", typeof(double));
            AddGridColumn("Tầng đầu", typeof(string));
            AddGridColumn("Tầng cuối", typeof(string));
            AddGridColumn("Sàn đầu", typeof(double));
            AddGridColumn("Sàn cuối", typeof(double));
            AddGridColumn("Trần cuối", typeof(double));
            AddGridColumn("Cao độ đầu", typeof(double));
            AddGridColumn("Cao độ cuối", typeof(double));
            AddGridColumn("Đoạn đứng J", typeof(double));
            AddGridColumn("Đầu tủ (m)", typeof(double));
            AddGridColumn("Tổng tuyến (m)", typeof(double));
            AddGridColumn("Loại dây", typeof(string));
            AddGridColumn("2x10+E10", typeof(double));
            AddGridColumn("2x6+E6", typeof(double));
            AddGridColumn("Cỡ ống", typeof(string));
            AddGridColumn("Chìm D32", typeof(double));
            AddGridColumn("Chìm D25", typeof(double));
            AddGridColumn("Nổi D32", typeof(double));
            AddGridColumn("Nổi D25", typeof(double));
            AddGridColumn("Trạng thái", typeof(string));
            AddGridColumn("Ghi chú", typeof(string));

            foreach (var r in calcResult.NdpTxRows)
            {
                var d = r.Def;
                grid.Rows.Add(
                    r.Stt, d.ItemDesc, d.StartCode, d.EndCode, d.Mode,
                    BoxDouble(d.HorizontalM), d.SharedH, r.PipeH,
                    r.StartFloorLabel, r.EndFloorLabel,
                    r.StartFloorElev, r.EndFloorElev, r.EndCeilElev,
                    BoxDouble(r.StartHeightAbsM), BoxDouble(r.EndHeightAbsM),
                    r.VerticalM, r.TailM, r.OneRunM, d.WireCode,
                    r.Status == "PASS" && string.Equals(d.WireCode, "2x10+E10", StringComparison.OrdinalIgnoreCase) ? r.TotalWireM : 0.0,
                    r.Status == "PASS" && string.Equals(d.WireCode, "2x6+E6", StringComparison.OrdinalIgnoreCase) ? r.TotalWireM : 0.0,
                    d.PipeCode,
                    r.Status == "PASS" && string.Equals(d.PipeCode, "D32", StringComparison.OrdinalIgnoreCase) ? r.PipeHideM : 0.0,
                    r.Status == "PASS" && string.Equals(d.PipeCode, "D25", StringComparison.OrdinalIgnoreCase) ? r.PipeHideM : 0.0,
                    r.Status == "PASS" && string.Equals(d.PipeCode, "D32", StringComparison.OrdinalIgnoreCase) ? r.PipeExpM : 0.0,
                    r.Status == "PASS" && string.Equals(d.PipeCode, "D25", StringComparison.OrdinalIgnoreCase) ? r.PipeExpM : 0.0,
                    r.Status, r.Note
                );
            }

            currentGroups.Add(new HeaderGroupDef050 { StartCol = 19, EndCol = 20, Title = "DÂY TRỤC NGUỒN (m)", BackColor = HeaderTeal });
            currentGroups.Add(new HeaderGroupDef050 { StartCol = 22, EndCol = 23, Title = "ỐNG ĐI CHÌM", BackColor = HeaderGreen });
            currentGroups.Add(new HeaderGroupDef050 { StartCol = 24, EndCol = 25, Title = "ỐNG ĐI NỔI", BackColor = HeaderGold });

            foreach (int ci in new[] { 2, 3, 4, 5, 6 }) currentInputColIndices.Add(ci);
            currentStatusColIndex = 26;
        }

        private void PopulateThklGrid()
        {
            AddGridColumn("STT", typeof(string));
            AddGridColumn("HẠNG MỤC VẬT TƯ / CẢNH BÁO ĐỐI CHIẾU", typeof(string));
            AddGridColumn("ĐƠN VỊ", typeof(string));
            AddGridColumn("TỔNG (PASS)", typeof(string));
            AddGridColumn("TRẠNG THÁI", typeof(string));
            AddGridColumn("GHI CHÚ", typeof(string));

            foreach (var row in calcResult.ThklRows)
            {
                grid.Rows.Add(
                    row.Stt.ToString(CultureInfo.InvariantCulture),
                    row.Category,
                    row.Unit,
                    row.TotalValue.ToString("0.00", CultureInfo.InvariantCulture),
                    "PASS",
                    "Tổng hợp từ các tuyến PASS"
                );
            }

            grid.Rows.Add(
                "Σ",
                "TỔNG CHIỀU DÀI VẬT TƯ PASS (BDGKL + ĐN.TX + NĐP.TX)",
                "M",
                calcResult.TotalThklMaterialLength.ToString("0.00", CultureInfo.InvariantCulture),
                "PASS",
                "Chỉ cộng các dòng đạt PASS"
            );

            foreach (var diag in calcResult.DiagnosticRows)
            {
                grid.Rows.Add(
                    "!",
                    string.Format("{0} #{1}: {2} → {3}", diag.Def.Sheet.ToString().ToUpperInvariant(), diag.Stt, diag.Def.StartCode, diag.Def.EndCode),
                    "-",
                    "-",
                    diag.Status,
                    diag.Note
                );
            }

            currentStatusColIndex = 4;
        }

        private void ConfigureGridColumns()
        {
            foreach (DataGridViewColumn col in grid.Columns)
            {
                col.SortMode = DataGridViewColumnSortMode.NotSortable;
                string name = col.HeaderText;

                if (col.ValueType == typeof(double))
                {
                    col.DefaultCellStyle.Format = "0.00";
                    col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                    col.Width = name == "2x2.5+E2.5" ? 72 : 58;
                }
                else if (col.ValueType == typeof(int))
                {
                    col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                    col.Width = name == "STT" ? 38 : 48;
                }
                else
                {
                    col.DefaultCellStyle.Alignment = (name == "Hạng mục" || name == "Hạng mục trục nguồn" || name == "Ghi chú" || name == "GHI CHÚ" || name.StartsWith("HẠNG MỤC"))
                        ? DataGridViewContentAlignment.MiddleLeft
                        : DataGridViewContentAlignment.MiddleCenter;

                    if (name == "Hạng mục" || name == "Hạng mục trục nguồn") col.Width = 185;
                    else if (name.StartsWith("HẠNG MỤC")) col.Width = 340;
                    else if (name == "Ghi chú" || name == "GHI CHÚ") col.Width = 240;
                    else if (name == "Trạng thái" || name == "TRẠNG THÁI") col.Width = 115;
                    else if (name == "STT") col.Width = 38;
                    else col.Width = 68;
                }
            }
        }

        private void OnGridCellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex != -1 || e.ColumnIndex < 0) return;

            e.Handled = true;
            var g = e.Graphics;
            var group = FindHeaderGroup(e.ColumnIndex);
            Drawing.Color baseColor = group != null ? group.BackColor : HeaderNavy;
            var rect = e.CellBounds;

            using (var bg = new Drawing.SolidBrush(baseColor))
            using (var linePen = new Drawing.Pen(Drawing.Color.FromArgb(226, 232, 240)))
            using (var textBrush = new Drawing.SolidBrush(Drawing.Color.White))
            using (var boldFont = new Drawing.Font("Segoe UI", 8f, Drawing.FontStyle.Bold))
            {
                if (group == null)
                {
                    g.FillRectangle(bg, rect);
                    g.DrawRectangle(linePen, rect.X, rect.Y, rect.Width - 1, rect.Height - 1);
                    var sf = new Drawing.StringFormat { Alignment = Drawing.StringAlignment.Center, LineAlignment = Drawing.StringAlignment.Center };
                    g.DrawString(grid.Columns[e.ColumnIndex].HeaderText, boldFont, textBrush, rect, sf);
                    return;
                }

                var bottomRect = new Drawing.Rectangle(rect.X, rect.Y + 22, rect.Width, rect.Height - 22);
                g.FillRectangle(bg, bottomRect);
                g.DrawRectangle(linePen, bottomRect.X, bottomRect.Y, bottomRect.Width - 1, bottomRect.Height - 1);
                var sfSub = new Drawing.StringFormat { Alignment = Drawing.StringAlignment.Center, LineAlignment = Drawing.StringAlignment.Center };
                g.DrawString(grid.Columns[e.ColumnIndex].HeaderText, boldFont, textBrush, bottomRect, sfSub);

                Drawing.Rectangle groupRect = GetGroupHeaderRect(group, rect.Y, 22);
                if (groupRect.Width > 0)
                {
                    g.FillRectangle(bg, groupRect);
                    g.DrawRectangle(linePen, groupRect.X, groupRect.Y, groupRect.Width - 1, groupRect.Height - 1);
                    g.DrawString(group.Title, boldFont, textBrush, groupRect, sfSub);
                }
            }
        }

        private Drawing.Rectangle GetGroupHeaderRect(HeaderGroupDef050 group, int topY, int height)
        {
            int left = int.MaxValue;
            int right = int.MinValue;
            for (int c = group.StartCol; c <= group.EndCol && c < grid.Columns.Count; c++)
            {
                if (!grid.Columns[c].Visible) continue;
                var cr = grid.GetColumnDisplayRectangle(c, false);
                if (cr.Width <= 0) continue;
                if (cr.Left < left) left = cr.Left;
                if (cr.Right > right) right = cr.Right;
            }
            if (left == int.MaxValue || right <= left) return Drawing.Rectangle.Empty;
            return new Drawing.Rectangle(left, topY, right - left, height);
        }

        private HeaderGroupDef050 FindHeaderGroup(int colIndex)
        {
            foreach (var g in currentGroups)
            {
                if (colIndex >= g.StartCol && colIndex <= g.EndCol) return g;
            }
            return null;
        }

        private void OnGridCellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;

            if (e.ColumnIndex == currentStatusColIndex && e.Value != null)
            {
                string st = e.Value.ToString();
                if (st == "PASS")
                {
                    e.CellStyle.BackColor = PassFill;
                    e.CellStyle.ForeColor = PassText;
                    e.CellStyle.Font = new Drawing.Font(grid.Font, Drawing.FontStyle.Bold);
                }
                else if (st == "CHECK" || st == "RECONFIRM_REQUIRED")
                {
                    e.CellStyle.BackColor = CheckFill;
                    e.CellStyle.ForeColor = CheckText;
                    e.CellStyle.Font = new Drawing.Font(grid.Font, Drawing.FontStyle.Bold);
                }
                else if (st == "MISSING_DATA" || st == "INVALID")
                {
                    e.CellStyle.BackColor = MissingFill;
                    e.CellStyle.ForeColor = MissingText;
                    e.CellStyle.Font = new Drawing.Font(grid.Font, Drawing.FontStyle.Bold);
                }
            }
            else if (currentInputColIndices.Contains(e.ColumnIndex))
            {
                e.CellStyle.ForeColor = InputBlue;
            }

            if (activeBottomSheetIndex == 3 && e.RowIndex < grid.Rows.Count)
            {
                object sttVal = grid.Rows[e.RowIndex].Cells[0].Value;
                if (sttVal != null && sttVal.ToString() == "Σ")
                {
                    e.CellStyle.BackColor = Drawing.Color.FromArgb(217, 225, 242);
                    e.CellStyle.Font = new Drawing.Font(grid.Font, Drawing.FontStyle.Bold);
                }
            }
        }

        private void OnGridSelectionChanged(object sender, EventArgs e)
        {
            UpdateSelectedScopeBadge();
        }

        private void UpdateSelectedScopeBadge()
        {
            if (calcResult == null || grid.CurrentCell == null) return;
            int rowIdx = grid.CurrentCell.RowIndex;
            if (rowIdx < 0) return;

            if (activeBottomSheetIndex == 0 && rowIdx < calcResult.BdgklRows.Count)
                activeScopeLabel.Text = calcResult.BdgklRows[rowIdx].ScopeLabel;
            else if (activeBottomSheetIndex == 1 && rowIdx < calcResult.DnTxRows.Count)
                activeScopeLabel.Text = "ĐN.TX · " + calcResult.DnTxRows[rowIdx].ScopeLabel;
            else if (activeBottomSheetIndex == 2 && rowIdx < calcResult.NdpTxRows.Count)
                activeScopeLabel.Text = "NĐP.TX · " + calcResult.NdpTxRows[rowIdx].ScopeLabel;
            else if (activeBottomSheetIndex == 3)
                activeScopeLabel.Text = "THKL · Tổng hợp PASS";
        }

        private void OnRescanDwgClicked(object sender, EventArgs e)
        {
            if (activeDb == null)
            {
                MessageBox.Show(this, "Chưa có bản vẽ AutoCAD đang mở để quét lại.", "Quét lại DWG", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            SyncActiveTopPanelToModel(true);
            try
            {
                Floors054 scannedFloors;
                string scannedRaw;
                List<BdgklRoute050> scannedRoutes;
                string scannedNote;
                List<PipeRule057> scannedRules;

                BdgklCadAdapter050.LoadFromDrawing(activeDb, out scannedFloors, out scannedRaw, out scannedRoutes, out scannedNote, out scannedRules);

                rawFloors = scannedRaw;
                routeDefs = scannedRoutes;
                pipeRules = scannedRules;
                sourceNote = scannedNote;
                sourceNoteLabel.Text = sourceNote;

                if (lastSyncedFingerprint == initialLoadedModelFingerprint)
                {
                    sharedModel = scannedFloors;
                    lastSyncedFingerprint = sharedModel.Encode();
                    initialLoadedModelFingerprint = lastSyncedFingerprint;
                    tab1Fingerprint = lastSyncedFingerprint;
                    tab2Fingerprint = lastSyncedFingerprint;
                    suppressSync = true;
                    try { RebuildTopPanels(); }
                    finally { suppressSync = false; }
                }

                RecalculateAndBind(false);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Lỗi quét DWG: " + ex.Message, "Quét lại DWG", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnLoadSampleClicked(object sender, EventArgs e)
        {
            sharedModel = BdgklCalculator050.CreateSeededModel();
            routeDefs = BdgklCalculator050.CreateSeededRoutes();
            sourceNote = "Đang dùng Dữ liệu Mẫu A1 (Seeded — tham khảo trực tiếp)";
            sourceNoteLabel.Text = sourceNote;

            lastSyncedFingerprint = sharedModel.Encode();
            tab1Fingerprint = lastSyncedFingerprint;
            tab2Fingerprint = lastSyncedFingerprint;

            suppressSync = true;
            try { RebuildTopPanels(); }
            finally { suppressSync = false; }

            RecalculateAndBind(false);
        }

        private void OnSaveInputToDwgClicked(object sender, EventArgs e)
        {
            SyncActiveTopPanelToModel(true);
            if (activeDoc == null || activeDb == null)
            {
                MessageBox.Show(this, "Không có bản vẽ AutoCAD hiện hành để lưu INPUT.", "Lưu INPUT vào DWG", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (CadApp.DocumentManager.MdiActiveDocument != activeDoc)
            {
                MessageBox.Show(this, "Bản vẽ đang kích hoạt đã thay đổi; hãy đóng và mở lại từ bản vẽ cần lưu.", "Lưu INPUT vào DWG", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                using (activeDoc.LockDocument())
                {
                    bool undoStarted = false;
                    try
                    {
                        activeDoc.Editor.Command("_.UNDO", "_BEGIN");
                        undoStarted = true;
                    }
                    catch
                    {
                        undoStarted = false;
                    }

                    try
                    {
                        FloorsCad054.Save(activeDb, sharedModel, rawFloors);
                        rawFloors = sharedModel.Encode();
                        SavedToDrawing = true;
                        SavedModelSnapshot = sharedModel.Clone();
                    }
                    finally
                    {
                        if (undoStarted)
                        {
                            try { activeDoc.Editor.Command("_.UNDO", "_END"); }
                            catch { }
                        }
                    }
                }

                sourceNote = "Đã lưu INPUT vào DWG (Ctrl+S để lưu file .dwg)";
                sourceNoteLabel.Text = sourceNote;
                MessageBox.Show(this, "Đã lưu dữ liệu Mặt cắt tầng & Cao độ thiết bị vào bản vẽ DWG.\nNhấn Ctrl+S trong AutoCAD để lưu tệp .dwg ra đĩa.",
                    "Lưu INPUT vào DWG", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Lỗi lưu INPUT vào DWG: " + ex.Message, "Lưu INPUT vào DWG", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnExportExcelClicked(object sender, EventArgs e)
        {
            SyncActiveTopPanelToModel(true);
            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = "Excel Workbook (*.xlsx)|*.xlsx";
                dlg.FileName = "BDGKL_SplitView_TASK0050.xlsx";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    BdgklOpenXmlExporter050.ExportWorkbook(dlg.FileName, sharedModel, calcResult, panelTailPerEndM);
                    var errs = BdgklOpenXmlExporter050.ValidateWorkbook(dlg.FileName);
                    string msg = string.Format(
                        "Đã xuất Excel thành công:\n{0}\n\nOPENXML_ERRORS={1}\nPASS={2} | CHECK={3} | MISSING_DATA={4}",
                        dlg.FileName, errs.Count, calcResult.PassCount, calcResult.CheckCount, calcResult.MissingCount);
                    if (errs.Count > 0)
                        msg += "\n\nLỗi đầu tiên:\n" + errs[0];
                    MessageBox.Show(this, msg, "Xuất Excel OpenXML", MessageBoxButtons.OK,
                        errs.Count == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Lỗi xuất Excel: " + ex.Message, "Xuất Excel OpenXML", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private static Label CreateBadge(string text, Drawing.Color backColor, Drawing.Color foreColor)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                BackColor = backColor,
                ForeColor = foreColor,
                Font = new Drawing.Font("Segoe UI", 8f, Drawing.FontStyle.Bold),
                UseMnemonic = false,
                Padding = new Padding(8, 3, 8, 3),
                Margin = new Padding(6, 0, 0, 0)
            };
        }

        private static object BoxDouble(double? v)
        {
            return v.HasValue ? (object)v.Value : null;
        }
    }

    public static class BdgklSplitView050
    {
        private static int resolverRegistered;

        static BdgklSplitView050()
        {
            EnsureOpenXmlResolver();
        }

        public static void EnsureOpenXmlResolver()
        {
            if (Interlocked.Exchange(ref resolverRegistered, 1) == 0)
            {
                AppDomain.CurrentDomain.AssemblyResolve += ResolveOpenXmlAssembly;
            }
        }

        private static Assembly ResolveOpenXmlAssembly(object sender, ResolveEventArgs args)
        {
            if (args == null || string.IsNullOrEmpty(args.Name)) return null;
            string simpleName;
            try
            {
                simpleName = new AssemblyName(args.Name).Name;
            }
            catch
            {
                int comma = args.Name.IndexOf(',');
                simpleName = comma > 0 ? args.Name.Substring(0, comma).Trim() : args.Name.Trim();
            }

            if (!string.Equals(simpleName, "DocumentFormat.OpenXml", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(simpleName, "DocumentFormat.OpenXml.Framework", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(simpleName, "System.IO.Packaging", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(simpleName, "WindowsBase", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            foreach (var loaded in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    if (string.Equals(loaded.GetName().Name, simpleName, StringComparison.OrdinalIgnoreCase))
                        return loaded;
                }
                catch { }
            }

            string asmDir = null;
            try { asmDir = Path.GetDirectoryName(typeof(BdgklSplitView050).Assembly.Location); }
            catch { asmDir = null; }

            if (!string.IsNullOrEmpty(asmDir))
            {
                string cand = Path.Combine(asmDir, simpleName + ".dll");
                if (File.Exists(cand)) return Assembly.LoadFrom(cand);
            }

            string localFallback = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TVXD", "MEPS060", simpleName + ".dll");
            if (File.Exists(localFallback)) return Assembly.LoadFrom(localFallback);

            try
            {
                string coreDir = Path.GetDirectoryName(typeof(Floors054).Assembly.Location);
                if (!string.IsNullOrEmpty(coreDir))
                {
                    string cand2 = Path.Combine(coreDir, simpleName + ".dll");
                    if (File.Exists(cand2)) return Assembly.LoadFrom(cand2);
                }
            }
            catch { }

            return null;
        }

        public static void ShowModal(Floors054 initialFloors = null)
        {
            ShowModalWithResult(initialFloors);
        }

        internal static Floors054 ShowModalWithResult(Floors054 initialFloors)
        {
            EnsureOpenXmlResolver();
            var doc = CadApp.DocumentManager.MdiActiveDocument;
            if (doc == null)
            {
                if (initialFloors == null)
                {
                    MessageBox.Show("Chưa có bản vẽ AutoCAD đang mở.", "MEPS · BÓC KHỐI LƯỢNG",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return null;
                }
                using (var offlineForm = new BdgklSplitViewForm050(
                    null, null, initialFloors.Clone(), null, new List<BdgklRoute050>(),
                    "Chưa có bản vẽ AutoCAD đang mở — chỉ xem dữ liệu hiện tại.",
                    BdgklInputTab.LoadCatalogPipeRules(BdgklInputTab.ResolveCatalogPath())))
                {
                    CadApp.ShowModalDialog(offlineForm);
                    return offlineForm.SavedToDrawing ? offlineForm.SavedModelSnapshot : null;
                }
            }

            Floors054 floors;
            string rawFloors;
            List<BdgklRoute050> routes;
            string sourceNote;
            List<PipeRule057> pipeRules;

            BdgklCadAdapter050.LoadFromDrawing(doc.Database, out floors, out rawFloors, out routes, out sourceNote, out pipeRules);
            if (initialFloors != null)
            {
                floors = initialFloors.Clone();
                floors.SeedDevices();
                if (floors.floors.Count == 0)
                    floors.floors.Add(new Floor054 { name = "Tầng 1", rise = 0m });
                floors.Validate();
            }

            using (var form = new BdgklSplitViewForm050(doc, doc.Database, floors, rawFloors, routes, sourceNote, pipeRules))
            {
                CadApp.ShowModalDialog(form);
                return form.SavedToDrawing ? form.SavedModelSnapshot : null;
            }
        }

        public static string RunHeadlessExportForTest(Database db, string outXlsxPath)
        {
            EnsureOpenXmlResolver();
            if (db == null) throw new ArgumentNullException("db");
            if (string.IsNullOrWhiteSpace(outXlsxPath)) throw new ArgumentNullException("outXlsxPath");

            Floors054 floors;
            string rawFloors;
            List<BdgklRoute050> routes;
            string sourceNote;
            List<PipeRule057> pipeRules;

            BdgklCadAdapter050.LoadFromDrawing(db, out floors, out rawFloors, out routes, out sourceNote, out pipeRules);
            var calc = BdgklCalculator050.Recalculate(floors, routes, BdgklCalculator050.DefaultPanelTailPerEndM);
            BdgklOpenXmlExporter050.ExportWorkbook(outXlsxPath, floors, calc, BdgklCalculator050.DefaultPanelTailPerEndM);
            var errs = BdgklOpenXmlExporter050.ValidateWorkbook(outXlsxPath);

            string summary = string.Format(
                CultureInfo.InvariantCulture,
                "OK|PASS={0} CHECK={1} MISSING={2} TOTAL={3:0.00} OPENXML_ERRORS={4} ROUTES={5}",
                calc.PassCount, calc.CheckCount, calc.MissingCount, calc.TotalThklMaterialLength, errs.Count, routes.Count);
            if (errs.Count > 0)
                summary += " FIRST_ERR=" + errs[0];
            return summary;
        }
    }
}
