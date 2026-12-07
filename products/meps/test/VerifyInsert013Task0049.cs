using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Tvxd.Meps;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: CommandClass(typeof(VerifyInsert013Task0049.Commands))]

namespace VerifyInsert013Task0049
{
    public class Commands
    {
        private static int _preModelCount = -1;
        private static int _preBlockCount = -1;

        private static string Sha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(path))
            {
                var bytes = sha.ComputeHash(fs);
                var sb = new StringBuilder(bytes.Length * 2);
                foreach (var b in bytes) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        private static string GetLibRoot()
        {
            string env = Environment.GetEnvironmentVariable("TVXD_TASK0049_LIB");
            if (!string.IsNullOrEmpty(env)) return env;
            string dllDir = Path.GetDirectoryName(typeof(StandardsCad012).Assembly.Location);
            return Path.Combine(dllDir, "LIBRARY");
        }

        private static void CheckClosure013(Transaction tr, Database db, ObjectId rootBtrId, string label, List<string> errors)
        {
            var closure = LibraryCad.Closure(tr, rootBtrId);
            foreach (var bid in closure)
            {
                var btr = (BlockTableRecord)tr.GetObject(bid, OpenMode.ForRead);
                CheckBtrEntities013(tr, btr, label + "/" + btr.Name, errors);
                if (btr.IsDynamicBlock)
                {
                    foreach (ObjectId anonId in btr.GetAnonymousBlockIds())
                    {
                        var anonBtr = (BlockTableRecord)tr.GetObject(anonId, OpenMode.ForRead);
                        CheckBtrEntities013(tr, anonBtr, label + "/" + btr.Name + "(anon:" + anonBtr.Name + ")", errors);
                    }
                }
            }
        }

        private static void CheckBtrEntities013(Transaction tr, BlockTableRecord btr, string label, List<string> errors)
        {
            foreach (ObjectId eid in btr)
            {
                var ent = tr.GetObject(eid, OpenMode.ForRead) as Entity;
                if (ent == null) continue;
                if (ent.LineWeight != LineWeight.LineWeight013)
                {
                    errors.Add(label + ": " + ent.GetType().Name + " " + ent.Handle + " lw=" + ent.LineWeight);
                }
                var dim = ent as Dimension;
                if (dim != null && (dim.Dimlwd != LineWeight.LineWeight013 || dim.Dimlwe != LineWeight.LineWeight013))
                {
                    errors.Add(label + ": Dim " + ent.Handle + " dimlwd=" + dim.Dimlwd + " dimlwe=" + dim.Dimlwe);
                }
                var nestedBr = ent as BlockReference;
                if (nestedBr != null)
                {
                    foreach (ObjectId aid in nestedBr.AttributeCollection)
                    {
                        var ar = tr.GetObject(aid, OpenMode.ForRead) as AttributeReference;
                        if (ar != null && ar.LineWeight != LineWeight.LineWeight013)
                        {
                            errors.Add(label + ": NestedAttr " + ar.Tag + " lw=" + ar.LineWeight);
                        }
                    }
                }
            }
        }

        private static void CheckRef013(Transaction tr, Database db, ObjectId refId, string label, bool checkByLayer, List<string> errors)
        {
            var br = (BlockReference)tr.GetObject(refId, OpenMode.ForRead);
            if (br.LineWeight != LineWeight.LineWeight013)
                errors.Add(label + ": BlockRef lw=" + br.LineWeight);
            if (checkByLayer)
            {
                if (br.Color.ColorMethod != ColorMethod.ByLayer)
                    errors.Add(label + ": BlockRef color=" + br.Color);
                if (br.LinetypeId != db.ByLayerLinetype)
                    errors.Add(label + ": BlockRef linetype=" + br.Linetype);
            }
            foreach (ObjectId aid in br.AttributeCollection)
            {
                var ar = tr.GetObject(aid, OpenMode.ForRead) as AttributeReference;
                if (ar == null) continue;
                if (ar.LineWeight != LineWeight.LineWeight013)
                    errors.Add(label + ": Attr " + ar.Tag + " lw=" + ar.LineWeight);
                if (checkByLayer)
                {
                    if (ar.LayerId != br.LayerId)
                        errors.Add(label + ": Attr " + ar.Tag + " layer=" + ar.Layer + " != " + br.Layer);
                    if (ar.Color.ColorMethod != ColorMethod.ByLayer)
                        errors.Add(label + ": Attr " + ar.Tag + " color=" + ar.Color);
                    if (ar.LinetypeId != db.ByLayerLinetype)
                        errors.Add(label + ": Attr " + ar.Tag + " linetype=" + ar.Linetype);
                }
            }
            CheckClosure013(tr, db, br.BlockTableRecord, label, errors);
            if (br.IsDynamicBlock && !br.DynamicBlockTableRecord.IsNull && br.DynamicBlockTableRecord != br.BlockTableRecord)
            {
                CheckClosure013(tr, db, br.DynamicBlockTableRecord, label + "(dyn)", errors);
            }
        }

        [CommandMethod("TASK0049_VERIFY_ALL")]
        public void VerifyAll()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            var ed = doc.Editor;
            string dllPath = typeof(StandardsCad012).Assembly.Location;
            string dllSha = Sha256(dllPath);
            string libRoot = GetLibRoot();
            var cat = Library.Load(libRoot);
            var errors = new List<string>();
            int stdTested = 0, stdSkippedNonMm = 0, htktFallbackTested = 0;

            ed.WriteMessage("\n[TASK0049] DLL=" + dllPath + " SHA256=" + dllSha + " INSUNITS=" + db.Insunits);

            // 1. Test StandardsCad012.InsertAtomic across ALL catalog entries
            double x = 0;
            foreach (var entry in cat.entries)
            {
                if (entry.hidden || entry.status != "OK") continue;
                var notes = new List<string>();
                StdReport012 report;
                ObjectId refId;
                try
                {
                    refId = StandardsCad012.InsertAtomic(db, libRoot, entry, new Point3d(x, 0, 0), 1.0, 0.0, notes, null, out report);
                }
                catch (System.Exception ex)
                {
                    if (db.Insunits != UnitsValue.Millimeters && string.Equals(entry.category, "E-TIEPDIA", StringComparison.OrdinalIgnoreCase))
                    {
                        stdSkippedNonMm++;
                        continue;
                    }
                    errors.Add("InsertAtomic failed for " + entry.name + " (" + entry.category + "): " + ex.Message);
                    continue;
                }
                stdTested++;
                x += 5000.0;

                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var br = (BlockReference)tr.GetObject(refId, OpenMode.ForRead);
                    var btr = (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);
                    string expectedLayer = Standards012.LayerFor(entry.category);
                    if (!string.Equals(br.Layer, expectedLayer, StringComparison.OrdinalIgnoreCase))
                        errors.Add(entry.name + ": layer=" + br.Layer + " expected=" + expectedLayer);

                    if (string.Equals(expectedLayer, "E-DEN", StringComparison.OrdinalIgnoreCase))
                    {
                        var lrec = (LayerTableRecord)tr.GetObject(br.LayerId, OpenMode.ForRead);
                        if (lrec.LineWeight == LineWeight.LineWeight013)
                            errors.Add("E-DEN layer unexpectedly has 0.13mm");
                    }

                    var mark = LibraryCad.ReadMarker(tr, btr);
                    if (mark == null || mark.Length != 7 || !mark[6].StartsWith("L012_CATEGORY_BYLAYER_V1|", StringComparison.Ordinal) || !mark[6].Contains("+BLOCK013_049"))
                        errors.Add(entry.name + ": invalid marker[6]=" + (mark != null && mark.Length > 6 ? mark[6] : "null"));

                    CheckRef013(tr, db, refId, "STD:" + entry.name, true, errors);
                    tr.Commit();
                }
            }

            // 2. Test HTKT fallback path (HtktSymbol077.Insert -> HtktLayer096.Style -> LibraryCad06.Insert) across all 6 HTKT groups
            string[] htktSamples = {
                "Cot den don 8M",
                "Den led pha",
                "Tu \u0110KCS",
                "Tram Bien Ap Kiosk",
                "Cot dien HT-TT",
                "HTKT-BE-CAP-TT-2DAN"
            };
            double hx = 0;
            foreach (var hname in htktSamples)
            {
                var entry = cat.entries.FirstOrDefault(e => string.Equals(e.name, hname, StringComparison.OrdinalIgnoreCase));
                if (entry == null)
                {
                    errors.Add("HTKT sample not found: " + hname);
                    continue;
                }
                ObjectId refId = HtktSymbol077.Insert(db, entry, new Point3d(hx, 10000, 0), 1.0, libRoot);
                htktFallbackTested++;
                hx += 5000.0;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var br = (BlockReference)tr.GetObject(refId, OpenMode.ForRead);
                    if (!br.Layer.StartsWith("E-HTKT-", StringComparison.OrdinalIgnoreCase))
                        errors.Add("HTKT fallback " + hname + ": layer=" + br.Layer);
                    var lrec = (LayerTableRecord)tr.GetObject(br.LayerId, OpenMode.ForRead);
                    if (lrec.LineWeight != LineWeight.LineWeight018)
                        errors.Add("HTKT fallback layer " + br.Layer + " lw=" + lrec.LineWeight + " expected LineWeight018");
                    CheckRef013(tr, db, refId, "HTKT_FB:" + hname, false, errors);
                    tr.Commit();
                }
            }

            // 3. Test non-reuse of old ByLayer / 0.18mm definitions (StandardsCad012)
            var ctEntry = cat.entries.First(e => e.name == "E-CT-1");
            string oldSig = Standards012.BlockSignature + "|E-CT|" + Standards012.Profile + "+BLOCK018_096";
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                string rootCode = Identity015.BlockCode(ctEntry);
                var oldBtr = (BlockTableRecord)tr.GetObject(bt[rootCode], OpenMode.ForWrite);
                var dict = (DBDictionary)tr.GetObject(oldBtr.ExtensionDictionary, OpenMode.ForWrite);
                var xr = (Xrecord)tr.GetObject(dict.GetAt(LibraryCad.Marker), OpenMode.ForWrite);
                var tv = xr.Data.AsArray();
                tv[6] = new TypedValue((int)DxfCode.Text, oldSig);
                xr.Data = new ResultBuffer(tv);
                foreach (ObjectId eid in oldBtr)
                {
                    var ent = tr.GetObject(eid, OpenMode.ForWrite) as Entity;
                    if (ent != null) ent.LineWeight = LineWeight.ByLayer;
                }
                tr.Commit();
            }
            var reuseNotes = new List<string>();
            StdReport012 rep2;
            var reinsertId = StandardsCad012.InsertAtomic(db, libRoot, ctEntry, new Point3d(0, 20000, 0), 1.0, 0.0, reuseNotes, null, out rep2);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var br = (BlockReference)tr.GetObject(reinsertId, OpenMode.ForRead);
                var btr = (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);
                if (btr.Name == Identity015.BlockCode(ctEntry))
                    errors.Add("Reused old ByLayer/0.18mm definition " + btr.Name + " instead of creating new!");
                CheckRef013(tr, db, reinsertId, "REINSERT_NO_REUSE:" + btr.Name, true, errors);
                tr.Commit();
            }

            // 4. Test non-reuse of old 0.18mm HTKT fallback definition
            var htktEntry = cat.entries.First(e => e.name == "HTKT-BE-CAP-TT-2DAN");
            string htktRootName = Identity015.BlockCode(htktEntry);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                // Find the HTKT fallback definition (may be _2 if STD already took base name)
                foreach (ObjectId bid in bt)
                {
                    var btr = (BlockTableRecord)tr.GetObject(bid, OpenMode.ForWrite);
                    var mark = LibraryCad.ReadMarker(tr, btr);
                    if (mark != null && mark.Length == 7 && mark[0] == htktEntry.id && mark[6].StartsWith("HTKT_LAYER096_V1|", StringComparison.Ordinal))
                    {
                        foreach (ObjectId eid in btr)
                        {
                            var ent = tr.GetObject(eid, OpenMode.ForWrite) as Entity;
                            if (ent != null) ent.LineWeight = LineWeight.LineWeight018;
                        }
                        break;
                    }
                }
                tr.Commit();
            }
            var htktReinsertId = HtktSymbol077.Insert(db, htktEntry, new Point3d(5000, 20000, 0), 1.0, libRoot);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CheckRef013(tr, db, htktReinsertId, "HTKT_REINSERT_NO_REUSE", false, errors);
                tr.Commit();
            }

            ed.WriteMessage("\n[TASK0049_SUMMARY] stdTested=" + stdTested + " stdSkippedNonMm=" + stdSkippedNonMm + " htktFallbackTested=" + htktFallbackTested + " errors=" + errors.Count);
            foreach (var err in errors.Take(20))
                ed.WriteMessage("\n[TASK0049_ERR] " + err);
            if (errors.Count == 0)
                ed.WriteMessage("\n[TASK0049_PASS] ALL_013_CHECKS_PASSED");
        }

        [CommandMethod("TASK0049_UNDO_SETUP")]
        public void UndoSetup()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            var ed = doc.Editor;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                _preModelCount = ms.Cast<ObjectId>().Count();
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                _preBlockCount = bt.Cast<ObjectId>().Count();
                tr.Commit();
            }
            string libRoot = GetLibRoot();
            var cat = Library.Load(libRoot);
            var den = cat.entries.First(e => e.name == "E-DEN-OP-D172");
            var htkt = cat.entries.First(e => e.name == "Cot den don 8M");
            var notes = new List<string>();
            StdReport012 rep;
            StandardsCad012.InsertAtomic(db, libRoot, den, new Point3d(0, 0, 0), 1.0, 0.0, notes, null, out rep);
            HtktSymbol077.Insert(db, htkt, new Point3d(5000, 0, 0), 1.0, libRoot);
            ed.WriteMessage("\n[TASK0049_UNDO_SETUP] preModel=" + _preModelCount + " preBlock=" + _preBlockCount);
        }

        [CommandMethod("TASK0049_UNDO_CHECK")]
        public void UndoCheck()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            var ed = doc.Editor;
            int postModel, postBlock;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                postModel = ms.Cast<ObjectId>().Count();
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                postBlock = bt.Cast<ObjectId>().Count();
                tr.Commit();
            }
            bool ok = (postModel == _preModelCount && postBlock == _preBlockCount);
            ed.WriteMessage("\n[TASK0049_UNDO_CHECK] pre=(" + _preModelCount + "," + _preBlockCount + ") post=(" + postModel + "," + postBlock + ") ok=" + ok);
        }
    }
}
