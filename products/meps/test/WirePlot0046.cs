// TASK-0046 fixture: synthetic wires drawn through the V38 wire catalog path (WireCatalog061.Style -> WireCad010.Draw) and the preset path
// (StandardsCad012.DrawPreset), one row per case at a known Y so a plotted PDF can be checked per row. No project drawing is used.
// Commands:
//   WIRE0046_DRAW   draw the rows, write a TSV of what each entity carries (color method, ACI, RGB, linetype, lineweight, scale, layer, identity)
//   WIRE0046_CHECK  re-read the rows after UNDO / reopen and report counts
// Env: WIRE0046_OUT = folder for the TSV.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices.Core;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Tvxd.Meps;

public static class WirePlot0046
{
    static string Out(string name) { var d = Environment.GetEnvironmentVariable("WIRE0046_OUT") ?? Path.GetTempPath(); Directory.CreateDirectory(d); return Path.Combine(d, name); }
    static WireSettings010 Settings(Database db)
    {
        // Same reading as the command adapter: MSLTSCALE and the current annotation scale factor (drawing units per paper unit).
        var sc = db.Cannoscale;
        return new WireSettings010 { msltscale = Convert.ToInt32(Application.GetSystemVariable("MSLTSCALE")), annoScale = sc.DrawingUnits / sc.PaperUnits, annoName = sc.Name };
    }
    static IList<Point3d> Row(int i) { double y = -i * 20.0; return new[] { new Point3d(0, y, 0), new Point3d(200, y, 0) }; }

    static ObjectId MakeSample(Database db, int aci)
    {
        // A captured sample: LINE on its own layer, own simple dashed linetype, ACI colour, lineweight 0.35.
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var lts = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForWrite);
            ObjectId ltId;
            if (lts.Has("T46_DASH")) ltId = lts["T46_DASH"];
            else { var lt = new LinetypeTableRecord { Name = "T46_DASH", AsciiDescription = "T46", NumDashes = 2, PatternLength = 9 }; lt.SetDashLengthAt(0, 6); lt.SetDashLengthAt(1, -3); ltId = lts.Add(lt); tr.AddNewlyCreatedDBObject(lt, true); }
            var layers = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
            ObjectId lid;
            if (layers.Has("T46_SAMPLE")) lid = layers["T46_SAMPLE"];
            else { var l = new LayerTableRecord { Name = "T46_SAMPLE", Color = Color.FromColorIndex(ColorMethod.ByAci, (short)aci), LineWeight = LineWeight.LineWeight035 }; lid = layers.Add(l); tr.AddNewlyCreatedDBObject(l, true); }
            var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
            var line = new Line(new Point3d(0, 100, 0), new Point3d(50, 100, 0));
            line.SetDatabaseDefaults(db); line.LayerId = lid; line.LinetypeId = ltId; line.Color = Color.FromColorIndex(ColorMethod.ByAci, (short)aci); line.LineWeight = LineWeight.LineWeight035; line.LinetypeScale = 2;
            var id = ms.AppendEntity(line); tr.AddNewlyCreatedDBObject(line, true); tr.Commit(); return id;
        }
    }

    [CommandMethod("WIRE0046_DRAW")]
    public static void Draw()
    {
        var doc = Application.DocumentManager.MdiActiveDocument; var db = doc.Database; var ed = doc.Editor;
        var rows = new List<string>();
        try
        {
            var settings = Settings(db);
            var sampleId = MakeSample(db, 4);
            var sample = WireCad010.Capture(db, sampleId, "synthetic", 25, settings);
            var cat = new WireCatalog061();
            cat.groups.Add("TEST");
            var presets = Standards012.Presets();
            var p0 = presets.First();
            Func<string, string, string, int, double, WireStyle010, string, WireChoice061> C = (name, color, pattern, weight, scale, smp, presetLayer) =>
            { var w = new WireChoice061 { name = name, group = "TEST", color = color, pattern = pattern, weight = weight, scale = scale, sample = smp, presetLayer = presetLayer }; cat.wires.Add(w); return w; };
            var cases = new List<WireChoice061> {
                C("VANG LIEN", "#FFFF00", "LIỀN", 35, 1, null, null),
                C("CYAN NET DUT", "#00FFFF", "NÉT ĐỨT", 25, 1, null, null),
                C("XANH GACH CHAM", "#0000FF", "GẠCH CHẤM", 50, 2, null, null),
                C("HDPE CAM", "#FF7F00", "CHẤM", 30, 1, null, null),
                C("MAU TU CHON", "#12A4D9", "LIỀN", 35, 1, null, null),
                C("GIU MAU CYAN", "#00FFFF", "GIỮ MẪU", 35, 1, sample, null),
                C("GIU MAU TU CHON", "#C08040", "GIỮ MẪU", 35, 1, sample, null),
                C("PRESET DOI MAU", "#FFFF00", "LIỀN", p0.weight, 1, null, p0.layer),
            };
            int i = 0;
            foreach (var w in cases)
            {
                i++;
                var s = cat.Style(w, (int)db.Insunits, db.Ltscale, settings);
                var id = WireCad010.Draw(db, s, Row(i), settings);
                rows.Add(i + "\t" + w.name + "\t" + Describe(db, id));
            }
            // Preset path: unchanged preset goes through StandardsCad012.DrawPreset (QueuePreset in the UI).
            i++;
            var snap = StandardsCad012.Snapshot(db, "synthetic", p0.layer, settings);
            var pid = StandardsCad012.DrawPreset(db, snap, Row(i), settings);
            rows.Add(i + "\tPRESET " + p0.layer + "\t" + Describe(db, pid));
            // "Lấy mẫu" path without the catalog: a TrueColor source line captured, then drawn directly (WirePlugin010.Queue(style)).
            i++;
            var rgbSample = WireCad010.Capture(db, Plain(db, new[] { new Point3d(0, 120, 0), new Point3d(50, 120, 0) }, Color.FromRgb(0, 200, 255)), "synthetic", 25, settings);
            rows.Add(i + "\tMAU RGB TRUC TIEP\t" + Describe(db, WireCad010.Draw(db, rgbSample, Row(i), settings)) + "\tcaptured rgb=" + rgbSample.rgb + " aci=" + rgbSample.aci);
            // A library style saved by an older version with rgb=true (wire-library JSON written before ACI mapping).
            i++;
            var legacy = WireCad010.Capture(db, sampleId, "synthetic", 25, settings);
            legacy.id = Guid.NewGuid().ToString("N"); legacy.rgb = true; legacy.red = 0x12; legacy.green = 0xA4; legacy.blue = 0xD9; legacy.layerRgb = true; legacy.layerRed = 0x12; legacy.layerGreen = 0xA4; legacy.layerBlue = 0xD9; legacy.layer = "T46_LEGACY_RGB";
            rows.Add(i + "\tKIEU CU RGB\t" + Describe(db, WireCad010.Draw(db, legacy, Row(i), settings)));
            // References, not MEPS objects: plain ACI 2 and plain TrueColor 255,255,0 polylines.
            i++; rows.Add(i + "\tREF ACI2\t" + Describe(db, Plain(db, Row(i), Color.FromColorIndex(ColorMethod.ByAci, 2))));
            i++; rows.Add(i + "\tREF RGB FFFF00\t" + Describe(db, Plain(db, Row(i), Color.FromRgb(255, 255, 0))));
            File.WriteAllLines(Out("wires.tsv"), new[] { "row\tcase\tlayer\tcolor\tlayerColor\tlinetype\tltscale\tlineweight\tlayerWeight\txdataApps" }.Concat(rows), new UTF8Encoding(false));
            ed.WriteMessage("\nWIRE0046_DRAW_PASS rows=" + i);
        }
        catch (System.Exception e) { ed.WriteMessage("\nWIRE0046_DRAW_FAIL " + e.GetBaseException().GetType().Name + ": " + e.GetBaseException().Message + "\n" + e.GetBaseException().StackTrace); }
    }

    static ObjectId Plain(Database db, IList<Point3d> pts, Color c)
    {
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
            var p = new Polyline(); p.SetDatabaseDefaults(db); p.Color = c; for (int k = 0; k < pts.Count; k++) p.AddVertexAt(k, new Point2d(pts[k].X, pts[k].Y), 0, 0, 0);
            var id = ms.AppendEntity(p); tr.AddNewlyCreatedDBObject(p, true); tr.Commit(); return id;
        }
    }

    static string Col(Color c) { return c.ColorMethod == ColorMethod.ByAci ? "ACI" + c.ColorIndex : c.ColorMethod == ColorMethod.ByColor ? "RGB" + c.Red.ToString("X2") + c.Green.ToString("X2") + c.Blue.ToString("X2") : c.ColorMethod.ToString(); }

    public static string Describe(Database db, ObjectId id)
    {
        using (var tr = db.TransactionManager.StartOpenCloseTransaction())
        {
            var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
            var l = (LayerTableRecord)tr.GetObject(e.LayerId, OpenMode.ForRead);
            var lt = (LinetypeTableRecord)tr.GetObject(e.LinetypeId, OpenMode.ForRead);
            var apps = e.XData == null ? "" : string.Join(",", e.XData.AsArray().Where(v => v.TypeCode == (short)DxfCode.ExtendedDataRegAppName).Select(v => (string)v.Value));
            return l.Name + "\t" + Col(e.Color) + "\t" + Col(l.Color) + "\t" + lt.Name + "\t" + e.LinetypeScale.ToString("R") + "\t" + e.LineWeight + "\t" + l.LineWeight + "\t" + apps;
        }
    }

    [CommandMethod("WIRE0046_CHECK")]
    public static void Check()
    {
        var doc = Application.DocumentManager.MdiActiveDocument; var db = doc.Database; var ed = doc.Editor;
        int n = 0;
        using (var tr = db.TransactionManager.StartOpenCloseTransaction())
        {
            var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            foreach (ObjectId id in ms) if (id.ObjectClass.DxfName == "LWPOLYLINE") n++;
        }
        ed.WriteMessage("\nWIRE0046_CHECK polylines=" + n);
    }
}
