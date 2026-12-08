// TASK-0049 R2 fixture (AutoCAD 2021, AutoCAD Core Console or full AutoCAD, fresh mm drawing).
// Build like VerifyInsert013Task0049.cs: reference the patched TVXD.Meps.dll, Acdbmgd.dll, Acmgd.dll, Accoremgd.dll.
// Library root: TVXD_TASK0049_LIB or <dll folder>\LIBRARY.
// Commands:
//   TASK0049R2_LAYER   device layer E-DEN and HTKT layer left at 0.18 mm (V38 before R2) -> next insert upgrades them to 0.13
//                      and does not stop; a layer the user set to 0.13 mm is accepted.
//   TASK0049R2_NET013  makes placed MEPS blocks look like old 0.18 mm definitions, runs MEPS_NET013 (Plugin.NetUpgrade013)
//                      and checks definitions, nested definitions, references, attributes and layers are 0.13 mm.
// Each command prints one line "[TASK0049R2_xxx] PASS" or "... FAIL: <reasons>".
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Tvxd.Meps;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: CommandClass(typeof(VerifyR2Task0049.Commands))]

namespace VerifyR2Task0049
{
    public class Commands
    {
        static string LibRoot()
        {
            string env = Environment.GetEnvironmentVariable("TVXD_TASK0049_LIB");
            if (!string.IsNullOrEmpty(env)) return env;
            return Path.Combine(Path.GetDirectoryName(typeof(StandardsCad012).Assembly.Location), "LIBRARY");
        }

        static void SetLayerWeight(Database db, string name, LineWeight w)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                if (lt.Has(name)) { var l = (LayerTableRecord)tr.GetObject(lt[name], OpenMode.ForWrite); l.LineWeight = w; }
                tr.Commit();
            }
        }

        static LineWeight LayerWeight(Database db, string name)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                var w = lt.Has(name) ? ((LayerTableRecord)tr.GetObject(lt[name], OpenMode.ForRead)).LineWeight : LineWeight.ByLineWeightDefault;
                tr.Commit();
                return w;
            }
        }

        static string RefLayer(Database db, ObjectId refId)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var n = ((Entity)tr.GetObject(refId, OpenMode.ForRead)).Layer;
                tr.Commit();
                return n;
            }
        }

        // Every entity of the closure (and dynamic anonymous copies), with attributes and nested references, has the given weight.
        static void CheckClosure(Transaction tr, ObjectId root, LineWeight want, string label, List<string> errors)
        {
            var defs = new List<ObjectId>(LibraryCad.Closure(tr, root));
            var b0 = (BlockTableRecord)tr.GetObject(root, OpenMode.ForRead);
            if (b0.IsDynamicBlock) foreach (ObjectId a in b0.GetAnonymousBlockIds()) defs.AddRange(LibraryCad.Closure(tr, a));
            foreach (var d in defs)
            {
                var b = (BlockTableRecord)tr.GetObject(d, OpenMode.ForRead);
                foreach (ObjectId id in b)
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e == null) continue;
                    if (e.LineWeight != want) { errors.Add(label + "/" + b.Name + " " + e.GetType().Name + " " + e.Handle + " = " + (int)e.LineWeight); return; }
                    var br = e as BlockReference;
                    if (br != null) foreach (ObjectId a in br.AttributeCollection)
                    {
                        var ar = (Entity)tr.GetObject(a, OpenMode.ForRead);
                        if (ar.LineWeight != want) { errors.Add(label + "/" + b.Name + " nested attribute " + ar.Handle + " = " + (int)ar.LineWeight); return; }
                    }
                }
            }
        }

        static void Paint(Transaction tr, ObjectId root, LineWeight w)
        {
            var defs = new List<ObjectId>(LibraryCad.Closure(tr, root));
            var b0 = (BlockTableRecord)tr.GetObject(root, OpenMode.ForRead);
            if (b0.IsDynamicBlock) foreach (ObjectId a in b0.GetAnonymousBlockIds()) defs.AddRange(LibraryCad.Closure(tr, a));
            foreach (var d in defs)
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(d, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForWrite, false, true) as Entity;
                    if (e != null) e.LineWeight = w;
                }
        }

        static ObjectId DefOf(Transaction tr, ObjectId refId)
        {
            var br = (BlockReference)tr.GetObject(refId, OpenMode.ForRead);
            return br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord;
        }

        static void Report(string name, List<string> errors)
        {
            var ed = AcApp.DocumentManager.MdiActiveDocument.Editor;
            ed.WriteMessage("\n[" + name + "] " + (errors.Count == 0 ? "PASS" : "FAIL: " + string.Join(" | ", errors.Take(20))) + "\n");
        }

        [CommandMethod("TASK0049R2_LAYER")]
        public void LayerUpgrade()
        {
            var db = AcApp.DocumentManager.MdiActiveDocument.Database;
            var errors = new List<string>();
            string root = LibRoot();
            var cat = Library.Load(root);
            var den = cat.entries.First(e => e.name == "E-DEN-OP-D172");
            var htkt = cat.entries.First(e => e.name == "Cot den don 8M");
            var notes = new List<string>();
            StdReport012 rep;
            try
            {
                // First insert creates the layers.
                var r1 = StandardsCad012.InsertAtomic(db, root, den, new Point3d(0, 0, 0), 1.0, 0.0, notes, null, out rep);
                var h1 = HtktSymbol077.Insert(db, htkt, new Point3d(5000, 0, 0), 1.0, root);
                string denLayer = RefLayer(db, r1), htLayer = RefLayer(db, h1);
                if (LayerWeight(db, denLayer) != LineWeight.LineWeight013) errors.Add("new " + denLayer + " = " + (int)LayerWeight(db, denLayer));
                if (LayerWeight(db, htLayer) != LineWeight.LineWeight013) errors.Add("new " + htLayer + " = " + (int)LayerWeight(db, htLayer));

                // V38 before R2 left both at 0.18 mm: the next insert must upgrade them, not stop.
                SetLayerWeight(db, denLayer, LineWeight.LineWeight018);
                SetLayerWeight(db, htLayer, LineWeight.LineWeight018);
                StandardsCad012.InsertAtomic(db, root, den, new Point3d(0, 3000, 0), 1.0, 0.0, notes, null, out rep);
                HtktSymbol077.Insert(db, htkt, new Point3d(5000, 3000, 0), 1.0, root);
                if (LayerWeight(db, denLayer) != LineWeight.LineWeight013) errors.Add("0.18 " + denLayer + " not upgraded: " + (int)LayerWeight(db, denLayer));
                if (LayerWeight(db, htLayer) != LineWeight.LineWeight013) errors.Add("0.18 " + htLayer + " not upgraded: " + (int)LayerWeight(db, htLayer));

                // Inserted closures stay 0.13 mm.
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    CheckClosure(tr, DefOf(tr, r1), LineWeight.LineWeight013, den.name, errors);
                    CheckClosure(tr, DefOf(tr, h1), LineWeight.LineWeight013, htkt.name, errors);
                    tr.Commit();
                }
            }
            catch (System.Exception ex) { errors.Add("exception: " + ex.Message); }
            Report("TASK0049R2_LAYER", errors);
        }

        [CommandMethod("TASK0049R2_NET013")]
        public void Net013()
        {
            var db = AcApp.DocumentManager.MdiActiveDocument.Database;
            var errors = new List<string>();
            string root = LibRoot();
            var cat = Library.Load(root);
            var notes = new List<string>();
            StdReport012 rep;
            try
            {
                var den = cat.entries.First(e => e.name == "E-DEN-OP-D172");
                var htkt = cat.entries.First(e => e.name == "Cot den don 8M");
                var r1 = StandardsCad012.InsertAtomic(db, root, den, new Point3d(0, 10000, 0), 1.0, 0.0, notes, null, out rep);
                var h1 = HtktSymbol077.Insert(db, htkt, new Point3d(5000, 10000, 0), 1.0, root);
                string denLayer = RefLayer(db, r1), htLayer = RefLayer(db, h1);

                // Make them look like old definitions: every entity 0.18 mm, attributes ByLayer, layers 0.18 mm.
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (var r in new[] { r1, h1 })
                    {
                        Paint(tr, DefOf(tr, r), LineWeight.LineWeight018);
                        var br = (BlockReference)tr.GetObject(r, OpenMode.ForWrite);
                        foreach (ObjectId a in br.AttributeCollection) ((Entity)tr.GetObject(a, OpenMode.ForWrite)).LineWeight = LineWeight.ByLayer;
                    }
                    tr.Commit();
                }
                SetLayerWeight(db, denLayer, LineWeight.LineWeight018);
                SetLayerWeight(db, htLayer, LineWeight.LineWeight018);

                Plugin.NetUpgrade013();

                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (var r in new[] { r1, h1 })
                    {
                        CheckClosure(tr, DefOf(tr, r), LineWeight.LineWeight013, "after MEPS_NET013", errors);
                        var br = (BlockReference)tr.GetObject(r, OpenMode.ForRead);
                        foreach (ObjectId a in br.AttributeCollection)
                        {
                            var ar = (Entity)tr.GetObject(a, OpenMode.ForRead);
                            if (ar.LineWeight != LineWeight.LineWeight013) errors.Add("attribute " + ar.Handle + " = " + (int)ar.LineWeight);
                        }
                    }
                    tr.Commit();
                }
                if (LayerWeight(db, denLayer) != LineWeight.LineWeight013) errors.Add(denLayer + " = " + (int)LayerWeight(db, denLayer));
                if (LayerWeight(db, htLayer) != LineWeight.LineWeight013) errors.Add(htLayer + " = " + (int)LayerWeight(db, htLayer));
            }
            catch (System.Exception ex) { errors.Add("exception: " + ex.Message); }
            Report("TASK0049R2_NET013", errors);
        }
    }
}
