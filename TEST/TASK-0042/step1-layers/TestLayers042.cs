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
[assembly: CommandClass(typeof(TestLayers042))]
public static class TestLayers042
{
    const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;

    static void Assert(bool condition, string text)
    {
        if (!condition) throw new InvalidOperationException(text);
    }

    static void AddLayer(LayerTable layers, Transaction tr, string name)
    {
        var layer = new LayerTableRecord { Name = name };
        layers.Add(layer);
        tr.AddNewlyCreatedDBObject(layer, true);
    }

    static void AddLine(BlockTableRecord model, Transaction tr, string layer, double x1, double y1, double x2, double y2)
    {
        using (var l = new Line(new Point3d(x1, y1, 0), new Point3d(x2, y2, 0)))
        {
            var table=(LayerTable)tr.GetObject(model.Database.LayerTableId, OpenMode.ForRead);
            l.LayerId = table[layer];
            model.AppendEntity(l);
            tr.AddNewlyCreatedDBObject(l, true);
        }
    }

    [CommandMethod("TEST_BKL_LAYER_PROFILE_042")]
    public static void Run()
    {
        var ed = Application.DocumentManager.MdiActiveDocument.Editor;
        var assembly = typeof(BdgklZones042).Assembly;
        var config = assembly.GetType("Tvxd.Meps.BdgklXrefLayers042", true);
        var find = assembly.GetType("Tvxd.Meps.BdgklXrefRegions042", true).GetMethod("Find", Static);
        string scratch = Environment.GetEnvironmentVariable("MEPS_PROFILE_FIXTURE");
        try
        {
            using (var db = new Database(true, true))
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var read = config.GetMethod("Read", Static).Invoke(null, new object[] { db, tr });
                    var defaults = (HashSet<string>)config.GetField("Boundaries", Instance).GetValue(read);
                    Assert(defaults.Contains("A-WALL") && !defaults.Contains("CAT"), "Default profile");
                    var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
                    foreach (var layer in new[] {"PLAN$0$CAT","PLAN$0$KT-CUA","PLAN$0$TEXT","E-DAY-PVC-1P5","OTHER$0$CAT"})
                        AddLayer(lt, tr, layer);
                    var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    AddLine(model,tr,"PLAN$0$CAT",100,100,4100,100);
                    AddLine(model,tr,"PLAN$0$CAT",4100,100,4100,3100);
                    AddLine(model,tr,"PLAN$0$CAT",4100,3100,100,3100);
                    AddLine(model,tr,"PLAN$0$KT-CUA",100,3100,100,100);
                    AddLine(model,tr,"E-DAY-PVC-1P5",2200,100,2200,3100);
                    AddLine(model,tr,"OTHER$0$CAT",2000,100,2000,3100);
                    using(var name=new DBText())
                    {
                        name.SetDatabaseDefaults(db);
                        name.LayerId=lt["PLAN$0$TEXT"];
                        name.Height=100;
                        name.Position=new Point3d(900,1000,0);
                        name.TextString="WC 01";
                        model.AppendEntity(name);
                        tr.AddNewlyCreatedDBObject(name,true);
                    }
                    object profile=Activator.CreateInstance(config,Instance,null,
                        new object[]{new[]{"PLAN$0$CAT","PLAN$0$KT-CUA"},new[]{"PLAN$0$TEXT"},false},null);
                    config.GetMethod("Save",Instance).Invoke(profile,new object[]{db,tr});
                    tr.Commit();
                }
                db.SaveAs(scratch,DwgVersion.Current);
            }

            using (var db = new Database(false,true))
            {
                db.ReadDwgFile(scratch, FileOpenMode.OpenForReadAndAllShare, false, null);
                db.CloseInput(true);
                using (var tr=db.TransactionManager.StartOpenCloseTransaction())
                {
                    var p=config.GetMethod("Read",Static).Invoke(null,new object[]{db,tr});
                    Assert(((HashSet<string>)config.GetField("Boundaries",Instance).GetValue(p)).SetEquals(new[]{"PLAN$0$CAT","PLAN$0$KT-CUA"}),"Saved walls and doors");
                    Assert(((HashSet<string>)config.GetField("Labels",Instance).GetValue(p)).SetEquals(new[]{"PLAN$0$TEXT"}),"Saved labels");
                }
                var rows=(IList)find.Invoke(null,new object[]{db,ObjectId.Null,
                    new Extents3d(Point3d.Origin,new Point3d(4500,3500,0)),1000.0});
                try
                {
                    Assert(rows.Count==1,"Wire layer must not split the region; door layer must close it.");
                    var row=rows[0];
                    Assert((string)row.GetType().GetField("Name").GetValue(row)=="WC 01","Configured text layer must label the region");
                    Assert(row.GetType().GetField("Outline").GetValue(row) is Polyline,"Saved profile must produce one closed outline.");
                }
                finally { foreach (IDisposable item in rows) item.Dispose(); }
            }

            using (var other = new Database(true,true))
            using (var tr=other.TransactionManager.StartOpenCloseTransaction())
            {
                var p=config.GetMethod("Read",Static).Invoke(null,new object[]{other,tr});
                Assert(((HashSet<string>)config.GetField("Boundaries",Instance).GetValue(p)).Contains("A-WALL"),"Drawing profiles must remain independent.");
            }
            ed.WriteMessage("\nBKL_LAYER_PROFILE_042_PASS\n");
        }
        catch (System.Exception ex) { ed.WriteMessage("\nBKL_LAYER_PROFILE_042_FAIL " + ex + "\n"); }
    }
}
