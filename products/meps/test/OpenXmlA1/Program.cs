using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;

internal static class Program
{
    private sealed class Trial
    {
        public readonly string Id;
        public readonly double? Horizontal, Vertical, LegacyVertical, LegacyExtra;
        public readonly double Tail;
        public readonly bool NeedsCheck;
        public readonly string Note;

        public Trial(string id, double? horizontal, double? vertical, double tail,
            double? legacyVertical, double? legacyExtra, bool needsCheck, string note)
        {
            Id = id;
            Horizontal = horizontal;
            Vertical = vertical;
            Tail = tail;
            LegacyVertical = legacyVertical;
            LegacyExtra = legacyExtra;
            NeedsCheck = needsCheck;
            Note = note;
        }

        public string Status
        {
            get
            {
                if (!Horizontal.HasValue || !Vertical.HasValue) return "MISSING_DATA";
                return NeedsCheck ? "CHECK" : "PASS";
            }
        }

        public double? Wire { get { return Status == "PASS" ? Horizontal + Vertical + Tail : null; } }
        public double? Conduit { get { return Status == "PASS" ? Horizontal + Vertical : null; } }
    }

    private static readonly string[] DetailHeaders = {
        "Ca thử", "Trạng thái", "Ngang F (m)", "Đứng J tính (m)", "Dây chờ (m)", "Dây (m)",
        "Ống (m)", "J mẫu (m)", "Chênh J (m)", "K mẫu (m)", "Ghi chú"
    };
    private static readonly string[] Systems = { "BDGKL", "ĐN.TX", "NĐP.TX" };
    private static readonly string[] Devices = { "IN", "CAM", "WIFI" };

    private static Cell Txt(string value)
    {
        return new Cell { DataType = CellValues.InlineString, InlineString = new InlineString(new Text(value)) };
    }

    private static Cell Num(double? value)
    {
        return value.HasValue ? new Cell { CellValue = new CellValue(value.Value.ToString("G15", CultureInfo.InvariantCulture)) }
            : new Cell();
    }

    private static Cell Fx(string formula, double? cached)
    {
        var cell = Num(cached);
        if (cached.HasValue) cell.CellFormula = new CellFormula(formula);
        return cell;
    }

    private static void Sheet(WorkbookPart book, string name, SheetData data, params double[] widths)
    {
        var part = book.AddNewPart<WorksheetPart>();
        var columns = new Columns();
        for (var i = 0; i < widths.Length; i++)
            columns.Append(new Column { Min = (uint)(i + 1), Max = (uint)(i + 1), Width = widths[i], CustomWidth = true });
        uint index = 1;
        foreach (var row in data.Elements<Row>())
        {
            row.RowIndex = index++;
            var col = 'A';
            foreach (var cell in row.Elements<Cell>())
                cell.CellReference = (col++).ToString() + row.RowIndex.Value.ToString(CultureInfo.InvariantCulture);
        }
        part.Worksheet = new Worksheet(columns, data);
        part.Worksheet.Save();
        var tabs = book.Workbook.GetFirstChild<Sheets>();
        tabs.Append(new Sheet { Name = name, Id = book.GetIdOfPart(part), SheetId = (uint)tabs.Count() + 1 });
    }

    private static SheetData Detail(IEnumerable<Trial> trials)
    {
        var sheet = new SheetData(new Row(DetailHeaders.Select(Txt)));
        var row = 2;
        foreach (var t in trials)
        {
            var n = row.ToString(CultureInfo.InvariantCulture);
            sheet.Append(new Row(Txt(t.Id), Txt(t.Status), Num(t.Horizontal), Num(t.Vertical), Num(t.Tail),
                Fx("SUM(C" + n + ":E" + n + ")", t.Wire), Fx("SUM(C" + n + ":D" + n + ")", t.Conduit),
                Num(t.LegacyVertical), Fx("D" + n + "-H" + n, t.Vertical - t.LegacyVertical),
                Num(t.LegacyExtra), Txt(t.Note)));
            row++;
        }
        return sheet;
    }

    private static SheetData Totals(IDictionary<string, Trial[]> groups, IDictionary<string, int> counts)
    {
        var data = new SheetData(new Row(Txt("Hệ"), Txt("Dây hợp lệ (m)"), Txt("Ống hợp lệ (m)"), Txt("Ca chưa xác nhận")));
        foreach (var name in Systems)
        {
            var refName = "'" + name + "'!";
            var cases = groups[name];
            var last = Math.Max(cases.Length + 1, 2).ToString(CultureInfo.InvariantCulture);
            var filter = refName + "B2:B" + last + ",\"PASS\",";
            data.Append(new Row(Txt(name),
                Fx("SUMIF(" + filter + refName + "F2:F" + last + ")", cases.Sum(t => t.Wire) ?? 0),
                Fx("SUMIF(" + filter + refName + "G2:G" + last + ")", cases.Sum(t => t.Conduit) ?? 0),
                Num(cases.Count(t => t.Status != "PASS"))));
        }
        data.Append(new Row(Txt("Tổng thử"),
            Fx("SUM(B2:B4)", groups.Values.SelectMany(x => x).Sum(t => t.Wire) ?? 0),
            Fx("SUM(C2:C4)", groups.Values.SelectMany(x => x).Sum(t => t.Conduit) ?? 0),
            Fx("SUM(D2:D4)", groups.Values.SelectMany(x => x).Count(t => t.Status != "PASS"))));
        data.Append(new Row(Txt("Đối chiếu điện nhẹ"), Txt("Đếm phân biệt trên dữ liệu mẫu đã kiểm")));
        foreach (var kind in Devices) data.Append(new Row(Txt(kind), Num(counts[kind])));
        return data;
    }

    private static IDictionary<string, int> ReadCounts(string source)
    {
        using (var doc = SpreadsheetDocument.Open(source, false))
        {
            var book = doc.WorkbookPart;
            var strings = book.SharedStringTablePart.SharedStringTable.Elements<SharedStringItem>().ToArray();
            var sheets = book.Workbook.GetFirstChild<Sheets>().Elements<Sheet>().ToDictionary(s => s.Name.Value);
            Func<string, IEnumerable<Row>> rows = name => ((WorksheetPart)book.GetPartById(sheets[name].Id))
                .Worksheet.GetFirstChild<SheetData>().Elements<Row>();
            Func<Row, string, string> value = (row, col) =>
            {
                var cell = row.Elements<Cell>().FirstOrDefault(c => c.CellReference == col + row.RowIndex);
                if (cell == null) return "";
                var text = cell.CellValue == null ? "" : cell.CellValue.Text;
                if (cell.DataType != null && cell.DataType.Value == CellValues.SharedString)
                    return strings[int.Parse(text, CultureInfo.InvariantCulture)].InnerText;
                return cell.InlineString == null ? text : cell.InlineString.InnerText;
            };
            var active = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows("DM.DIEM").Where(r => r.RowIndex.Value >= 6 && r.RowIndex.Value <= 13))
                if (string.Equals(value(row, "K"), "CÓ", StringComparison.OrdinalIgnoreCase)) active.Add(value(row, "J"));
            var distinct = Devices.ToDictionary(k => k, k => new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows("ĐN.TX").Where(r => r.RowIndex.Value >= 12 && r.RowIndex.Value <= 375))
            {
                HashSet<string> keys;
                var floor = value(row, "I");
                if (active.Contains(floor) && distinct.TryGetValue(value(row, "AH"), out keys))
                    keys.Add(floor + "|" + value(row, "D"));
            }
            return distinct.ToDictionary(pair => pair.Key, pair => pair.Value.Count, StringComparer.OrdinalIgnoreCase);
        }
    }

    private static void Build(string path, IDictionary<string, int> counts)
    {
        var groups = new Dictionary<string, Trial[]> {
            { "BDGKL", new[] {
                new Trial("R16", 5, (4 - 1.2) + (4 - 4), 4 * 0.25, 2.8, null, false, "Trần; hai đầu tại 1,2 m và 4,0 m."),
                new Trial("R24", 20.5, 0.4 + 0.4 + 7 * 2 * 0.4 + 6 * 0.2, 14 * 0.25, 7.6, 1.2, false, "Đối chiếu tuyến chuỗi cũ; K mẫu = 6 × 0,2 m."),
                new Trial("R26", 7, (4 - 1.2) + (4 - 3), 2 * 0.25, 3.4, 0.6, true, "K chưa rõ. Chỉ hiện số đối chiếu; loại khỏi THKL."),
                new Trial("THIẾU", null, null, 0, null, 0.6, true, "Thiếu hình học hoặc cao độ. Vẫn giữ cảnh báo K.")
            } },
            { "ĐN.TX", new[] {
                new Trial("GIẢ LẬP T1→T2", 2, Math.Abs(4.8 - 1.2), 0, null, null, false,
                    "Ngang 2 m giả lập, cao độ điểm lấy theo ca đối chiếu R114.")
            } },
            { "NĐP.TX", new Trial[0] }
        };
        using (var doc = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook))
        {
            var book = doc.AddWorkbookPart();
            book.Workbook = new Workbook(new Sheets());
            foreach (var name in Systems)
                Sheet(book, name, Detail(groups[name]), 22, 19, 14, 17, 14, 15, 15, 14, 14, 14, 65);
            Sheet(book, "THKL", Totals(groups, counts), 25, 45, 20, 21);
            Sheet(book, "DM.DIEM", new SheetData(
                new Row(Txt("BẢN THỬ OPENXML"), Txt("Số liệu đối chiếu, không dùng nghiệm thu")),
                new Row(Txt("Tầng"), Txt("Cao độ sàn (m)")),
                new Row(Txt("T1"), Num(0)), new Row(Txt("T2"), Num(3.6))), 25, 55);
            book.Workbook.Append(new CalculationProperties { FullCalculationOnLoad = true });
            book.Workbook.Save();
        }
    }

    private static int Main(string[] args)
    {
        if (args.Length != 2 || Path.GetExtension(args[0]) != ".xlsx" || File.Exists(args[0]) || !File.Exists(args[1]))
            throw new ArgumentException("Pass one new .xlsx output path and one existing reference workbook.");
        var counts = ReadCounts(args[1]);
        Build(args[0], counts);
        Console.WriteLine("IN/CAM/WIFI: " + string.Join("/", Devices.Select(k => counts[k])));
        using (var doc = SpreadsheetDocument.Open(args[0], false))
        {
            var errors = new OpenXmlValidator(FileFormatVersions.Office2016).Validate(doc).ToArray();
            foreach (var error in errors) Console.Error.WriteLine(error.Description);
            Console.WriteLine("OpenXmlValidator errors: " + errors.Length);
            return errors.Length == 0 ? 0 : 1;
        }
    }
}
