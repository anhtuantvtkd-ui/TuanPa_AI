using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.ApplicationServices.Core;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Tvxd.Meps;

public static class TestZoneRepair042
{
    static MethodInfo find = typeof(BdgklZones042).Assembly.GetType("Tvxd.Meps.BdgklXrefRegions042").GetMethod("FindWithGuides", BindingFlags.Static | BindingFlags.NonPublic);
    static Point3d P(double x,double y) { return new Point3d(x,y,0); }
    static void Require(bool condition,string message) { if(!condition) throw new InvalidOperationException(message); }
    static string[] Run(Database db, ObjectId source, Extents3d bounds, params Point3d[] guides)
    {
        var records=(IEnumerable)find.Invoke(null,new object[]{db,source,bounds,1000.0,guides});
        return records.Cast<object>().Select(item => {
            using((IDisposable)item) {
                var name=(string)item.GetType().GetField("Name").GetValue(item);
                var outline=(Polyline)item.GetType().GetField("Outline").GetValue(item);
                return outline==null ? null : (name ?? "");
            }
        }).Where(name=>name!=null).ToArray();
    }

    [CommandMethod("TEST_V36_ZONE_REPAIR")]
    public static void Check()
    {
        var ed=Application.DocumentManager.MdiActiveDocument.Editor;
        try {
            using(var db=new Database(true,true)) {
                using(var tr=db.TransactionManager.StartTransaction()) {
                    var lt=(LayerTable)tr.GetObject(db.LayerTableId,OpenMode.ForWrite);
                    var wall=new LayerTableRecord { Name="A-WALL" };
                    lt.Add(wall); tr.AddNewlyCreatedDBObject(wall,true);
                    var model=(BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);
                    var points=new[]{P(1500,0),P(0,0),P(0,3000),P(4000,3000),P(4000,0),P(2500,0)};
                    for(int i=1;i<points.Length;i++) {
                        var line=new Line(points[i-1],points[i]);
                        model.AppendEntity(line); tr.AddNewlyCreatedDBObject(line,true); line.LayerId=wall.ObjectId;
                    }
                    tr.Commit();
                }
                var ext=new Extents3d(P(-400,-400),P(4500,3500));
                Require(Run(db,ObjectId.Null,ext).Length==0,"Open gap was incorrectly closed");
                Require(Run(db,ObjectId.Null,ext,P(1500,0),P(2500,0)).Length==1,"Guide failed to close the test zone");
                Require(Run(db,ObjectId.Null,ext).Length==0,"Guide persisted into the database");
                ed.WriteMessage("\nV36_GUIDE_PASS");
                ObjectId placementId;
                using(var tr=db.TransactionManager.StartTransaction()) {
                    var layers=(LayerTable)tr.GetObject(db.LayerTableId,OpenMode.ForRead);
                    var blocks=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForWrite);
                    var definition=new BlockTableRecord { Name="ARCH_SOURCE" };
                    blocks.Add(definition); tr.AddNewlyCreatedDBObject(definition,true);
                    var points=new[]{P(0,0),P(4000,0),P(4000,3000),P(0,3000),P(0,0)};
                    for(int i=1;i<points.Length;i++) {
                        var line=new Line(points[i-1],points[i]);
                        definition.AppendEntity(line); tr.AddNewlyCreatedDBObject(line,true);
                    }
                    var model=(BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);
                    var placement=new BlockReference(P(6000,0),definition.ObjectId);
                    placementId=model.AppendEntity(placement); tr.AddNewlyCreatedDBObject(placement,true);
                    placement.LayerId=layers["A-WALL"];
                    tr.Commit();
                }
                Require(Run(db,placementId,new Extents3d(P(5600,-400),P(10400,3400))).Length==1,"Layer 0 did not inherit the selected placement layer");
                ed.WriteMessage("\nV36_INHERITED_LAYER_PASS");
            }
        } catch(System.Exception e) {ed.WriteMessage("\nV36_TEST_FAIL "+e.GetBaseException().Message);}
    }
}
