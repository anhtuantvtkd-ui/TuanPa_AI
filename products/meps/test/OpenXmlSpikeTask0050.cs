// TASK-0050 OpenXML Spike (.NET 4.x, no Excel COM, no _xlfn.UNIQUE/FILTER).
// Matches 01. THKL CAP DIEN_A1 .xlsx structure (DM.DIEM, BDGKL, ĐN.TX, THKL)
// and Issue #38 agreed test cases (R16, R24, R26 CHECK, DN.TX R114 + inter-floor, MISSING_DATA+K).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;

namespace OpenXmlSpikeTask0050
{
    public sealed class RouteCase
    {
        public string Sheet;          // "BDGKL" or "DN.TX"
        public int SampleRow;         // Excel row index
        public string ItemDesc;
        public string StartCode;
        public string EndCode;
        public string Mode;           // TRẦN | SÀN | TƯỜNG
        public double? HorizontalM;   // F
        public double? CeilingM;      // G (BDGKL) or floor->ceil
        public double? StartHeightM;  // H (BDGKL) or M (DN.TX)
        public double? EndHeightM;    // I (BDGKL) or N (DN.TX)
        public string StartFloor;     // DN.TX H
        public string EndFloor;       // DN.TX I
        public double StartFloorElev; // DN.TX J
        public double EndFloorElev;   // DN.TX K
        public double EndCeilElev;    // DN.TX L
        public double? KManual;       // K
        public string KFormula;       // e.g. "0.2*6"
        public int TailCount;         // L (BDGKL) or P (DN.TX)
        public string WireCode;       // O
        public string PipeCode;       // U / T
        public int AkCount;           // AK
        public int CableCount;        // DN.TX G
        public double SharedH;        // V / U
        public double SharedV;        // W / V
        public string Status;         // PASS | CHECK | MISSING_DATA
        public string Note;
    }

    internal static class Program
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string Num(double v) { return v.ToString("0.########", Inv); }

        static int Main(string[] args)
        {
            string outPath = args.Length > 0
                ? args[0]
                : Path.Combine(Path.GetTempPath(), "TASK0050_OpenXmlSpike.xlsx");

            var dir = Path.GetDirectoryName(outPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (File.Exists(outPath)) File.Delete(outPath);

            var cases = BuildCases();
            ExportWorkbook(outPath, cases);

            using (var doc = SpreadsheetDocument.Open(outPath, false))
            {
                var validator = new OpenXmlValidator(FileFormatVersions.Office2016);
                var errs = validator.Validate(doc).ToList();
                Console.WriteLine("OUT_PATH=" + outPath);
                Console.WriteLine("OPENXML_ERRORS=" + errs.Count);
                foreach (var e in errs.Take(10))
                    Console.WriteLine("  ERR: " + e.Path.XPath + " | " + e.Description);
                if (errs.Count > 0) return 2;
            }
            Console.WriteLine("SPIKE_STATUS=PASS");
            return 0;
        }

        static List<RouteCase> BuildCases()
        {
            return new List<RouteCase>
            {
                // BDGKL R16: CT -> ĐÈN1, TRẦN, AK=1, K=""
                new RouteCase {
                    Sheet = "BDGKL", SampleRow = 16, ItemDesc = "Lộ 1 - Chiếu sáng",
                    StartCode = "CT", EndCode = "ĐÈN1", Mode = "TRẦN",
                    HorizontalM = 5.0, CeilingM = 4.0, StartHeightM = 1.2, EndHeightM = 4.0,
                    KManual = null, TailCount = 4, WireCode = "2x1.5", PipeCode = "D16",
                    AkCount = 1, CableCount = 1, Status = "PASS"
                },
                // BDGKL R24: OCTH1 -> OCTH1-8, SÀN, AK=8, K=0.2*6=1.2
                new RouteCase {
                    Sheet = "BDGKL", SampleRow = 24, ItemDesc = "Lộ 2 - Ổ cắm",
                    StartCode = "OCTH1", EndCode = "OCTH1-8", Mode = "SÀN",
                    HorizontalM = 20.5, CeilingM = 4.0, StartHeightM = 0.4, EndHeightM = 0.4,
                    KManual = 1.2, KFormula = "0.2*6", TailCount = 14, WireCode = "2x4+E4", PipeCode = "D25",
                    AkCount = 8, CableCount = 1, Status = "PASS"
                },
                // BDGKL R26: TĐP -> ĐH1, TRẦN, AK=1, K=0.6 (mơ hồ -> CHECK, loại khỏi THKL)
                new RouteCase {
                    Sheet = "BDGKL", SampleRow = 26, ItemDesc = "Lộ 3 - Chờ điều hòa",
                    StartCode = "TĐP", EndCode = "ĐH1", Mode = "TRẦN",
                    HorizontalM = 7.0, CeilingM = 4.0, StartHeightM = 1.2, EndHeightM = 3.0,
                    KManual = 0.6, TailCount = 2, WireCode = "2x2.5+E2.5", PipeCode = "D20",
                    AkCount = 1, CableCount = 1, Status = "CHECK",
                    Note = "K=0.6 m không ghi chú; G-I=1.0 m -> giữ đối chiếu, loại khỏi THKL"
                },
                // Ca thiếu dữ liệu bắt buộc + K mơ hồ -> ưu tiên MISSING_DATA, giữ cảnh báo K
                new RouteCase {
                    Sheet = "BDGKL", SampleRow = 27, ItemDesc = "Lộ 3 - Chờ điều hòa (thiếu trần)",
                    StartCode = "TĐP", EndCode = "ĐH2", Mode = "TRẦN",
                    HorizontalM = 10.5, CeilingM = null, StartHeightM = 1.2, EndHeightM = 3.0,
                    KManual = 0.6, TailCount = 2, WireCode = "2x2.5+E2.5", PipeCode = "D20",
                    AkCount = 1, CableCount = 1, Status = "MISSING_DATA",
                    Note = "Thiếu H sàn->trần; đồng thời có K=0.6 m chưa rõ nghĩa"
                },
                // ĐN.TX R114 (T1 -> T2, cao độ tuyệt đối 1.2 -> 4.8) + giả lập hình học ngang 12m
                new RouteCase {
                    Sheet = "DN.TX", SampleRow = 15, ItemDesc = "Liên tầng T1->T2 (mẫu R114)",
                    StartCode = "TĐN", EndCode = "IN-T2", Mode = "TRẦN",
                    HorizontalM = 12.0, CeilingM = 3.6,
                    StartFloor = "T1", EndFloor = "T2",
                    StartFloorElev = 0.0, EndFloorElev = 3.6, EndCeilElev = 7.2,
                    StartHeightM = 1.2, EndHeightM = 4.8,
                    KManual = null, TailCount = 2, WireCode = "CAT6E", PipeCode = "D16",
                    AkCount = 1, CableCount = 1, Status = "PASS"
                }
            };
        }

        static void ExportWorkbook(string path, List<RouteCase> cases)
        {
            using (var doc = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook))
            {
                var wbPart = doc.AddWorkbookPart();
                wbPart.Workbook = new Workbook();

                var styles = wbPart.AddNewPart<WorkbookStylesPart>();
                styles.Stylesheet = BuildStylesheet();
                styles.Stylesheet.Save();

                var sheets = wbPart.Workbook.AppendChild(new Sheets());
                uint sid = 1;

                AddDmDiem(wbPart, sheets, ref sid);
                AddBdgkl(wbPart, sheets, ref sid, cases.Where(c => c.Sheet == "BDGKL").ToList());
                AddDnTx(wbPart, sheets, ref sid, cases.Where(c => c.Sheet == "DN.TX").ToList());
                AddThkl(wbPart, sheets, ref sid, cases);

                wbPart.Workbook.CalculationProperties = new CalculationProperties
                {
                    CalculationId = 191029U,
                    FullCalculationOnLoad = true
                };
                wbPart.Workbook.Save();
            }
        }

        // Style indices:
        // 0  = Normal 9.5pt, 1 = Title bold 12pt, 2 = Header Navy 9pt, 3 = Section bold + soft blue fill,
        // 4  = Data text 9.5pt + border, 5 = Data center 9.5pt + border, 6 = Data formula num 0.00 + border,
        // 7  = Data int 0 + border, 8 = Warn (CHECK/MISSING_DATA) amber + border,
        // 9  = Header Wire Teal 9pt, 10 = Header Pipe Hidden Green 9pt, 11 = Header Pipe Exposed Gold 9pt,
        // 12 = Input blue center 9.5pt + border, 13 = Input blue num 0.00 + border, 14 = Status PASS green + border
        static Stylesheet BuildStylesheet()
        {
            var numFmts = new NumberingFormats(
                new NumberingFormat { NumberFormatId = 164U, FormatCode = "0.00" }
            );
            var fonts = new Fonts(
                new Font(new FontSize { Val = 9.5 }, new FontName { Val = "Times New Roman" }),
                new Font(new Bold(), new FontSize { Val = 12 }, new Color { Rgb = "FF1F4E78" }, new FontName { Val = "Times New Roman" }),
                new Font(new Bold(), new FontSize { Val = 9 }, new Color { Rgb = "FFFFFFFF" }, new FontName { Val = "Times New Roman" }),
                new Font(new Bold(), new FontSize { Val = 9.5 }, new Color { Rgb = "FF1F4E78" }, new FontName { Val = "Times New Roman" }),
                new Font(new Bold(), new FontSize { Val = 9 }, new Color { Rgb = "FF9C0006" }, new FontName { Val = "Times New Roman" }),
                new Font(new FontSize { Val = 9.5 }, new Color { Rgb = "FF0055AA" }, new FontName { Val = "Times New Roman" }),
                new Font(new Bold(), new FontSize { Val = 9 }, new Color { Rgb = "FF276221" }, new FontName { Val = "Times New Roman" })
            );
            var fills = new Fills(
                new Fill(new PatternFill { PatternType = PatternValues.None }),
                new Fill(new PatternFill { PatternType = PatternValues.Gray125 }),
                new Fill(new PatternFill(new ForegroundColor { Rgb = "FF1F4E78" }) { PatternType = PatternValues.Solid }),
                new Fill(new PatternFill(new ForegroundColor { Rgb = "FFD9E1F2" }) { PatternType = PatternValues.Solid }),
                new Fill(new PatternFill(new ForegroundColor { Rgb = "FFFFF2CC" }) { PatternType = PatternValues.Solid }),
                new Fill(new PatternFill(new ForegroundColor { Rgb = "FF186677" }) { PatternType = PatternValues.Solid }),
                new Fill(new PatternFill(new ForegroundColor { Rgb = "FF2E6B4E" }) { PatternType = PatternValues.Solid }),
                new Fill(new PatternFill(new ForegroundColor { Rgb = "FF8C6200" }) { PatternType = PatternValues.Solid }),
                new Fill(new PatternFill(new ForegroundColor { Rgb = "FFE2EFDA" }) { PatternType = PatternValues.Solid })
            );
            var thinSide = new BorderStyleValues?(BorderStyleValues.Thin);
            var thinColor = new Color { Rgb = "FFBFBFBF" };
            var borders = new Borders(
                new Border(new LeftBorder(), new RightBorder(), new TopBorder(), new BottomBorder(), new DiagonalBorder()),
                new Border(
                    new LeftBorder(thinColor.CloneNode(true)) { Style = thinSide },
                    new RightBorder(thinColor.CloneNode(true)) { Style = thinSide },
                    new TopBorder(thinColor.CloneNode(true)) { Style = thinSide },
                    new BottomBorder(thinColor.CloneNode(true)) { Style = thinSide },
                    new DiagonalBorder()
                )
            );
            var cellStyleXfs = new CellStyleFormats(
                new CellFormat { NumberFormatId = 0U, FontId = 0U, FillId = 0U, BorderId = 0U }
            );
            var cellXfs = new CellFormats(
                new CellFormat { NumberFormatId = 0U, FontId = 0U, FillId = 0U, BorderId = 0U, FormatId = 0U },
                new CellFormat { NumberFormatId = 0U, FontId = 1U, FillId = 0U, BorderId = 0U, FormatId = 0U, ApplyFont = true },
                new CellFormat { NumberFormatId = 0U, FontId = 2U, FillId = 2U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyFill = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Alignment { Horizontal = HorizontalAlignmentValues.Center, Vertical = VerticalAlignmentValues.Center, WrapText = true } },
                new CellFormat { NumberFormatId = 0U, FontId = 3U, FillId = 3U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyFill = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Alignment { Horizontal = HorizontalAlignmentValues.Left, Vertical = VerticalAlignmentValues.Center, WrapText = true } },
                new CellFormat { NumberFormatId = 0U, FontId = 0U, FillId = 0U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Alignment { Horizontal = HorizontalAlignmentValues.Left, Vertical = VerticalAlignmentValues.Center, WrapText = true } },
                new CellFormat { NumberFormatId = 0U, FontId = 0U, FillId = 0U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Alignment { Horizontal = HorizontalAlignmentValues.Center, Vertical = VerticalAlignmentValues.Center } },
                new CellFormat { NumberFormatId = 164U, FontId = 0U, FillId = 0U, BorderId = 1U, FormatId = 0U, ApplyNumberFormat = true, ApplyFont = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Alignment { Horizontal = HorizontalAlignmentValues.Right, Vertical = VerticalAlignmentValues.Center } },
                new CellFormat { NumberFormatId = 1U, FontId = 0U, FillId = 0U, BorderId = 1U, FormatId = 0U, ApplyNumberFormat = true, ApplyFont = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Alignment { Horizontal = HorizontalAlignmentValues.Center, Vertical = VerticalAlignmentValues.Center } },
                new CellFormat { NumberFormatId = 0U, FontId = 4U, FillId = 4U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyFill = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Alignment { Horizontal = HorizontalAlignmentValues.Center, Vertical = VerticalAlignmentValues.Center } },
                new CellFormat { NumberFormatId = 0U, FontId = 2U, FillId = 5U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyFill = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Alignment { Horizontal = HorizontalAlignmentValues.Center, Vertical = VerticalAlignmentValues.Center, WrapText = true } },
                new CellFormat { NumberFormatId = 0U, FontId = 2U, FillId = 6U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyFill = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Alignment { Horizontal = HorizontalAlignmentValues.Center, Vertical = VerticalAlignmentValues.Center, WrapText = true } },
                new CellFormat { NumberFormatId = 0U, FontId = 2U, FillId = 7U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyFill = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Alignment { Horizontal = HorizontalAlignmentValues.Center, Vertical = VerticalAlignmentValues.Center, WrapText = true } },
                new CellFormat { NumberFormatId = 0U, FontId = 5U, FillId = 0U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Alignment { Horizontal = HorizontalAlignmentValues.Center, Vertical = VerticalAlignmentValues.Center } },
                new CellFormat { NumberFormatId = 164U, FontId = 5U, FillId = 0U, BorderId = 1U, FormatId = 0U, ApplyNumberFormat = true, ApplyFont = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Alignment { Horizontal = HorizontalAlignmentValues.Right, Vertical = VerticalAlignmentValues.Center } },
                new CellFormat { NumberFormatId = 0U, FontId = 6U, FillId = 8U, BorderId = 1U, FormatId = 0U, ApplyFont = true, ApplyFill = true, ApplyBorder = true, ApplyAlignment = true,
                    Alignment = new Alignment { Horizontal = HorizontalAlignmentValues.Center, Vertical = VerticalAlignmentValues.Center } }
            );
            var cellStyles = new CellStyles(
                new CellStyle { Name = "Normal", FormatId = 0U, BuiltinId = 0U }
            );
            return new Stylesheet(numFmts, fonts, fills, borders, cellStyleXfs, cellXfs, cellStyles);
        }

        static WorksheetPart CreateSheet(WorkbookPart wbPart, Sheets sheets, ref uint sid, string name, double[] colWidths, out SheetData data, out MergeCells merges)
        {
            var part = wbPart.AddNewPart<WorksheetPart>();
            var ws = new Worksheet();
            if (colWidths != null && colWidths.Length > 0)
            {
                var cols = new Columns();
                for (int i = 0; i < colWidths.Length; i++)
                {
                    if (colWidths[i] <= 0) continue;
                    cols.Append(new Column { Min = (uint)(i + 1), Max = (uint)(i + 1), Width = colWidths[i], CustomWidth = true });
                }
                ws.Append(cols);
            }
            data = new SheetData();
            ws.Append(data);
            merges = new MergeCells();
            ws.Append(merges);
            part.Worksheet = ws;
            sheets.Append(new Sheet { Id = wbPart.GetIdOfPart(part), SheetId = sid++, Name = name });
            return part;
        }

        static void AddMerge(MergeCells merges, string range)
        {
            merges.Append(new MergeCell { Reference = range });
        }

        static void FinalizeMerges(WorksheetPart part, MergeCells merges)
        {
            if (merges.Count() == 0) merges.Remove();
            else merges.Count = (uint)merges.Count();
            part.Worksheet.Save();
        }

        static Row EnsureRow(SheetData data, uint rowIndex, double? height = null)
        {
            var r = new Row { RowIndex = rowIndex };
            if (height.HasValue) { r.Height = height.Value; r.CustomHeight = true; }
            data.Append(r);
            return r;
        }

        static void SetText(Row row, string col, string val, uint style = 4)
        {
            row.Append(new Cell
            {
                CellReference = col + row.RowIndex.Value,
                DataType = CellValues.InlineString,
                StyleIndex = style,
                InlineString = new InlineString(new Text(val ?? ""))
            });
        }

        static void SetNum(Row row, string col, double val, uint style = 6)
        {
            row.Append(new Cell
            {
                CellReference = col + row.RowIndex.Value,
                DataType = CellValues.Number,
                StyleIndex = style,
                CellValue = new CellValue(Num(val))
            });
        }

        static void SetFormulaNum(Row row, string col, string formula, double cached, uint style = 6)
        {
            row.Append(new Cell
            {
                CellReference = col + row.RowIndex.Value,
                StyleIndex = style,
                CellFormula = new CellFormula(formula),
                CellValue = new CellValue(Num(cached))
            });
        }

        static void SetFormulaText(Row row, string col, string formula, string cached, uint style = 5)
        {
            row.Append(new Cell
            {
                CellReference = col + row.RowIndex.Value,
                DataType = CellValues.String,
                StyleIndex = style,
                CellFormula = new CellFormula(formula),
                CellValue = new CellValue(cached ?? "")
            });
        }

        static void AddDmDiem(WorkbookPart wbPart, Sheets sheets, ref uint sid)
        {
            SheetData d; MergeCells merges;
            double[] widths = { 11.4, 30.0, 15.3, 15.0, 15.0, 12.0, 10.0, 10.0, 4.0, 8.6, 11.4, 15.0, 15.0 };
            var part = CreateSheet(wbPart, sheets, ref sid, "DM.DIEM", widths, out d, out merges);

            var r1 = EnsureRow(d, 1, 24); SetText(r1, "A", "DANH MỤC MÃ ĐIỂM ĐẤU NỐI VÀ CAO ĐỘ TẦNG (THAM CHIẾU TỪ DWG)", 1);
            AddMerge(merges, "A1:M1");
            var r5 = EnsureRow(d, 5, 26);
            SetText(r5, "A", "Mã loại", 2); SetText(r5, "B", "Tên thiết bị", 2);
            SetText(r5, "C", "Cách lấy cao độ", 2); SetText(r5, "D", "Cao độ cố định (m)", 2);
            SetText(r5, "E", "Hạ dưới trần (m)", 2);
            SetText(r5, "J", "Tầng", 2); SetText(r5, "K", "Sử dụng", 2);
            SetText(r5, "L", "H sàn → trần (m)", 2); SetText(r5, "M", "Cao độ sàn HT (m)", 2);

            var points = new[] {
                System.Tuple.Create("TĐT", "Tủ điện tầng", "CỐ ĐỊNH", 1.2, (double?)null),
                System.Tuple.Create("TĐP", "Hộp điện phòng", "CỐ ĐỊNH", 1.2, (double?)null),
                System.Tuple.Create("TĐN", "Tủ kỹ thuật điện nhẹ", "CỐ ĐỊNH", 1.2, (double?)null),
                System.Tuple.Create("CT", "Công tắc", "CỐ ĐỊNH", 1.2, (double?)null),
                System.Tuple.Create("OCTH", "Ổ cắm thấp", "CỐ ĐỊNH", 0.4, (double?)null),
                System.Tuple.Create("ĐÈN", "Đèn gắn trần", "THEO TRẦN", 0.0, (double?)0.0),
                System.Tuple.Create("ĐH", "Đầu chờ điều hòa", "CỐ ĐỊNH", 3.0, (double?)0.5)
            };
            var floors = new[] {
                System.Tuple.Create("T1", "CÓ", 4.0, 0.0),
                System.Tuple.Create("T2", "CÓ", 3.6, 3.6),
                System.Tuple.Create("T3", "CÓ", 3.6, 7.2)
            };
            for (int i = 0; i < points.Length; i++)
            {
                var r = EnsureRow(d, (uint)(6 + i), 20);
                SetText(r, "A", points[i].Item1, 5); SetText(r, "B", points[i].Item2, 4); SetText(r, "C", points[i].Item3, 5);
                if (points[i].Item3 == "CỐ ĐỊNH") SetNum(r, "D", points[i].Item4); else SetText(r, "D", "", 4);
                if (points[i].Item5.HasValue) SetNum(r, "E", points[i].Item5.Value); else SetText(r, "E", "", 4);
                if (i < floors.Length)
                {
                    SetText(r, "J", floors[i].Item1, 5); SetText(r, "K", floors[i].Item2, 5);
                    SetNum(r, "L", floors[i].Item3); SetNum(r, "M", floors[i].Item4);
                }
            }
            FinalizeMerges(part, merges);
        }

        static void AddBdgkl(WorkbookPart wbPart, Sheets sheets, ref uint sid, List<RouteCase> rows)
        {
            SheetData d; MergeCells merges;
            double[] widths = {
                7.6, 34.0, 9.5, 10.5, 10.4, 10.5, 10.5, 10.5, 10.5, 11.1, 9.5, 8.6, 9.5, 11.5, 12.0,
                11.1, 11.1, 11.1, 12.4, 11.1, 9.7, 10.6, 9.9, 10.4, 11.1,
                9.9, 9.9, 9.9, 9.9, 9.9, 9.9, 9.9, 9.9, 16.1, 11.0, 34.0, 11.4
            };
            var part = CreateSheet(wbPart, sheets, ref sid, "BDGKL", widths, out d, out merges);

            var r1 = EnsureRow(d, 1, 24); SetText(r1, "A", "BẢNG DIỄN GIẢI KHỐI LƯỢNG DÂY DẪN VÀ ỐNG LUỒN (MẪU A1 - OPENXML)", 1);
            AddMerge(merges, "A1:AH1");
            var r4 = EnsureRow(d, 4, 20);
            SetText(r4, "B", "H sàn → trần Tầng 1 (m)", 3); SetFormulaNum(r4, "C", "'DM.DIEM'!L6", 4.0);
            var r5 = EnsureRow(d, 5, 20);
            SetText(r5, "B", "H sàn → trần Tầng 2 (m)", 3); SetFormulaNum(r5, "C", "'DM.DIEM'!L7", 3.6);
            var r7 = EnsureRow(d, 7, 20); SetText(r7, "B", "Chiều dài 1 đầu dây chờ (m)", 3); SetNum(r7, "C", 0.25);
            var r8 = EnsureRow(d, 8, 20); SetText(r8, "B", "Hệ số uốn cong", 3); SetNum(r8, "C", 1.01);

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
            string[] c10 = {
                "A","B","C","D","E","F","G","H","I","J","K","L","M","N","O",
                "P","Q","R","S","T","U","V","W","X","Y","Z","AA","AB","AC","AD","AE","AF","AG",
                "AH","AI","AJ","AK"
            };
            for (int i = 0; i < h10.Length; i++)
            {
                uint hs = (i >= 15 && i <= 19) ? 9U : (i >= 25 && i <= 28) ? 10U : (i >= 29 && i <= 32) ? 11U : 2U;
                SetText(r10, c10[i], h10[i], hs);
            }

            var r11 = EnsureRow(d, 11, 20);
            var sub11 = new Dictionary<string, string> {
                {"P","2x10+E10"},{"Q","2x6+E6"},{"R","2x4+E4"},{"S","2x2.5+E2.5"},{"T","2x1.5"},
                {"Z","D32"},{"AA","D25"},{"AB","D20"},{"AC","D16"},
                {"AD","D32"},{"AE","D25"},{"AF","D20"},{"AG","D16"}
            };
            for (int i = 0; i < c10.Length; i++)
            {
                uint hs = (i >= 15 && i <= 19) ? 9U : (i >= 25 && i <= 28) ? 10U : (i >= 29 && i <= 32) ? 11U : 2U;
                string txt = sub11.ContainsKey(c10[i]) ? sub11[c10[i]] : "";
                SetText(r11, c10[i], txt, hs);
            }

            foreach (var m in new[] { "A10:A11","B10:B11","C10:C11","D10:D11","E10:E11","F10:F11","G10:G11","H10:H11","I10:I11","J10:J11","K10:K11","L10:L11","M10:M11","N10:N11","O10:O11","P10:T10","U10:U11","V10:V11","W10:W11","X10:X11","Y10:Y11","Z10:AC10","AD10:AG10","AH10:AH11","AI10:AI11","AJ10:AJ11","AK10:AK11" })
                AddMerge(merges, m);

            for (int idx = 0; idx < rows.Count; idx++)
            {
                var c = rows[idx];
                uint n = (uint)(15 + idx);
                var r = EnsureRow(d, n, 19);
                SetNum(r, "A", idx + 1, 7);
                SetText(r, "B", c.ItemDesc, 4);
                SetText(r, "C", c.StartCode, 12);
                SetText(r, "D", c.EndCode, 12);
                SetText(r, "E", c.Mode, 12);
                if (c.HorizontalM.HasValue) SetNum(r, "F", c.HorizontalM.Value, 13); else SetText(r, "F", "", 4);
                if (c.CeilingM.HasValue) SetNum(r, "G", c.CeilingM.Value); else SetText(r, "G", "", 4);
                if (c.StartHeightM.HasValue) SetNum(r, "H", c.StartHeightM.Value); else SetText(r, "H", "", 4);
                if (c.EndHeightM.HasValue) SetNum(r, "I", c.EndHeightM.Value); else SetText(r, "I", "", 4);

                // Compute Excel-sample J and C# geometric J
                bool hasDims = c.HorizontalM.HasValue && c.StartHeightM.HasValue && c.EndHeightM.HasValue && (c.Mode != "TRẦN" || c.CeilingM.HasValue);
                double jExcel = 0.0;
                double jCs = 0.0;
                if (hasDims)
                {
                    double g = c.CeilingM ?? 0.0, h = c.StartHeightM.Value, eEnd = c.EndHeightM.Value;
                    if (c.Mode == "TRẦN")
                    {
                        jExcel = (g - h) + (c.AkCount > 1 ? (c.AkCount - 1) * 2.0 * (g - eEnd) : 0.0) + (c.KManual ?? 0.0);
                        jCs = (g - h) + (g - eEnd) + (c.AkCount > 1 ? (c.AkCount - 1) * 2.0 * (g - eEnd) : 0.0);
                    }
                    else if (c.Mode == "SÀN")
                    {
                        jExcel = (h + eEnd) + (c.AkCount > 1 ? (c.AkCount - 1) * 2.0 * eEnd : 0.0) + (c.KManual ?? 0.0);
                        jCs = jExcel; // R24 regression: K24 = 0.2*6 explicit
                    }
                    else
                    {
                        jExcel = Math.Abs(h - eEnd) + (c.KManual ?? 0.0);
                        jCs = Math.Abs(h - eEnd);
                    }
                }

                string jFormula = string.Format(
                    "IF(OR(F{0}=\"\",NOT(ISNUMBER(H{0})),NOT(ISNUMBER(I{0})),AND(E{0}=\"TRẦN\",NOT(ISNUMBER(G{0})))),0," +
                    "IF(E{0}=\"TRẦN\",G{0}-H{0},IF(E{0}=\"SÀN\",H{0}+I{0},IF(E{0}=\"TƯỜNG\",ABS(H{0}-I{0}),0)))+" +
                    "IF(N(AK{0})>1,(AK{0}-1)*IF(E{0}=\"SÀN\",2*I{0},IF(E{0}=\"TRẦN\",2*(G{0}-I{0}),0)),0)+IF(K{0}=\"\",0,K{0}))", n);
                SetFormulaNum(r, "J", jFormula, jExcel);

                if (!string.IsNullOrEmpty(c.KFormula)) SetFormulaNum(r, "K", c.KFormula, c.KManual ?? 0.0);
                else if (c.KManual.HasValue) SetNum(r, "K", c.KManual.Value);
                else SetText(r, "K", "", 4);

                SetNum(r, "L", c.TailCount, 7);
                double tails = c.HorizontalM.HasValue ? c.TailCount * 0.25 : 0.0;
                SetFormulaNum(r, "M", string.Format("IF(F{0}=\"\",0,L{0}*$C$7)", n), tails);

                double totalN = c.HorizontalM.HasValue ? c.HorizontalM.Value + jExcel + tails : 0.0;
                SetFormulaNum(r, "N", string.Format("IF(F{0}=\"\",0,F{0}+J{0}+M{0})", n), totalN);
                SetText(r, "O", c.WireCode);

                string[] wireCols = { "P", "Q", "R", "S", "T" };
                string[] wireNames = { "2x10+E10", "2x6+E6", "2x4+E4", "2x2.5+E2.5", "2x1.5" };
                for (int w = 0; w < wireCols.Length; w++)
                {
                    double wVal = (c.Status == "PASS" && c.WireCode == wireNames[w]) ? totalN : 0.0;
                    SetFormulaNum(r, wireCols[w], string.Format("IF(AND($AH{0}=\"PASS\",$O{0}={1}$11),$N{0},0)", n, wireCols[w]), wVal);
                }

                SetText(r, "U", c.PipeCode, 5);
                SetNum(r, "V", c.SharedH);
                SetNum(r, "W", c.SharedV);

                double pipeH = c.HorizontalM.HasValue ? c.HorizontalM.Value - c.SharedH : 0.0;
                double pipeV = hasDims ? jExcel - c.SharedV : 0.0;
                SetFormulaNum(r, "X", string.Format("IF(F{0}=\"\",0,F{0}-V{0})", n), pipeH);
                SetFormulaNum(r, "Y", string.Format("IF(OR(F{0}=\"\",AND(E{0}=\"TRẦN\",NOT(ISNUMBER(G{0})))),0,J{0}-W{0})", n), pipeV);

                string[] hideCols = { "Z", "AA", "AB", "AC" };
                string[] expCols = { "AD", "AE", "AF", "AG" };
                string[] pipeNames = { "D32", "D25", "D20", "D16" };
                for (int p = 0; p < 4; p++)
                {
                    double hv = (c.Status == "PASS" && c.PipeCode == pipeNames[p]) ? (pipeV + (c.Mode == "TƯỜNG" ? pipeH : 0.0)) : 0.0;
                    SetFormulaNum(r, hideCols[p], string.Format("IF(AND($AH{0}=\"PASS\",$U{0}={1}$11),$Y{0}+IF($E{0}=\"TƯỜNG\",$X{0},0),0)", n, hideCols[p]), hv);
                }
                for (int p = 0; p < 4; p++)
                {
                    double ev = (c.Status == "PASS" && c.PipeCode == pipeNames[p] && c.Mode != "TƯỜNG") ? pipeH : 0.0;
                    SetFormulaNum(r, expCols[p], string.Format("IF(AND($AH{0}=\"PASS\",$U{0}={1}$11,$E{0}<>\"TƯỜNG\"),$X{0},0)", n, expCols[p]), ev);
                }

                // AH status: MISSING_DATA priority if missing required fields, else CHECK if ambiguous K, else PASS
                string ahFormula = string.Format(
                    "IF(OR(C{0}=\"\",D{0}=\"\",E{0}=\"\",F{0}=\"\",O{0}=\"\",H{0}=\"\",I{0}=\"\",AND(E{0}=\"TRẦN\",G{0}=\"\")),\"MISSING_DATA\"," +
                    "IF(OR(X{0}<0,Y{0}<0,AND(K{0}<>\"\",AK{0}=1)),\"CHECK\",\"PASS\"))", n);
                SetFormulaText(r, "AH", ahFormula, c.Status, c.Status == "PASS" ? 14U : 8U);
                SetNum(r, "AI", jCs);
                SetText(r, "AJ", c.Note ?? (c.KManual.HasValue ? ("delta=" + Num(jExcel - jCs)) : ""), 4);
                SetNum(r, "AK", c.AkCount, 7);
            }

            uint sumRowIdx = (uint)(15 + rows.Count);
            var rSum = EnsureRow(d, sumRowIdx, 22);
            SetText(rSum, "B", "TỔNG CỘNG (CHỈ TÍNH DÒNG PASS)", 3);
            SetFormulaNum(rSum, "N", string.Format("SUMIF($AH$15:$AH${0},\"PASS\",N15:N{0})", sumRowIdx - 1), 40.4, 3);
            foreach (var col in new[] { "P", "Q", "R", "S", "T", "Z", "AA", "AB", "AC", "AD", "AE", "AF", "AG" })
            {
                double cached = col == "R" ? 31.6 : col == "T" ? 8.8 : col == "AA" ? 7.6 : col == "AC" ? 2.8 : col == "AE" ? 20.5 : col == "AG" ? 5.0 : 0.0;
                SetFormulaNum(rSum, col, string.Format("SUM({1}15:{1}{0})", sumRowIdx - 1, col), cached, 3);
            }
            FinalizeMerges(part, merges);
        }

        static void AddDnTx(WorkbookPart wbPart, Sheets sheets, ref uint sid, List<RouteCase> rows)
        {
            SheetData d; MergeCells merges;
            double[] widths = {
                6.9, 30.0, 10.3, 11.4, 10.3, 10.3, 6.9, 9.1, 6.9,
                10.3, 10.3, 10.3, 10.3, 10.3, 10.3, 6.9, 8.0, 10.3, 11.4, 8.0,
                9.1, 9.1, 9.1, 9.1, 9.5, 9.5, 9.5, 9.5, 9.5, 9.5, 16.0
            };
            var part = CreateSheet(wbPart, sheets, ref sid, "ĐN.TX", widths, out d, out merges);

            var r1 = EnsureRow(d, 1, 24); SetText(r1, "A", "BẢNG DIỄN GIẢI KHỐI LƯỢNG CÁP VÀ ỐNG ĐIỆN NHẸ (MẪU A1 - OPENXML)", 1);
            AddMerge(merges, "A1:AE1");
            var r4 = EnsureRow(d, 4, 20); SetText(r4, "E", "Cáp chờ 1 đầu (m)", 3); SetNum(r4, "G", 0.25);
            var r5 = EnsureRow(d, 5, 20); SetText(r5, "E", "Hệ số uốn cong", 3); SetNum(r5, "G", 1.01);

            var r10 = EnsureRow(d, 10, 30);
            string[] h10 = {
                "STT","Hạng mục","Điểm đầu","Điểm cuối","Hướng đi","KC mặt bằng (m)","Số cáp",
                "Tầng đầu","Tầng cuối","Sàn đầu (m)","Sàn cuối (m)","Trần cuối (m)",
                "Cao độ đầu (m)","Cao độ cuối (m)","Đoạn đứng (m)","Số đầu chờ","Cáp chờ (m)",
                "Dài 1 tuyến (m)","CÁP CAT6E (m)","Cỡ ống","Trùng ngang","Trùng đứng",
                "Ống ngang","Ống đứng","Chìm D16","Nổi D16","Trạng thái"
            };
            string[] c10 = {
                "A","B","C","D","E","F","G","H","I","J","K","L","M","N","O","P","Q","R","S","T","U","V","W","X","Y","AB","AE"
            };
            for (int i = 0; i < h10.Length; i++) SetText(r10, c10[i], h10[i], 2);

            var r11 = EnsureRow(d, 11, 22);
            for (int i = 0; i < c10.Length; i++)
            {
                string txt = (c10[i] == "Y" || c10[i] == "AB") ? "D16" : "";
                SetText(r11, c10[i], txt, 2);
            }
            foreach (var m in new[] { "A10:A11","B10:B11","C10:C11","D10:D11","E10:E11","F10:F11","G10:G11","H10:H11","I10:I11","J10:J11","K10:K11","L10:L11","M10:M11","N10:N11","O10:O11","P10:P11","Q10:Q11","R10:R11","S10:S11","T10:T11","U10:U11","V10:V11","W10:W11","X10:X11","AE10:AE11" })
                AddMerge(merges, m);

            for (int idx = 0; idx < rows.Count; idx++)
            {
                var c = rows[idx];
                uint n = (uint)(15 + idx);
                var r = EnsureRow(d, n, 22);
                SetNum(r, "A", idx + 1, 7);
                SetText(r, "B", c.ItemDesc, 4);
                SetText(r, "C", c.StartCode, 5);
                SetText(r, "D", c.EndCode, 5);
                SetText(r, "E", c.Mode, 5);
                SetNum(r, "F", c.HorizontalM ?? 0.0);
                SetNum(r, "G", c.CableCount, 7);
                SetText(r, "H", c.StartFloor, 5);
                SetText(r, "I", c.EndFloor, 5);
                SetNum(r, "J", c.StartFloorElev);
                SetNum(r, "K", c.EndFloorElev);
                SetNum(r, "L", c.EndCeilElev);
                SetNum(r, "M", c.StartHeightM ?? 0.0);
                SetNum(r, "N", c.EndHeightM ?? 0.0);

                // Inter-floor vertical along ceiling trunk at EndCeilElev: (L - M) + (L - N)
                double jVal = (c.EndCeilElev - (c.StartHeightM ?? 0.0)) + (c.EndCeilElev - (c.EndHeightM ?? 0.0));
                SetFormulaNum(r, "O", string.Format("(L{0}-M{0})+(L{0}-N{0})", n), jVal);
                SetNum(r, "P", c.TailCount, 7);
                double qVal = c.TailCount * 0.25;
                SetFormulaNum(r, "Q", string.Format("P{0}*$G$4", n), qVal);
                double rVal = (c.HorizontalM ?? 0.0) + jVal + qVal;
                SetFormulaNum(r, "R", string.Format("F{0}+O{0}+Q{0}", n), rVal);
                double sVal = rVal * c.CableCount;
                SetFormulaNum(r, "S", string.Format("R{0}*G{0}", n), sVal);
                SetText(r, "T", c.PipeCode, 5);
                SetNum(r, "U", 0.0); SetNum(r, "V", 0.0);
                SetFormulaNum(r, "W", string.Format("F{0}-U{0}", n), c.HorizontalM ?? 0.0);
                SetFormulaNum(r, "X", string.Format("O{0}-V{0}", n), jVal);
                SetFormulaNum(r, "Y", string.Format("IF($T{0}=Y$11,$X{0}+IF($E{0}=\"TƯỜNG\",$W{0},0),0)", n), jVal);
                SetFormulaNum(r, "AB", string.Format("IF(AND($T{0}=AB$11,$E{0}<>\"TƯỜNG\"),$W{0},0)", n), c.HorizontalM ?? 0.0);
                SetText(r, "AE", c.Status, 5);
            }

            // C#-computed distinct outlet counts (no _xlfn.UNIQUE / _xlfn._xlws.FILTER)
            var r20 = EnsureRow(d, 20, 22); SetText(r20, "B", "Đếm đầu ra phân biệt (C# tính sẵn từ A1 mẫu, không dùng _xlfn.UNIQUE/FILTER)", 3);
            var r21 = EnsureRow(d, 21, 20); SetText(r21, "C", "IN", 5); SetNum(r21, "D", 21, 7);
            var r22 = EnsureRow(d, 22, 20); SetText(r22, "C", "CAM", 5); SetNum(r22, "D", 9, 7);
            var r23 = EnsureRow(d, 23, 20); SetText(r23, "C", "WIFI", 5); SetNum(r23, "D", 3, 7);
            FinalizeMerges(part, merges);
        }

        static void AddThkl(WorkbookPart wbPart, Sheets sheets, ref uint sid, List<RouteCase> cases)
        {
            SheetData d; MergeCells merges;
            double[] widths = { 14.0, 68.0, 12.1, 18.1 };
            var part = CreateSheet(wbPart, sheets, ref sid, "THKL", widths, out d, out merges);

            var r1 = EnsureRow(d, 1, 26); SetText(r1, "A", "BẢNG TỔNG HỢP KHỐI LƯỢNG VẬT TƯ, THIẾT BỊ (CHỈ CỘNG DÒNG PASS)", 1);
            AddMerge(merges, "A1:D1");
            var r2 = EnsureRow(d, 2, 24);
            SetText(r2, "A", "STT", 2); SetText(r2, "B", "HẠNG MỤC", 2); SetText(r2, "C", "ĐƠN VỊ TÍNH", 2); SetText(r2, "D", "TỔNG", 2);

            double sum2x4 = cases.Where(c => c.Sheet == "BDGKL" && c.Status == "PASS" && c.WireCode == "2x4+E4").Sum(c => (c.HorizontalM ?? 0) + ((c.StartHeightM ?? 0) + (c.EndHeightM ?? 0) + (c.AkCount > 1 ? (c.AkCount - 1) * 2 * (c.EndHeightM ?? 0) : 0) + (c.KManual ?? 0)) + c.TailCount * 0.25);
            double sum2x15 = cases.Where(c => c.Sheet == "BDGKL" && c.Status == "PASS" && c.WireCode == "2x1.5").Sum(c => (c.HorizontalM ?? 0) + ((c.CeilingM ?? 0) - (c.StartHeightM ?? 0)) + c.TailCount * 0.25);
            double sumCat6e = cases.Where(c => c.Sheet == "DN.TX" && c.Status == "PASS").Sum(c => ((c.HorizontalM ?? 0) + (c.EndCeilElev - (c.StartHeightM ?? 0)) + (c.EndCeilElev - (c.EndHeightM ?? 0)) + c.TailCount * 0.25) * c.CableCount);
            double sumD25Hide = 7.6;
            double sumD25Exp = 20.5;
            double sumD16Hide = 2.8 + 8.4;
            double sumD16Exp = 5.0 + 12.0;

            var r3 = EnsureRow(d, 3, 22); SetText(r3, "A", "D", 3); SetText(r3, "B", "CÁP, DÂY DẪN ĐIỆN & ỐNG LUỒN DÂY (TỪ BDGKL / ĐN.TX)", 3);
            AddMerge(merges, "B3:D3");

            var rows = new[] {
                System.Tuple.Create(1, "DÂY CU/PVC/PVC 2x4+E4 (BDGKL PASS)", "M", "SUM(BDGKL!R15:R18)", sum2x4),
                System.Tuple.Create(2, "DÂY CU/PVC/PVC 2x1.5 (BDGKL PASS)", "M", "SUM(BDGKL!T15:T18)", sum2x15),
                System.Tuple.Create(3, "CÁP MẠNG CAT6E 4 ĐÔI (ĐN.TX PASS)", "M", "SUM('ĐN.TX'!S15:S15)", sumCat6e),
                System.Tuple.Create(4, "ỐNG PVC D25 ĐI CHÌM (BDGKL PASS)", "M", "SUM(BDGKL!AA15:AA18)", sumD25Hide),
                System.Tuple.Create(5, "ỐNG PVC D25 ĐI NỔI (BDGKL PASS)", "M", "SUM(BDGKL!AE15:AE18)", sumD25Exp),
                System.Tuple.Create(6, "ỐNG PVC D16 ĐI CHÌM (BDGKL + ĐN.TX PASS)", "M", "SUM(BDGKL!AC15:AC18)+SUM('ĐN.TX'!Y15:Y15)", sumD16Hide),
                System.Tuple.Create(7, "ỐNG PVC D16 ĐI NỔI (BDGKL + ĐN.TX PASS)", "M", "SUM(BDGKL!AG15:AG18)+SUM('ĐN.TX'!AB15:AB15)", sumD16Exp)
            };
            for (int i = 0; i < rows.Length; i++)
            {
                var r = EnsureRow(d, (uint)(4 + i), 20);
                SetNum(r, "A", rows[i].Item1, 7);
                SetText(r, "B", rows[i].Item2, 4);
                SetText(r, "C", rows[i].Item3, 5);
                SetFormulaNum(r, "D", rows[i].Item4, rows[i].Item5, 6);
            }

            // Separate diagnostic region for CHECK / MISSING_DATA rows (excluded from THKL)
            var r13 = EnsureRow(d, 13, 22); SetText(r13, "A", "DANH SÁCH TUYẾN LOẠI KHỎI THKL (CHECK / MISSING_DATA)", 8);
            AddMerge(merges, "A13:D13");
            int k = 0;
            foreach (var c in cases.Where(x => x.Status != "PASS"))
            {
                var r = EnsureRow(d, (uint)(14 + k++), 22);
                SetText(r, "A", c.Status, 8);
                SetText(r, "B", c.Sheet + " R" + c.SampleRow + ": " + c.StartCode + " -> " + c.EndCode, 4);
                SetText(r, "C", c.Note, 4);
                AddMerge(merges, "C" + r.RowIndex.Value + ":D" + r.RowIndex.Value);
            }
            FinalizeMerges(part, merges);
        }
    }
}
