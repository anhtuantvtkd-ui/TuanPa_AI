using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.ApplicationServices.Core;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Tvxd.Meps;

[assembly: CommandClass(typeof(TestZones042))]
public static class TestZones042
{
    static void Check(bool test, string message) { if (!test) throw new InvalidOperationException(message); }

    static Polyline Polygon(params double[] coords)
    {
        var poly = new Polyline { Closed = true };
        for (int i = 0; i < coords.Length; i += 2)
            poly.AddVertexAt(i / 2, new Point2d(coords[i], coords[i + 1]), 0, 0, 0);
        return poly;
    }

    static IList Areas(params object[] args)
    {
        var source = typeof(BdgklZones042);
        var itemType = source.GetNestedType("Candidate", BindingFlags.NonPublic);
        var seedType = source.GetNestedType("Seed", BindingFlags.NonPublic);
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(itemType));
        for (int i = 0; i < args.Length; i += 2)
        {
            var candidate = Activator.CreateInstance(itemType, true);
            var seed = Activator.CreateInstance(seedType, true);
            seedType.GetField("Name").SetValue(seed, args[i]);
            itemType.GetField("Seed").SetValue(candidate, seed);
            itemType.GetField("Outline").SetValue(candidate, args[i + 1]);
            list.Add(candidate);
        }
        return list;
    }

    static void Save(Database db, Floor054 floor, IList areas)
    {
        try
        {
            typeof(BdgklZones042).GetMethod("Save", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { db, floor, areas, 1000.0 });
        }
        finally { foreach (IDisposable item in areas) item.Dispose(); }
    }

    static int Audit(Database db, string floorId, string matchedRoomId)
    {
        using (var tr = db.TransactionManager.StartOpenCloseTransaction())
        {
            var layers = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            var layer = (LayerTableRecord)tr.GetObject(layers[BdgklZones042.LayerName], OpenMode.ForRead);
            Check(!layer.IsPlottable, "Layer must be nonplot");
            var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            var zones = new Dictionary<string, string[]>(StringComparer.Ordinal);
            var notes = new Dictionary<string, MText>(StringComparer.Ordinal);
            foreach (ObjectId id in model)
            {
                var entity = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (entity == null) continue;
                var tag = BdgklZones042.ReadTag(entity);
                if (tag == null) continue;
                Check(tag[1] == floorId && entity.LayerId == layer.ObjectId, "A tagged entity has wrong floor or layer");
                if (tag[0] == "BOUNDARY")
                {
                    Check(((Polyline)entity).Closed, "Open outline");
                    zones.Add(tag[2], tag);
                }
                else
                {
                    Check(tag[0] == "LABEL" && entity is MText, "Invalid label type");
                    notes.Add(tag[2], (MText)entity);
                }
            }
            Check(zones.Count == notes.Count, "Each zone must have exactly one name tag");
            foreach (var zone in zones)
            {
                MText label = notes[zone.Key];
                Check(label.Text == zone.Value[4] && label.TextHeight <= 100, "Incorrect text or height");
                if (zone.Value[4] == "T1.1-Phòng tổ KD")
                {
                    Check(zone.Value[3] == matchedRoomId, "Did not link configured room ID");
                    Check(label.Location.X >= 0 && label.Location.Y >= 0 && label.Location.Y <= 3500,
                        "Label position not inside the concave room");
                }
            }
            return zones.Count;
        }
    }

    static void CollectTitles(System.Windows.Forms.Control control, List<string> names)
    {
        names.Add(control.Text);
        foreach (System.Windows.Forms.Control child in control.Controls) CollectTitles(child, names);
    }

    [CommandMethod("TEST_ZONES_042_TRACE")]
    public static void Trace()
    {
        var doc = Application.DocumentManager.MdiActiveDocument;
        try
        {
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                using (var box = Polygon(12000, 0, 16000, 0, 16000, 3500, 12000, 3500))
                {
                    model.AppendEntity(box);
                    tr.AddNewlyCreatedDBObject(box, true);
                }
                tr.Commit();
            }
            doc.Editor.Command("_ZOOM", "_Extents");
            var shapes = doc.Editor.TraceBoundary(new Point3d(14000, 1700, 0), true);
            try
            {
                Check(shapes.Count == 1 && shapes[0] is Polyline && ((Polyline)shapes[0]).Closed,
                    "Trace did not find the one known closed area.");
            }
            finally { foreach (DBObject shape in shapes) shape.Dispose(); }
            var source = typeof(BdgklZones042);
            var seedType = source.GetNestedType("Seed", BindingFlags.NonPublic);
            var seed = Activator.CreateInstance(seedType, true);
            seedType.GetField("Name").SetValue(seed, "Ranh vượt giới hạn quét");
            seedType.GetField("Point").SetValue(seed, new Point3d(14000, 1700, 0));
            using (var result = (IDisposable)source.GetMethod("Trace", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new[] { (object)doc.Editor, seed,
                    new Extents3d(new Point3d(13200, 800, 0), new Point3d(14500, 2400, 0)) }))
            {
                var message = (string)result.GetType().GetField("Problem").GetValue(result);
                Check(message != null && message.Contains("vượt khỏi vùng quét"),
                    "The closed outer region extends past the selected window and must be rejected.");
            }
            doc.Editor.WriteMessage("\nTEST_ZONES_042_TRACE_PASS\n");
        }
        catch (System.Exception ex) { doc.Editor.WriteMessage("\nTEST_ZONES_042_TRACE_FAIL " + ex.Message + "\n"); }
    }

    [CommandMethod("TEST_ZONES_042")]
    public static void Run()
    {
        var doc = Application.DocumentManager.MdiActiveDocument;
        try
        {
            using (var form = new FloorsUi054(Floors054.New(), null))
            {
                var names = new List<string>();
                CollectTitles(form, names);
                Check(names.Contains("VÙNG BÓC") && names.Contains("KHOANH RANH TẦNG") &&
                    names.Contains("BẬT / TẮT RANH VÀ TAG"), "INPUT BKL buttons missing");
            }
            var floor = new Floor054 { name = "TẦNG 1" };
            var room = new Room054 { name = "T1.1" };
            floor.rooms.Add(room);
            Save(doc.Database, floor, Areas(
                "T1.1-Phòng tổ KD", Polygon(0, 0, 4000, 0, 4000, 3500, 1800, 3500, 1800, 2200, 0, 2200),
                "HÀNH LANG T1", Polygon(4000, 0, 6500, 0, 6500, 3500, 4000, 3500)));
            Check(Audit(doc.Database, floor.id, room.id) == 2, "Initial accepted zones");
            bool rejected = false;
            try
            {
                Save(doc.Database, floor, Areas("KHO 1", Polygon(7000, 0, 8000, 0, 8000, 1000, 7000, 1000),
                    "CHỒNG RANH", Polygon(1000, 1000, 2500, 1000, 2500, 1800, 1000, 1800)));
            }
            catch (TargetInvocationException ex)
            {
                rejected = ex.InnerException is InvalidOperationException &&
                    ex.InnerException.Message.IndexOf("chồng", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            Check(rejected && Audit(doc.Database, floor.id, room.id) == 2, "Overlapping batch was not rejected atomically");
            bool duplicateRejected = false;
            try
            {
                Save(doc.Database, floor, Areas("HÀNH LANG T1", Polygon(7000, 0, 8200, 0, 8200, 1600, 7000, 1600)));
            }
            catch (TargetInvocationException ex)
            {
                duplicateRejected = ex.InnerException is InvalidOperationException &&
                    ex.InnerException.Message.IndexOf("đã có", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            Check(duplicateRejected && Audit(doc.Database, floor.id, room.id) == 2, "Duplicate label on same floor was not rejected");
            BdgklZones042.Toggle();
            Check(BdgklZones042.ReadFloorTags(doc.Database, floor.id).Count == 2, "Hidden layer prevents scanning floor tags");
            using (var tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
            {
                var layers = (LayerTable)tr.GetObject(doc.Database.LayerTableId, OpenMode.ForRead);
                var layer = (LayerTableRecord)tr.GetObject(layers[BdgklZones042.LayerName], OpenMode.ForRead);
                Check(layer.IsOff && !layer.IsPlottable, "Toggle did not hide layer without plotting");
            }
            BdgklZones042.Toggle();
            doc.Editor.WriteMessage("\nTEST_ZONES_042_PASS\n");
        }
        catch (System.Exception ex) { doc.Editor.WriteMessage("\nTEST_ZONES_042_FAIL " + ex + "\n"); }
    }
}
