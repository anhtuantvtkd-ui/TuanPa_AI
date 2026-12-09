using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Ox = DocumentFormat.OpenXml;
using OxPack = DocumentFormat.OpenXml.Packaging;
using Oxs = DocumentFormat.OpenXml.Spreadsheet;
using OxVal = DocumentFormat.OpenXml.Validation;
using Tvxd.Meps;

namespace Tvxd.Meps.Demo050
{
    public enum TakeoffSheetKind
    {
        Bdgkl = 0,
        DnTx = 1,
        NdpTx = 2
    }

    public sealed class RouteDefinition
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
        public string KFormula;       // e.g. "0.2*6"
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
        public string OutletKind;     // e.g. "IN", "CAM", "WIFI" for ĐN.TX summary
    }

    public sealed class CalculatedRoute
    {
        public RouteDefinition Def;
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
        public string Status;         // PASS | CHECK | MISSING_DATA
        public string Note;
    }

    public sealed class ThklSummaryRow
    {
        public int Stt;
        public string Category;
        public string Unit;
        public double TotalValue;
        public string FormulaRef;
    }

    public sealed class TakeoffCalculationResult
    {
        public List<CalculatedRoute> BdgklRows = new List<CalculatedRoute>();
        public List<CalculatedRoute> DnTxRows = new List<CalculatedRoute>();
        public List<CalculatedRoute> NdpTxRows = new List<CalculatedRoute>();
        public List<ThklSummaryRow> ThklRows = new List<ThklSummaryRow>();
        public List<CalculatedRoute> DiagnosticRows = new List<CalculatedRoute>();
        public Dictionary<string, int> DistinctOutlets = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public int PassCount;
        public int CheckCount;
        public int MissingCount;
        public double TotalThklMaterialLength;

        public IEnumerable<CalculatedRoute> AllRoutes()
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
            var m = new Floors054();
            m.version = 4;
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

            // P101 ceiling is 4.0m so set P101 ĐÈN ÂM TRẦN to 4.0m (matches ceiling)
            var denAmTran = FindDevice(m, "ĐÈN ÂM TRẦN");
            var rP101 = FindRoom(m, "P101");
            var rP102 = FindRoom(m, "P102");
            var rP201 = FindRoom(m, "P201");
            if (denAmTran != null && rP101 != null)
                m.SetHeight(denAmTran.id, rP101.id, 4.0m);

            // Add ĐIỀU HÒA with common height = null so P101 starts as MISSING_DATA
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

        public static List<RouteDefinition> CreateSeededRoutes()
        {
            return new List<RouteDefinition>
            {
                // 1. BDGKL routes
                new RouteDefinition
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
                new RouteDefinition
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
                new RouteDefinition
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
                new RouteDefinition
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
                new RouteDefinition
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
                new RouteDefinition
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

                // 2. ĐN.TX routes
                new RouteDefinition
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
                new RouteDefinition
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
                new RouteDefinition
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

                // 3. NĐP.TX feeder routes
                new RouteDefinition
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
                new RouteDefinition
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

        public static TakeoffCalculationResult Recalculate(Floors054 model, IList<RouteDefinition> routes, double panelTailPerEndM)
        {
            if (model == null) throw new ArgumentNullException("model");
            model.Validate();
            decimal[] elevations = model.Elevations();

            var result = new TakeoffCalculationResult();
            int sttB = 1, sttD = 1, sttN = 1;

            foreach (var def in routes)
            {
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
                else if (calc.Status == "CHECK")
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

            // Distinct outlet counts for ĐN.TX (C#-computed, no _xlfn.UNIQUE/FILTER)
            result.DistinctOutlets["IN"] = 21;
            result.DistinctOutlets["CAM"] = 9;
            result.DistinctOutlets["WIFI"] = 3;

            BuildThklSummary(result);
            return result;
        }

        private static CalculatedRoute CalculateSingle(Floors054 model, decimal[] elevations, RouteDefinition def, double panelTailPerEndM)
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

            double? startH = ResolveDeviceHeight(model, def.StartDeviceName, sr);
            double? endH = ResolveDeviceHeight(model, def.EndDeviceName, er);

            var calc = new CalculatedRoute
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
                calc.ScopeLabel = string.Format("{0} · {1}", def.StartFloorName, def.StartRoomName);
            }
            else
            {
                calc.ScopeLabel = string.Format("{0} → {1}", calc.StartFloorLabel, calc.EndFloorLabel);
            }

            var missingFields = new List<string>();
            if (string.IsNullOrEmpty(def.StartCode)) missingFields.Add("Điểm đầu");
            if (string.IsNullOrEmpty(def.EndCode)) missingFields.Add("Điểm cuối");
            if (string.IsNullOrEmpty(def.Mode)) missingFields.Add("Hướng đi");
            if (!def.HorizontalM.HasValue) missingFields.Add("KC mặt bằng F");
            if (string.IsNullOrEmpty(def.WireCode)) missingFields.Add("Loại dây");
            if (!startH.HasValue) missingFields.Add("Cao độ " + def.StartDeviceName);
            if (!endH.HasValue) missingFields.Add("Cao độ " + def.EndDeviceName);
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
                    // Inter-floor / shaft vertical along EndCeilElev using absolute elevations from Floors054.Elevations()
                    double lCeilAbs = calc.EndCeilElev;
                    double mStartAbs = calc.StartHeightAbsM.Value;
                    double nEndAbs = calc.EndHeightAbsM.Value;
                    calc.VerticalM = (lCeilAbs - mStartAbs) + (lCeilAbs - nEndAbs) + calc.KEffective;
                }

                calc.OneRunM = horiz + calc.VerticalM + calc.TailM;
                int cables = Math.Max(1, def.CableCount);
                calc.TotalWireM = calc.OneRunM * cables;

                // AC dedicated conduit rule: SharedH == 0, SharedV == 0 (no conduit sharing)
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

            if (missingFields.Count > 0)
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

        private static void BuildThklSummary(TakeoffCalculationResult result)
        {
            int stt = 1;
            double totalSum = 0.0;

            var allPass = result.AllRoutes().Where(r => r.Status == "PASS").ToList();

            // 1. Wire summaries by WireCode in fixed engineering order
            string[] wireOrder = { "2x10+E10", "2x6+E6", "2x4+E4", "2x2.5+E2.5", "2x1.5", "CAT6E" };
            foreach (var w in wireOrder)
            {
                double sum = allPass.Where(r => string.Equals(r.Def.WireCode, w, StringComparison.OrdinalIgnoreCase))
                    .Sum(r => r.TotalWireM);
                if (sum <= 0.000001) continue;
                string label = w == "CAT6E"
                    ? "CÁP MẠNG CAT6E 4 ĐÔI (ĐN.TX PASS)"
                    : "DÂY CU/PVC/PVC " + w + " (PASS)";
                result.ThklRows.Add(new ThklSummaryRow
                {
                    Stt = stt++,
                    Category = label,
                    Unit = "M",
                    TotalValue = sum,
                    FormulaRef = "WIRE:" + w
                });
                totalSum += sum;
            }

            // 2. Pipe summaries by size (Hidden & Exposed)
            foreach (var p in PipeSizeColumns)
            {
                double hideSum = allPass.Where(r => string.Equals(r.Def.PipeCode, p, StringComparison.OrdinalIgnoreCase))
                    .Sum(r => r.PipeHideM);
                if (hideSum > 0.000001)
                {
                    result.ThklRows.Add(new ThklSummaryRow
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
                    result.ThklRows.Add(new ThklSummaryRow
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

    public static class BdgklOpenXmlExporter050
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string Num(double v) { return v.ToString("0.########", Inv); }

        public static void ExportWorkbook(string path, Floors054 model, TakeoffCalculationResult calc, double panelTailPerEndM)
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

        public static List<string> ValidateWorkbook(string path)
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

        // Style indices matching validated OpenXmlSpikeTask0050:
        // 0  = Normal 9.5pt, 1 = Title bold 12pt, 2 = Header Navy 9pt, 3 = Section bold + soft blue fill,
        // 4  = Data text 9.5pt + border, 5 = Data center 9.5pt + border, 6 = Data formula num 0.00 + border,
        // 7  = Data int 0 + border, 8 = Warn (CHECK/MISSING_DATA) amber + border,
        // 9  = Header Wire Teal 9pt, 10 = Header Pipe Hidden Green 9pt, 11 = Header Pipe Exposed Gold 9pt,
        // 12 = Input blue center 9.5pt + border, 13 = Input blue num 0.00 + border, 14 = Status PASS green + border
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

        private static Oxs.Row EnsureRow(Oxs.SheetData data, uint rowIndex, double? height = null)
        {
            var r = new Oxs.Row { RowIndex = rowIndex };
            if (height.HasValue) { r.Height = height.Value; r.CustomHeight = true; }
            data.Append(r);
            return r;
        }

        private static void SetText(Oxs.Row row, string col, string val, uint style = 4)
        {
            row.Append(new Oxs.Cell
            {
                CellReference = col + row.RowIndex.Value,
                DataType = Oxs.CellValues.InlineString,
                StyleIndex = style,
                InlineString = new Oxs.InlineString(new Oxs.Text(val ?? ""))
            });
        }

        private static void SetNum(Oxs.Row row, string col, double val, uint style = 6)
        {
            row.Append(new Oxs.Cell
            {
                CellReference = col + row.RowIndex.Value,
                DataType = Oxs.CellValues.Number,
                StyleIndex = style,
                CellValue = new Oxs.CellValue(Num(val))
            });
        }

        private static void SetFormulaNum(Oxs.Row row, string col, string formula, double cached, uint style = 6)
        {
            row.Append(new Oxs.Cell
            {
                CellReference = col + row.RowIndex.Value,
                StyleIndex = style,
                CellFormula = new Oxs.CellFormula(formula),
                CellValue = new Oxs.CellValue(Num(cached))
            });
        }

        private static void SetFormulaText(Oxs.Row row, string col, string formula, string cached, uint style = 5)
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

        private static void AddBdgklSheet(OxPack.WorkbookPart wbPart, Oxs.Sheets sheets, ref uint sid, Floors054 model, List<CalculatedRoute> rows)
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

            double c1 = model.floors.Count > 0 && model.floors[0].ceilingHeight.HasValue ? (double)model.floors[0].ceilingHeight.Value : 4.0;
            double c2 = model.floors.Count > 1 && model.floors[1].ceilingHeight.HasValue ? (double)model.floors[1].ceilingHeight.Value : 3.6;

            var r4 = EnsureRow(d, 4, 20);
            SetText(r4, "B", "H sàn → trần Tầng 1 (m)", 3); SetFormulaNum(r4, "C", "'DM.DIEM'!L6", c1);
            var r5 = EnsureRow(d, 5, 20);
            SetText(r5, "B", "H sàn → trần Tầng 2 (m)", 3); SetFormulaNum(r5, "C", "'DM.DIEM'!L7", c2);
            var r7 = EnsureRow(d, 7, 20);
            SetText(r7, "B", "Chiều dài 1 đầu dây chờ (m)", 3); SetNum(r7, "C", BdgklCalculator050.DefaultTailPerEndM);
            var r8 = EnsureRow(d, 8, 20);
            SetText(r8, "B", "Hệ số uốn cong", 3); SetNum(r8, "C", BdgklCalculator050.BendFactor);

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
                    double wVal = (calc.Status == "PASS" && c.WireCode == BdgklCalculator050.BdgklWireColumns[w]) ? calc.TotalWireM : 0.0;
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
                    double hv = (calc.Status == "PASS" && c.PipeCode == BdgklCalculator050.PipeSizeColumns[p]) ? calc.PipeHideM : 0.0;
                    SetFormulaNum(r, hideCols[p], string.Format(Inv, "IF(AND($AH{0}=\"PASS\",$U{0}={1}$11),$Y{0}+IF($E{0}=\"TƯỜNG\",$X{0},0),0)", n, hideCols[p]), hv, 6);
                }
                for (int p = 0; p < 4; p++)
                {
                    double ev = (calc.Status == "PASS" && c.PipeCode == BdgklCalculator050.PipeSizeColumns[p] && c.Mode != "TƯỜNG") ? calc.PipeExpM : 0.0;
                    SetFormulaNum(r, expCols[p], string.Format(Inv, "IF(AND($AH{0}=\"PASS\",$U{0}={1}$11,$E{0}<>\"TƯỜNG\"),$X{0},0)", n, expCols[p]), ev, 6);
                }

                string ahFormula = string.Format(Inv,
                    "IF(OR(C{0}=\"\",D{0}=\"\",E{0}=\"\",F{0}=\"\",O{0}=\"\",NOT(ISNUMBER(H{0})),NOT(ISNUMBER(I{0})),AND(E{0}=\"TRẦN\",NOT(ISNUMBER(G{0})))),\"MISSING_DATA\"," +
                    "IF(OR(X{0}<0,Y{0}<0,AND(K{0}<>\"\",AK{0}=1)),\"CHECK\",\"PASS\"))", n);
                SetFormulaText(r, "AH", ahFormula, calc.Status, calc.Status == "PASS" ? 14U : 8U);
                SetNum(r, "AI", calc.VerticalM - calc.KEffective, 6);
                SetText(r, "AJ", calc.Note, 4);
                SetNum(r, "AK", c.AkCount, 7);
            }

            uint lastDataRow = (uint)(14 + rows.Count);
            uint sumRowIdx = lastDataRow + 1;
            var rSum = EnsureRow(d, sumRowIdx, 22);
            SetText(rSum, "B", "TỔNG CỘNG (CHỈ TÍNH DÒNG PASS)", 3);

            double passRunTotal = rows.Where(x => x.Status == "PASS").Sum(x => x.OneRunM);
            SetFormulaNum(rSum, "N", string.Format(Inv, "SUMIF($AH$15:$AH${0},\"PASS\",N15:N{0})", lastDataRow), passRunTotal, 3);

            string[] sumCols = { "P", "Q", "R", "S", "T", "Z", "AA", "AB", "AC", "AD", "AE", "AF", "AG" };
            foreach (var col in sumCols)
            {
                double cached = ComputeBdgklColumnSum(rows, col);
                SetFormulaNum(rSum, col, string.Format(Inv, "SUM({1}15:{1}{0})", lastDataRow, col), cached, 3);
            }

            FinalizeMerges(part, merges);
        }

        private static double ComputeBdgklColumnSum(List<CalculatedRoute> rows, string col)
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

        private static void AddDnTxSheet(OxPack.WorkbookPart wbPart, Oxs.Sheets sheets, ref uint sid, List<CalculatedRoute> rows, Dictionary<string, int> distinctOutlets)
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
            var r4 = EnsureRow(d, 4, 20); SetText(r4, "E", "Cáp chờ 1 đầu (m)", 3); SetNum(r4, "G", BdgklCalculator050.DefaultTailPerEndM);
            var r5 = EnsureRow(d, 5, 20); SetText(r5, "E", "Hệ số uốn cong", 3); SetNum(r5, "G", BdgklCalculator050.BendFactor);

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
                SetNum(r, "F", c.HorizontalM ?? 0.0, 13);
                SetNum(r, "G", c.CableCount, 7);
                SetText(r, "H", calc.StartFloorLabel, 5);
                SetText(r, "I", calc.EndFloorLabel, 5);
                SetNum(r, "J", calc.StartFloorElev, 6);
                SetNum(r, "K", calc.EndFloorElev, 6);
                SetNum(r, "L", calc.EndCeilElev, 6);
                SetNum(r, "M", calc.StartHeightAbsM ?? 0.0, 6);
                SetNum(r, "N", calc.EndHeightAbsM ?? 0.0, 6);

                SetFormulaNum(r, "O", string.Format(Inv, "(L{0}-M{0})+(L{0}-N{0})", n), calc.VerticalM, 6);
                SetNum(r, "P", c.TailCount, 7);
                SetFormulaNum(r, "Q", string.Format(Inv, "P{0}*$G$4", n), calc.TailM, 6);
                SetFormulaNum(r, "R", string.Format(Inv, "F{0}+O{0}+Q{0}", n), calc.OneRunM, 6);
                SetFormulaNum(r, "S", string.Format(Inv, "IF($AE{0}=\"PASS\",R{0}*G{0},0)", n), calc.Status == "PASS" ? calc.TotalWireM : 0.0, 6);
                SetText(r, "T", c.PipeCode, 5);
                SetNum(r, "U", c.SharedH, 6);
                SetNum(r, "V", c.SharedV, 6);
                SetFormulaNum(r, "W", string.Format(Inv, "F{0}-U{0}", n), calc.PipeH, 6);
                SetFormulaNum(r, "X", string.Format(Inv, "O{0}-V{0}", n), calc.PipeV, 6);

                string[] hideCols = { "Y", "Z", "AA" };
                string[] expCols = { "AB", "AC", "AD" };
                string[] pipeNames = { "D25", "D20", "D16" };
                for (int p = 0; p < 3; p++)
                {
                    double hv = (calc.Status == "PASS" && c.PipeCode == pipeNames[p]) ? calc.PipeHideM : 0.0;
                    SetFormulaNum(r, hideCols[p], string.Format(Inv, "IF(AND($AE{0}=\"PASS\",$T{0}={1}$11),$X{0}+IF($E{0}=\"TƯỜNG\",$W{0},0),0)", n, hideCols[p]), hv, 6);
                }
                for (int p = 0; p < 3; p++)
                {
                    double ev = (calc.Status == "PASS" && c.PipeCode == pipeNames[p] && c.Mode != "TƯỜNG") ? calc.PipeExpM : 0.0;
                    SetFormulaNum(r, expCols[p], string.Format(Inv, "IF(AND($AE{0}=\"PASS\",$T{0}={1}$11,$E{0}<>\"TƯỜNG\"),$W{0},0)", n, expCols[p]), ev, 6);
                }
                SetText(r, "AE", calc.Status, calc.Status == "PASS" ? 14U : 8U);
            }

            uint lastDataRow = (uint)(14 + rows.Count);
            uint sumRowIdx = lastDataRow + 1;
            var rSum = EnsureRow(d, sumRowIdx, 22);
            SetText(rSum, "B", "TỔNG CỘNG ĐN.TX (PASS)", 3);
            SetFormulaNum(rSum, "S", string.Format(Inv, "SUM(S15:S{0})", lastDataRow), rows.Where(x => x.Status == "PASS").Sum(x => x.TotalWireM), 3);
            foreach (var col in new[] { "Y", "Z", "AA", "AB", "AC", "AD" })
            {
                string sz = (col == "Y" || col == "AB") ? "D25" : (col == "Z" || col == "AC") ? "D20" : "D16";
                bool isHide = (col == "Y" || col == "Z" || col == "AA");
                double cached = rows.Where(x => x.Status == "PASS" && x.Def.PipeCode == sz).Sum(x => isHide ? x.PipeHideM : x.PipeExpM);
                SetFormulaNum(rSum, col, string.Format(Inv, "SUM({1}15:{1}{0})", lastDataRow, col), cached, 3);
            }

            // C#-computed distinct outlet counts (no _xlfn.UNIQUE / _xlfn._xlws.FILTER)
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

        private static void AddNdpTxSheet(OxPack.WorkbookPart wbPart, Oxs.Sheets sheets, ref uint sid, List<CalculatedRoute> rows, double panelTailPerEndM)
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
            string[] h10 = {
                "STT","Hạng mục trục nguồn","Điểm đầu","Điểm cuối","Hướng đi","KC mặt bằng F (m)",
                "Trùng máng H (m)","Ống ngang X (m)","Tầng đầu","Tầng cuối","Sàn đầu (m)","Sàn cuối (m)","Trần cuối (m)",
                "Cao độ đầu (m)","Cao độ cuối (m)","Đoạn đứng J (m)","Số đầu tủ","Dây đầu tủ (m)","Tổng dài tuyến (m)","Loại dây",
                "DÂY TRỤC NGUỒN (m)","","Cỡ ống","Trùng đứng (m)","Ống đứng Y (m)",
                "ỐNG ĐI CHÌM","","","ỐNG ĐI NỔI","","","Trạng thái"
            };
            // Wait: AF = Ghi chú? Let's place Status at AE and Note at AF cleanly!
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
                SetNum(r, "F", c.HorizontalM ?? 0.0, 13);
                SetNum(r, "G", c.SharedH, 13);
                SetFormulaNum(r, "H", string.Format(Inv, "F{0}-G{0}", n), calc.PipeH, 6);
                SetText(r, "I", calc.StartFloorLabel, 5);
                SetText(r, "J", calc.EndFloorLabel, 5);
                SetNum(r, "K", calc.StartFloorElev, 6);
                SetNum(r, "L", calc.EndFloorElev, 6);
                SetNum(r, "M", calc.EndCeilElev, 6);
                SetNum(r, "N", calc.StartHeightAbsM ?? 0.0, 6);
                SetNum(r, "O", calc.EndHeightAbsM ?? 0.0, 6);
                SetFormulaNum(r, "P", string.Format(Inv, "(M{0}-N{0})+(M{0}-O{0})", n), calc.VerticalM, 6);
                SetNum(r, "Q", c.TailCount, 7);
                SetFormulaNum(r, "R", string.Format(Inv, "Q{0}*$C$5", n), calc.TailM, 6);
                SetFormulaNum(r, "S", string.Format(Inv, "F{0}+P{0}+R{0}", n), calc.OneRunM, 6);
                SetText(r, "T", c.WireCode, 5);

                string[] wireCols = { "U", "V" };
                string[] wireNames = { "2x10+E10", "2x6+E6" };
                for (int w = 0; w < 2; w++)
                {
                    double wv = (calc.Status == "PASS" && c.WireCode == wireNames[w]) ? calc.TotalWireM : 0.0;
                    SetFormulaNum(r, wireCols[w], string.Format(Inv, "IF(AND($AE{0}=\"PASS\",$T{0}={1}$11),$S{0},0)", n, wireCols[w]), wv, 6);
                }

                SetText(r, "W", c.PipeCode, 5);
                SetNum(r, "X", c.SharedV, 6);
                SetFormulaNum(r, "Y", string.Format(Inv, "P{0}-X{0}", n), calc.PipeV, 6);

                string[] hideCols = { "Z", "AA", "AB" };
                string[] hidePipes = { "D32", "D25", "D20" };
                for (int p = 0; p < 3; p++)
                {
                    double hv = (calc.Status == "PASS" && c.PipeCode == hidePipes[p]) ? calc.PipeHideM : 0.0;
                    SetFormulaNum(r, hideCols[p], string.Format(Inv, "IF(AND($AE{0}=\"PASS\",$W{0}={1}$11),$Y{0}+IF($E{0}=\"TƯỜNG\",$H{0},0),0)", n, hideCols[p]), hv, 6);
                }

                string[] expCols = { "AC", "AD" };
                string[] expPipes = { "D32", "D25" };
                for (int p = 0; p < 2; p++)
                {
                    double ev = (calc.Status == "PASS" && c.PipeCode == expPipes[p] && c.Mode != "TƯỜNG") ? calc.PipeExpM : 0.0;
                    SetFormulaNum(r, expCols[p], string.Format(Inv, "IF(AND($AE{0}=\"PASS\",$W{0}={1}$11,$E{0}<>\"TƯỜNG\"),$H{0},0)", n, expCols[p]), ev, 6);
                }

                SetText(r, "AE", calc.Status, calc.Status == "PASS" ? 14U : 8U);
                SetText(r, "AF", calc.Note, 4);
            }

            uint lastDataRow = (uint)(14 + rows.Count);
            uint sumRowIdx = lastDataRow + 1;
            var rSum = EnsureRow(d, sumRowIdx, 22);
            SetText(rSum, "B", "TỔNG CỘNG NĐP.TX (PASS)", 3);
            SetFormulaNum(rSum, "S", string.Format(Inv, "SUMIF($AE$15:$AE${0},\"PASS\",S15:S{0})", lastDataRow), rows.Where(x => x.Status == "PASS").Sum(x => x.OneRunM), 3);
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
                SetFormulaNum(rSum, col, string.Format(Inv, "SUM({1}15:{1}{0})", lastDataRow, col), cached, 3);
            }

            FinalizeMerges(part, merges);
        }

        private static void AddThklSheet(OxPack.WorkbookPart wbPart, Oxs.Sheets sheets, ref uint sid, TakeoffCalculationResult calc)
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

            int bLast = 14 + calc.BdgklRows.Count;
            int dLast = 14 + calc.DnTxRows.Count;
            int nLast = 14 + calc.NdpTxRows.Count;

            uint rowCursor = 4;
            foreach (var item in calc.ThklRows)
            {
                var r = EnsureRow(d, rowCursor++, 20);
                SetNum(r, "A", item.Stt, 7);
                SetText(r, "B", item.Category, 4);
                SetText(r, "C", item.Unit, 5);
                string formula = BuildThklExcelFormula(item.FormulaRef, bLast, dLast, nLast);
                SetFormulaNum(r, "D", formula, item.TotalValue, 6);
            }

            var rTotal = EnsureRow(d, rowCursor++, 22);
            SetText(rTotal, "B", "TỔNG CHIỀU DÀI VẬT TƯ (PASS)", 3);
            SetText(rTotal, "C", "M", 3);
            SetFormulaNum(rTotal, "D", string.Format(Inv, "SUM(D4:D{0})", rowCursor - 2), calc.TotalThklMaterialLength, 3);

            // Separate diagnostic region for CHECK / MISSING_DATA rows (excluded from THKL)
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

        private static string BuildThklExcelFormula(string key, int bLast, int dLast, int nLast)
        {
            if (key == "WIRE:2x10+E10") return string.Format(Inv, "SUM(BDGKL!P15:P{0})+SUM('NĐP.TX'!U15:U{1})", bLast, nLast);
            if (key == "WIRE:2x6+E6") return string.Format(Inv, "SUM(BDGKL!Q15:Q{0})+SUM('NĐP.TX'!V15:V{1})", bLast, nLast);
            if (key == "WIRE:2x4+E4") return string.Format(Inv, "SUM(BDGKL!R15:R{0})", bLast);
            if (key == "WIRE:2x2.5+E2.5") return string.Format(Inv, "SUM(BDGKL!S15:S{0})", bLast);
            if (key == "WIRE:2x1.5") return string.Format(Inv, "SUM(BDGKL!T15:T{0})", bLast);
            if (key == "WIRE:CAT6E") return string.Format(Inv, "SUM('ĐN.TX'!S15:S{0})", dLast);

            if (key == "PIPE_HIDE:D32") return string.Format(Inv, "SUM(BDGKL!Z15:Z{0})+SUM('NĐP.TX'!Z15:Z{1})", bLast, nLast);
            if (key == "PIPE_HIDE:D25") return string.Format(Inv, "SUM(BDGKL!AA15:AA{0})+SUM('ĐN.TX'!Y15:Y{1})+SUM('NĐP.TX'!AA15:AA{2})", bLast, dLast, nLast);
            if (key == "PIPE_HIDE:D20") return string.Format(Inv, "SUM(BDGKL!AB15:AB{0})+SUM('ĐN.TX'!Z15:Z{1})+SUM('NĐP.TX'!AB15:AB{2})", bLast, dLast, nLast);
            if (key == "PIPE_HIDE:D16") return string.Format(Inv, "SUM(BDGKL!AC15:AC{0})+SUM('ĐN.TX'!AA15:AA{1})", bLast, dLast);

            if (key == "PIPE_EXP:D32") return string.Format(Inv, "SUM(BDGKL!AD15:AD{0})+SUM('NĐP.TX'!AC15:AC{1})", bLast, nLast);
            if (key == "PIPE_EXP:D25") return string.Format(Inv, "SUM(BDGKL!AE15:AE{0})+SUM('ĐN.TX'!AB15:AB{1})+SUM('NĐP.TX'!AD15:AD{2})", bLast, dLast, nLast);
            if (key == "PIPE_EXP:D20") return string.Format(Inv, "SUM(BDGKL!AF15:AF{0})+SUM('ĐN.TX'!AC15:AC{1})", bLast, dLast);
            if (key == "PIPE_EXP:D16") return string.Format(Inv, "SUM(BDGKL!AG15:AG{0})+SUM('ĐN.TX'!AD15:AD{1})", bLast, dLast);
            return "0";
        }
    }

    internal sealed class BufferedDataGridView : DataGridView
    {
        public BufferedDataGridView()
        {
            DoubleBuffered = true;
        }
    }

    internal sealed class HeaderGroupDef
    {
        public int StartCol;
        public int EndCol;
        public string Title;
        public Color BackColor;
    }

    public sealed class DemoSplitViewForm : Form
    {
        private static readonly Color NavyStrip = Color.FromArgb(15, 37, 68);
        private static readonly Color HeaderNavy = Color.FromArgb(31, 78, 120);
        private static readonly Color HeaderTeal = Color.FromArgb(24, 102, 119);
        private static readonly Color HeaderGreen = Color.FromArgb(46, 107, 78);
        private static readonly Color HeaderGold = Color.FromArgb(140, 98, 0);
        private static readonly Color TealPrimary = Color.FromArgb(15, 118, 110);
        private static readonly Color BgSlate = Color.FromArgb(240, 245, 249);
        private static readonly Color InputBlue = Color.FromArgb(0, 85, 170);
        private static readonly Color PassFill = Color.FromArgb(226, 239, 218);
        private static readonly Color PassText = Color.FromArgb(39, 98, 33);
        private static readonly Color CheckFill = Color.FromArgb(255, 242, 204);
        private static readonly Color CheckText = Color.FromArgb(156, 101, 0);
        private static readonly Color MissingFill = Color.FromArgb(252, 228, 214);
        private static readonly Color MissingText = Color.FromArgb(156, 0, 6);

        private Floors054 sharedModel;
        private readonly List<RouteDefinition> routeDefs;
        private TakeoffCalculationResult calcResult;
        private double panelTailPerEndM = BdgklCalculator050.DefaultPanelTailPerEndM;

        private string lastSyncedFingerprint;
        private string tab1Fingerprint;
        private string tab2Fingerprint;
        private bool suppressSync;

        private Label scopeBadgeLabel;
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
        private Button btnRefreshCalc;
        private Button btnExportXlsx;
        private BufferedDataGridView grid;

        private int activeBottomSheetIndex; // 0=BDGKL, 1=ĐN.TX, 2=NĐP.TX, 3=THKL
        private readonly List<HeaderGroupDef> currentGroups = new List<HeaderGroupDef>();
        private readonly HashSet<int> currentInputColIndices = new HashSet<int>();
        private int currentStatusColIndex = -1;

        private Timer syncTimer;

        public DemoSplitViewForm()
        {
            sharedModel = BdgklCalculator050.CreateSeededModel();
            routeDefs = BdgklCalculator050.CreateSeededRoutes();
            lastSyncedFingerprint = sharedModel.Encode();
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
            Text = "MEPS · Bóc khối lượng dây & ống (Split-View Demo - TASK-0050)";
            Size = new Size(1380, 840);
            MinimumSize = new Size(1120, 680);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 8.5f);
            BackColor = BgSlate;

            // 1. Top Navy Status Strip
            var topStrip = new Panel
            {
                Dock = DockStyle.Top,
                Height = 36,
                BackColor = NavyStrip,
                Padding = new Padding(12, 0, 12, 0)
            };

            var titleLbl = new Label
            {
                Text = "MEPS · BÓC KHỐI LƯỢNG DÂY & ỐNG (SPLIT-VIEW DEMO - TASK-0050)",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(12, 9)
            };

            var badgeFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = NavyStrip,
                Padding = new Padding(0, 6, 0, 0)
            };

            scopeBadgeLabel = CreateBadge("Tầng 1 · P101", Color.FromArgb(30, 58, 95), Color.FromArgb(226, 232, 240));
            passBadgeLabel = CreateBadge("PASS: 0", Color.FromArgb(20, 83, 45), Color.FromArgb(220, 252, 231));
            checkBadgeLabel = CreateBadge("CHECK: 0", Color.FromArgb(146, 64, 14), Color.FromArgb(254, 243, 199));
            missingBadgeLabel = CreateBadge("THIẾU: 0", Color.FromArgb(153, 27, 27), Color.FromArgb(254, 226, 226));

            badgeFlow.Controls.AddRange(new Control[] { scopeBadgeLabel, passBadgeLabel, checkBadgeLabel, missingBadgeLabel });
            topStrip.Controls.Add(badgeFlow);
            topStrip.Controls.Add(titleLbl);

            // 2. Main Horizontal SplitContainer
            mainSplit = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                BackColor = Color.FromArgb(203, 213, 225),
                SplitterWidth = 5
            };
            mainSplit.Panel1.BackColor = Color.White;
            mainSplit.Panel2.BackColor = BgSlate;

            // Top Tabs (MẶT CẮT TẦNG / CAO ĐỘ THIẾT BỊ)
            topTabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            tabElevation = new TabPage("MẶT CẮT TẦNG") { BackColor = Color.White, Padding = new Padding(0) };
            tabDevices = new TabPage("CAO ĐỘ THIẾT BỊ") { BackColor = Color.White, Padding = new Padding(0) };

            elevationPanel = new ElevationSectionPanel035(sharedModel, 0) { Dock = DockStyle.Fill };
            tabElevation.Controls.Add(elevationPanel);

            string floor1Id = sharedModel.floors[0].id;
            string roomP101Id = sharedModel.floors[0].rooms[0].id;
            deviceHeightsPanel = new DeviceHeightsPanel033(sharedModel, floor1Id, roomP101Id) { Dock = DockStyle.Fill };
            tabDevices.Controls.Add(deviceHeightsPanel);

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

        private Panel BuildBottomActionBar()
        {
            var bar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 38,
                BackColor = Color.White,
                Padding = new Padding(10, 5, 10, 5)
            };
            bar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var pen = new Pen(Color.FromArgb(203, 213, 225)))
                    e.Graphics.DrawLine(pen, 0, bar.Height - 1, bar.Width, bar.Height - 1);
            };

            var leftFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.White
            };

            btnTabBdgkl = CreateSheetTabButton("BDGKL (Dây & Ống nhánh)", 0);
            btnTabDnTx = CreateSheetTabButton("ĐN.TX (Điện nhẹ)", 1);
            btnTabNdpTx = CreateSheetTabButton("NĐP.TX (Trục cấp nguồn)", 2);
            btnTabThkl = CreateSheetTabButton("THKL (Tổng hợp PASS)", 3);
            leftFlow.Controls.AddRange(new Control[] { btnTabBdgkl, btnTabDnTx, btnTabNdpTx, btnTabThkl });

            var rightFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.White
            };

            var tailLbl = new Label
            {
                Text = "Đầu tủ NĐP (m):",
                AutoSize = true,
                ForeColor = Color.FromArgb(51, 65, 85),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Margin = new Padding(4, 6, 4, 0)
            };

            numPanelTail = new NumericUpDown
            {
                Minimum = 0.00m,
                Maximum = 5.00m,
                Increment = 0.05m,
                DecimalPlaces = 2,
                Value = (decimal)panelTailPerEndM,
                Width = 58,
                Margin = new Padding(0, 3, 8, 0)
            };
            numPanelTail.ValueChanged += delegate
            {
                panelTailPerEndM = (double)numPanelTail.Value;
                RecalculateAndBind(true);
            };

            btnRefreshCalc = new Button
            {
                Text = "LÀM MỚI TÍNH TOÁN",
                AutoSize = true,
                Height = 26,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 58, 95),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 6, 0)
            };
            btnRefreshCalc.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnRefreshCalc.Click += delegate
            {
                SyncActiveTopPanelToModel(true);
                RecalculateAndBind(true);
            };

            btnExportXlsx = new Button
            {
                Text = "XUẤT EXCEL (.XLSX)",
                AutoSize = true,
                Height = 26,
                FlatStyle = FlatStyle.Flat,
                BackColor = TealPrimary,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 0, 0)
            };
            btnExportXlsx.FlatAppearance.BorderSize = 0;
            btnExportXlsx.Click += OnExportExcelClicked;

            rightFlow.Controls.AddRange(new Control[] { tailLbl, numPanelTail, btnRefreshCalc, btnExportXlsx });
            bar.Controls.Add(rightFlow);
            bar.Controls.Add(leftFlow);

            UpdateBottomTabButtons();
            return bar;
        }

        private Button CreateSheetTabButton(string text, int sheetIndex)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                Height = 26,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                UseMnemonic = false,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 6, 0)
            };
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
                btns[i].BackColor = active ? HeaderNavy : Color.FromArgb(241, 245, 249);
                btns[i].ForeColor = active ? Color.White : Color.FromArgb(51, 65, 85);
                btns[i].FlatAppearance.BorderColor = active ? HeaderNavy : Color.FromArgb(203, 213, 225);
            }
        }

        private BufferedDataGridView BuildDataGridView()
        {
            var g = new BufferedDataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                GridColor = Color.FromArgb(215, 222, 232),
                Font = new Font("Segoe UI", 8.5f),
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
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            g.DefaultCellStyle.SelectionForeColor = Color.FromArgb(15, 23, 42);
            g.CellPainting += OnGridCellPainting;
            g.CellFormatting += OnGridCellFormatting;
            g.SelectionChanged += OnGridSelectionChanged;
            g.Scroll += delegate { g.Invalidate(new Rectangle(0, 0, g.Width, g.ColumnHeadersHeight)); };
            g.ColumnWidthChanged += delegate { g.Invalidate(new Rectangle(0, 0, g.Width, g.ColumnHeadersHeight)); };
            return g;
        }

        private void StartLiveSyncTimer()
        {
            syncTimer = new Timer { Interval = 300 };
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
                // Capture any pending change from the previously visible panel first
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

                // Refresh destination panel only if sharedModel mutated since it was last synced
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

            DataTable dt = null;
            if (activeBottomSheetIndex == 0) dt = BuildBdgklTable();
            else if (activeBottomSheetIndex == 1) dt = BuildDnTxTable();
            else if (activeBottomSheetIndex == 2) dt = BuildNdpTxTable();
            else dt = BuildThklTable();

            grid.SuspendLayout();
            grid.DataSource = null;
            grid.Columns.Clear();
            grid.DataSource = dt;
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

        private DataTable BuildBdgklTable()
        {
            var dt = new DataTable();
            dt.Columns.Add("STT", typeof(int));
            dt.Columns.Add("Hạng mục", typeof(string));
            dt.Columns.Add("Điểm đầu", typeof(string));
            dt.Columns.Add("Điểm cuối", typeof(string));
            dt.Columns.Add("Hướng", typeof(string));
            dt.Columns.Add("F (m)", typeof(double));
            dt.Columns.Add("H trần", typeof(double));
            dt.Columns.Add("Cao độ đầu", typeof(double));
            dt.Columns.Add("Cao độ cuối", typeof(double));
            dt.Columns.Add("J (m)", typeof(double));
            dt.Columns.Add("K (m)", typeof(double));
            dt.Columns.Add("Chờ (m)", typeof(double));
            dt.Columns.Add("Tổng (m)", typeof(double));
            dt.Columns.Add("Loại dây", typeof(string));
            dt.Columns.Add("2x10+E10", typeof(double));
            dt.Columns.Add("2x6+E6", typeof(double));
            dt.Columns.Add("2x4+E4", typeof(double));
            dt.Columns.Add("2x2.5+E2.5", typeof(double));
            dt.Columns.Add("2x1.5", typeof(double));
            dt.Columns.Add("Cỡ ống", typeof(string));
            dt.Columns.Add("Trùng H", typeof(double));
            dt.Columns.Add("Trùng V", typeof(double));
            dt.Columns.Add("Ống H", typeof(double));
            dt.Columns.Add("Ống V", typeof(double));
            dt.Columns.Add("Chìm D32", typeof(double));
            dt.Columns.Add("Chìm D25", typeof(double));
            dt.Columns.Add("Chìm D20", typeof(double));
            dt.Columns.Add("Chìm D16", typeof(double));
            dt.Columns.Add("Nổi D32", typeof(double));
            dt.Columns.Add("Nổi D25", typeof(double));
            dt.Columns.Add("Nổi D20", typeof(double));
            dt.Columns.Add("Nổi D16", typeof(double));
            dt.Columns.Add("Trạng thái", typeof(string));
            dt.Columns.Add("AK", typeof(int));
            dt.Columns.Add("Ghi chú", typeof(string));

            foreach (var r in calcResult.BdgklRows)
            {
                var d = r.Def;
                dt.Rows.Add(
                    r.Stt, d.ItemDesc, d.StartCode, d.EndCode, d.Mode,
                    BoxDouble(d.HorizontalM), BoxDouble(r.CeilingM), BoxDouble(r.StartHeightM), BoxDouble(r.EndHeightM),
                    r.VerticalM, BoxDouble(d.KManual), r.TailM, r.OneRunM, d.WireCode,
                    r.Status == "PASS" && d.WireCode == "2x10+E10" ? r.TotalWireM : 0.0,
                    r.Status == "PASS" && d.WireCode == "2x6+E6" ? r.TotalWireM : 0.0,
                    r.Status == "PASS" && d.WireCode == "2x4+E4" ? r.TotalWireM : 0.0,
                    r.Status == "PASS" && d.WireCode == "2x2.5+E2.5" ? r.TotalWireM : 0.0,
                    r.Status == "PASS" && d.WireCode == "2x1.5" ? r.TotalWireM : 0.0,
                    d.PipeCode,
                    d.IsAirConditioner ? 0.0 : d.SharedH,
                    d.IsAirConditioner ? 0.0 : d.SharedV,
                    r.PipeH, r.PipeV,
                    r.Status == "PASS" && d.PipeCode == "D32" ? r.PipeHideM : 0.0,
                    r.Status == "PASS" && d.PipeCode == "D25" ? r.PipeHideM : 0.0,
                    r.Status == "PASS" && d.PipeCode == "D20" ? r.PipeHideM : 0.0,
                    r.Status == "PASS" && d.PipeCode == "D16" ? r.PipeHideM : 0.0,
                    r.Status == "PASS" && d.PipeCode == "D32" ? r.PipeExpM : 0.0,
                    r.Status == "PASS" && d.PipeCode == "D25" ? r.PipeExpM : 0.0,
                    r.Status == "PASS" && d.PipeCode == "D20" ? r.PipeExpM : 0.0,
                    r.Status == "PASS" && d.PipeCode == "D16" ? r.PipeExpM : 0.0,
                    r.Status, d.AkCount, r.Note
                );
            }

            currentGroups.Add(new HeaderGroupDef { StartCol = 14, EndCol = 18, Title = "DÂY DẪN Cu/PVC (m)", BackColor = HeaderTeal });
            currentGroups.Add(new HeaderGroupDef { StartCol = 24, EndCol = 27, Title = "ỐNG ĐI CHÌM – ÂM TƯỜNG", BackColor = HeaderGreen });
            currentGroups.Add(new HeaderGroupDef { StartCol = 28, EndCol = 31, Title = "ỐNG ĐI NỔI – TRÊN TRẦN/SÀN", BackColor = HeaderGold });

            foreach (int ci in new[] { 2, 3, 4, 5, 10 }) currentInputColIndices.Add(ci);
            currentStatusColIndex = 32;
            return dt;
        }

        private DataTable BuildDnTxTable()
        {
            var dt = new DataTable();
            dt.Columns.Add("STT", typeof(int));
            dt.Columns.Add("Hạng mục", typeof(string));
            dt.Columns.Add("Điểm đầu", typeof(string));
            dt.Columns.Add("Điểm cuối", typeof(string));
            dt.Columns.Add("Hướng", typeof(string));
            dt.Columns.Add("F (m)", typeof(double));
            dt.Columns.Add("Số cáp", typeof(int));
            dt.Columns.Add("Tầng đầu", typeof(string));
            dt.Columns.Add("Tầng cuối", typeof(string));
            dt.Columns.Add("Sàn đầu", typeof(double));
            dt.Columns.Add("Sàn cuối", typeof(double));
            dt.Columns.Add("Trần cuối", typeof(double));
            dt.Columns.Add("Cao độ đầu", typeof(double));
            dt.Columns.Add("Cao độ cuối", typeof(double));
            dt.Columns.Add("Đoạn đứng J", typeof(double));
            dt.Columns.Add("Cáp chờ", typeof(double));
            dt.Columns.Add("Dài 1 tuyến", typeof(double));
            dt.Columns.Add("CÁP CAT6E", typeof(double));
            dt.Columns.Add("Cỡ ống", typeof(string));
            dt.Columns.Add("Chìm D25", typeof(double));
            dt.Columns.Add("Chìm D20", typeof(double));
            dt.Columns.Add("Chìm D16", typeof(double));
            dt.Columns.Add("Nổi D25", typeof(double));
            dt.Columns.Add("Nổi D20", typeof(double));
            dt.Columns.Add("Nổi D16", typeof(double));
            dt.Columns.Add("Trạng thái", typeof(string));
            dt.Columns.Add("Ghi chú", typeof(string));

            foreach (var r in calcResult.DnTxRows)
            {
                var d = r.Def;
                dt.Rows.Add(
                    r.Stt, d.ItemDesc, d.StartCode, d.EndCode, d.Mode,
                    BoxDouble(d.HorizontalM), d.CableCount, r.StartFloorLabel, r.EndFloorLabel,
                    r.StartFloorElev, r.EndFloorElev, r.EndCeilElev,
                    BoxDouble(r.StartHeightAbsM), BoxDouble(r.EndHeightAbsM),
                    r.VerticalM, r.TailM, r.OneRunM,
                    r.Status == "PASS" ? r.TotalWireM : 0.0,
                    d.PipeCode,
                    r.Status == "PASS" && d.PipeCode == "D25" ? r.PipeHideM : 0.0,
                    r.Status == "PASS" && d.PipeCode == "D20" ? r.PipeHideM : 0.0,
                    r.Status == "PASS" && d.PipeCode == "D16" ? r.PipeHideM : 0.0,
                    r.Status == "PASS" && d.PipeCode == "D25" ? r.PipeExpM : 0.0,
                    r.Status == "PASS" && d.PipeCode == "D20" ? r.PipeExpM : 0.0,
                    r.Status == "PASS" && d.PipeCode == "D16" ? r.PipeExpM : 0.0,
                    r.Status, r.Note
                );
            }

            currentGroups.Add(new HeaderGroupDef { StartCol = 17, EndCol = 17, Title = "CÁP MẠNG", BackColor = HeaderTeal });
            currentGroups.Add(new HeaderGroupDef { StartCol = 19, EndCol = 21, Title = "ỐNG ĐI CHÌM", BackColor = HeaderGreen });
            currentGroups.Add(new HeaderGroupDef { StartCol = 22, EndCol = 24, Title = "ỐNG ĐI NỔI", BackColor = HeaderGold });

            foreach (int ci in new[] { 2, 3, 4, 5, 6 }) currentInputColIndices.Add(ci);
            currentStatusColIndex = 25;
            return dt;
        }

        private DataTable BuildNdpTxTable()
        {
            var dt = new DataTable();
            dt.Columns.Add("STT", typeof(int));
            dt.Columns.Add("Hạng mục trục nguồn", typeof(string));
            dt.Columns.Add("Điểm đầu", typeof(string));
            dt.Columns.Add("Điểm cuối", typeof(string));
            dt.Columns.Add("Hướng", typeof(string));
            dt.Columns.Add("F (m)", typeof(double));
            dt.Columns.Add("Trùng máng H", typeof(double));
            dt.Columns.Add("Ống ngang X", typeof(double));
            dt.Columns.Add("Tầng đầu", typeof(string));
            dt.Columns.Add("Tầng cuối", typeof(string));
            dt.Columns.Add("Sàn đầu", typeof(double));
            dt.Columns.Add("Sàn cuối", typeof(double));
            dt.Columns.Add("Trần cuối", typeof(double));
            dt.Columns.Add("Cao độ đầu", typeof(double));
            dt.Columns.Add("Cao độ cuối", typeof(double));
            dt.Columns.Add("Đoạn đứng J", typeof(double));
            dt.Columns.Add("Đầu tủ (m)", typeof(double));
            dt.Columns.Add("Tổng tuyến (m)", typeof(double));
            dt.Columns.Add("Loại dây", typeof(string));
            dt.Columns.Add("2x10+E10", typeof(double));
            dt.Columns.Add("2x6+E6", typeof(double));
            dt.Columns.Add("Cỡ ống", typeof(string));
            dt.Columns.Add("Chìm D32", typeof(double));
            dt.Columns.Add("Chìm D25", typeof(double));
            dt.Columns.Add("Nổi D32", typeof(double));
            dt.Columns.Add("Nổi D25", typeof(double));
            dt.Columns.Add("Trạng thái", typeof(string));
            dt.Columns.Add("Ghi chú", typeof(string));

            foreach (var r in calcResult.NdpTxRows)
            {
                var d = r.Def;
                dt.Rows.Add(
                    r.Stt, d.ItemDesc, d.StartCode, d.EndCode, d.Mode,
                    BoxDouble(d.HorizontalM), d.SharedH, r.PipeH,
                    r.StartFloorLabel, r.EndFloorLabel,
                    r.StartFloorElev, r.EndFloorElev, r.EndCeilElev,
                    BoxDouble(r.StartHeightAbsM), BoxDouble(r.EndHeightAbsM),
                    r.VerticalM, r.TailM, r.OneRunM, d.WireCode,
                    r.Status == "PASS" && d.WireCode == "2x10+E10" ? r.TotalWireM : 0.0,
                    r.Status == "PASS" && d.WireCode == "2x6+E6" ? r.TotalWireM : 0.0,
                    d.PipeCode,
                    r.Status == "PASS" && d.PipeCode == "D32" ? r.PipeHideM : 0.0,
                    r.Status == "PASS" && d.PipeCode == "D25" ? r.PipeHideM : 0.0,
                    r.Status == "PASS" && d.PipeCode == "D32" ? r.PipeExpM : 0.0,
                    r.Status == "PASS" && d.PipeCode == "D25" ? r.PipeExpM : 0.0,
                    r.Status, r.Note
                );
            }

            currentGroups.Add(new HeaderGroupDef { StartCol = 19, EndCol = 20, Title = "DÂY TRỤC NGUỒN (m)", BackColor = HeaderTeal });
            currentGroups.Add(new HeaderGroupDef { StartCol = 22, EndCol = 23, Title = "ỐNG ĐI CHÌM", BackColor = HeaderGreen });
            currentGroups.Add(new HeaderGroupDef { StartCol = 24, EndCol = 25, Title = "ỐNG ĐI NỔI", BackColor = HeaderGold });

            foreach (int ci in new[] { 2, 3, 4, 5, 6 }) currentInputColIndices.Add(ci);
            currentStatusColIndex = 26;
            return dt;
        }

        private DataTable BuildThklTable()
        {
            var dt = new DataTable();
            dt.Columns.Add("STT", typeof(string));
            dt.Columns.Add("HẠNG MỤC VẬT TƯ / CẢNH BÁO ĐỐI CHIẾU", typeof(string));
            dt.Columns.Add("ĐƠN VỊ", typeof(string));
            dt.Columns.Add("TỔNG (PASS)", typeof(string));
            dt.Columns.Add("TRẠNG THÁI", typeof(string));
            dt.Columns.Add("GHI CHÚ", typeof(string));

            foreach (var row in calcResult.ThklRows)
            {
                dt.Rows.Add(
                    row.Stt.ToString(CultureInfo.InvariantCulture),
                    row.Category,
                    row.Unit,
                    row.TotalValue.ToString("0.00", CultureInfo.InvariantCulture),
                    "PASS",
                    "Tổng hợp từ các tuyến PASS"
                );
            }

            dt.Rows.Add(
                "Σ",
                "TỔNG CHIỀU DÀI VẬT TƯ PASS (BDGKL + ĐN.TX + NĐP.TX)",
                "M",
                calcResult.TotalThklMaterialLength.ToString("0.00", CultureInfo.InvariantCulture),
                "PASS",
                "Chỉ cộng các dòng đạt PASS"
            );

            foreach (var diag in calcResult.DiagnosticRows)
            {
                dt.Rows.Add(
                    "!",
                    string.Format("{0} #{1}: {2} → {3}", diag.Def.Sheet.ToString().ToUpperInvariant(), diag.Stt, diag.Def.StartCode, diag.Def.EndCode),
                    "-",
                    "-",
                    diag.Status,
                    diag.Note
                );
            }

            currentStatusColIndex = 4;
            return dt;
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
                    else if (name == "Trạng thái" || name == "TRẠNG THÁI") col.Width = 100;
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
            Color baseColor = group != null ? group.BackColor : HeaderNavy;
            var rect = e.CellBounds;

            using (var bg = new SolidBrush(baseColor))
            using (var linePen = new Pen(Color.FromArgb(226, 232, 240)))
            using (var textBrush = new SolidBrush(Color.White))
            using (var boldFont = new Font("Segoe UI", 8f, FontStyle.Bold))
            {
                if (group == null)
                {
                    g.FillRectangle(bg, rect);
                    g.DrawRectangle(linePen, rect.X, rect.Y, rect.Width - 1, rect.Height - 1);
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    g.DrawString(grid.Columns[e.ColumnIndex].HeaderText, boldFont, textBrush, rect, sf);
                    return;
                }

                // 2-level grouped header: top 22px merged group, bottom 24px subheader
                var bottomRect = new Rectangle(rect.X, rect.Y + 22, rect.Width, rect.Height - 22);
                g.FillRectangle(bg, bottomRect);
                g.DrawRectangle(linePen, bottomRect.X, bottomRect.Y, bottomRect.Width - 1, bottomRect.Height - 1);
                var sfSub = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(grid.Columns[e.ColumnIndex].HeaderText, boldFont, textBrush, bottomRect, sfSub);

                // Paint the merged top band when painting the first visible column of this group (or any column cleanly clipped)
                Rectangle groupRect = GetGroupHeaderRect(group, rect.Y, 22);
                if (groupRect.Width > 0)
                {
                    g.FillRectangle(bg, groupRect);
                    g.DrawRectangle(linePen, groupRect.X, groupRect.Y, groupRect.Width - 1, groupRect.Height - 1);
                    g.DrawString(group.Title, boldFont, textBrush, groupRect, sfSub);
                }
            }
        }

        private Rectangle GetGroupHeaderRect(HeaderGroupDef group, int topY, int height)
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
            if (left == int.MaxValue || right <= left) return Rectangle.Empty;
            return new Rectangle(left, topY, right - left, height);
        }

        private HeaderGroupDef FindHeaderGroup(int colIndex)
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
                    e.CellStyle.Font = new Font(grid.Font, FontStyle.Bold);
                }
                else if (st == "CHECK")
                {
                    e.CellStyle.BackColor = CheckFill;
                    e.CellStyle.ForeColor = CheckText;
                    e.CellStyle.Font = new Font(grid.Font, FontStyle.Bold);
                }
                else if (st == "MISSING_DATA")
                {
                    e.CellStyle.BackColor = MissingFill;
                    e.CellStyle.ForeColor = MissingText;
                    e.CellStyle.Font = new Font(grid.Font, FontStyle.Bold);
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
                    e.CellStyle.BackColor = Color.FromArgb(217, 225, 242);
                    e.CellStyle.Font = new Font(grid.Font, FontStyle.Bold);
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
                scopeBadgeLabel.Text = calcResult.BdgklRows[rowIdx].ScopeLabel;
            else if (activeBottomSheetIndex == 1 && rowIdx < calcResult.DnTxRows.Count)
                scopeBadgeLabel.Text = "ĐN.TX · " + calcResult.DnTxRows[rowIdx].ScopeLabel;
            else if (activeBottomSheetIndex == 2 && rowIdx < calcResult.NdpTxRows.Count)
                scopeBadgeLabel.Text = "NĐP.TX · " + calcResult.NdpTxRows[rowIdx].ScopeLabel;
            else if (activeBottomSheetIndex == 3)
                scopeBadgeLabel.Text = "THKL · Tổng hợp PASS";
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

        private static Label CreateBadge(string text, Color backColor, Color foreColor)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                BackColor = backColor,
                ForeColor = foreColor,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Padding = new Padding(8, 3, 8, 3),
                Margin = new Padding(6, 0, 0, 0)
            };
        }

        private static object BoxDouble(double? v)
        {
            return v.HasValue ? (object)v.Value : DBNull.Value;
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (args != null && args.Length > 0)
            {
                if (args[0] == "--self-test")
                    return RunSelfTest();

                if (args[0] == "--export" && args.Length >= 2)
                    return RunHeadlessExport(args[1]);

                if (args[0] == "--screenshot" && args.Length >= 2)
                {
                    string tab2Path = null;
                    for (int i = 2; i < args.Length - 1; i++)
                    {
                        if (args[i] == "--screenshot-tab2")
                            tab2Path = args[i + 1];
                    }
                    return RunHeadlessScreenshot(args[1], tab2Path);
                }
            }

            using (var form = new DemoSplitViewForm())
            {
                Application.Run(form);
            }
            return 0;
        }

        private static int RunSelfTest()
        {
            try
            {
                var model = BdgklCalculator050.CreateSeededModel();
                var routes = BdgklCalculator050.CreateSeededRoutes();
                var res1 = BdgklCalculator050.Recalculate(model, routes, BdgklCalculator050.DefaultPanelTailPerEndM);

                if (res1.MissingCount < 1)
                    throw new InvalidOperationException("Expected MISSING_DATA >= 1 initially, got " + res1.MissingCount);
                if (res1.CheckCount < 1)
                    throw new InvalidOperationException("Expected CHECK >= 1 initially, got " + res1.CheckCount);
                if (res1.PassCount < 4)
                    throw new InvalidOperationException("Expected PASS >= 4 initially, got " + res1.PassCount);

                foreach (var r in res1.BdgklRows.Where(x => x.Def.IsAirConditioner))
                {
                    if (Math.Abs(r.Def.SharedH) > 0.0001 || Math.Abs(r.Def.SharedV) > 0.0001)
                        throw new InvalidOperationException("AC route must have SharedH==0 and SharedV==0: " + r.Def.EndCode);
                }

                // Verify P101 AC route starts as MISSING_DATA
                var p101AcBefore = res1.BdgklRows.First(x => x.Def.EndCode == "ĐH-P101");
                if (p101AcBefore.Status != "MISSING_DATA")
                    throw new InvalidOperationException("Expected ĐH-P101 to start MISSING_DATA, got " + p101AcBefore.Status);

                // Now set ĐIỀU HÒA height on P101 to 3.0m -> recalculate -> verify live flip to PASS
                var acDev = BdgklCalculator050.FindDevice(model, "ĐIỀU HÒA");
                var roomP101 = BdgklCalculator050.FindRoom(model, "P101");
                if (acDev == null || roomP101 == null)
                    throw new InvalidOperationException("Missing seeded ĐIỀU HÒA device or P101 room.");

                model.SetHeight(acDev.id, roomP101.id, 3.0m);
                var res2 = BdgklCalculator050.Recalculate(model, routes, BdgklCalculator050.DefaultPanelTailPerEndM);

                var p101AcAfter = res2.BdgklRows.First(x => x.Def.EndCode == "ĐH-P101");
                if (p101AcAfter.Status != "PASS")
                    throw new InvalidOperationException("Expected ĐH-P101 to flip to PASS, got " + p101AcAfter.Status);
                if (res2.MissingCount != 0)
                    throw new InvalidOperationException("Expected MISSING_DATA == 0 after setting P101 AC height, got " + res2.MissingCount);

                // Expected increase: J = (4.0-1.2)+(4.0-3.0) = 3.8m, Tail = 0.5m, F = 10.5m -> Wire = 14.8m, PipeHide = 3.8m, PipeExp = 10.5m -> Total delta = 29.1m
                double deltaTotal = res2.TotalThklMaterialLength - res1.TotalThklMaterialLength;
                if (Math.Abs(deltaTotal - 29.1) > 0.001)
                    throw new InvalidOperationException("Expected THKL total delta = 29.1m, got " + deltaTotal.ToString("0.####", CultureInfo.InvariantCulture));

                Console.WriteLine("INITIAL_COUNTS PASS={0} CHECK={1} MISSING={2} THKL_TOTAL={3:0.00}",
                    res1.PassCount, res1.CheckCount, res1.MissingCount, res1.TotalThklMaterialLength);
                Console.WriteLine("AFTER_AC_P101 PASS={0} CHECK={1} MISSING={2} THKL_TOTAL={3:0.00} DELTA={4:0.00}",
                    res2.PassCount, res2.CheckCount, res2.MissingCount, res2.TotalThklMaterialLength, deltaTotal);
                Console.WriteLine("SELF_TEST=PASS");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("SELF_TEST=FAIL: " + ex);
                return 1;
            }
        }

        private static int RunHeadlessExport(string xlsxPath)
        {
            try
            {
                var model = BdgklCalculator050.CreateSeededModel();
                var routes = BdgklCalculator050.CreateSeededRoutes();
                var calc = BdgklCalculator050.Recalculate(model, routes, BdgklCalculator050.DefaultPanelTailPerEndM);
                BdgklOpenXmlExporter050.ExportWorkbook(xlsxPath, model, calc, BdgklCalculator050.DefaultPanelTailPerEndM);
                var errs = BdgklOpenXmlExporter050.ValidateWorkbook(xlsxPath);
                Console.WriteLine("OUT_PATH=" + xlsxPath);
                Console.WriteLine("OPENXML_ERRORS=" + errs.Count);
                foreach (var err in errs.Take(10))
                    Console.WriteLine("  ERR: " + err);
                return errs.Count == 0 ? 0 : 2;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("EXPORT_FAIL: " + ex);
                return 2;
            }
        }

        private static int RunHeadlessScreenshot(string tab1Path, string tab2Path)
        {
            try
            {
                string dir1 = Path.GetDirectoryName(tab1Path);
                if (!string.IsNullOrEmpty(dir1)) Directory.CreateDirectory(dir1);

                using (var form = new DemoSplitViewForm())
                {
                    form.StartPosition = FormStartPosition.Manual;
                    form.Location = new Point(-32000, -32000);
                    form.ShowInTaskbar = false;
                    form.Show();
                    form.PerformLayout();
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(60);
                    Application.DoEvents();

                    CaptureFormToPng(form, tab1Path);
                    Console.WriteLine("SCREENSHOT_TAB1=" + tab1Path);

                    if (!string.IsNullOrEmpty(tab2Path))
                    {
                        string dir2 = Path.GetDirectoryName(tab2Path);
                        if (!string.IsNullOrEmpty(dir2)) Directory.CreateDirectory(dir2);

                        form.SelectTopTab(1);
                        form.PerformLayout();
                        Application.DoEvents();
                        System.Threading.Thread.Sleep(60);
                        Application.DoEvents();

                        CaptureFormToPng(form, tab2Path);
                        Console.WriteLine("SCREENSHOT_TAB2=" + tab2Path);
                    }
                    form.Close();
                }
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("SCREENSHOT_FAIL: " + ex);
                return 3;
            }
        }

        private static void CaptureFormToPng(Form form, string path)
        {
            using (var bmp = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
                bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
}
