using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices.Core;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Tvxd.Meps;

public static class VerifyHtkt042 {
    static void Print(string text){Application.DocumentManager.MdiActiveDocument.Editor.WriteMessage("\n"+text);}
    [CommandMethod("VERIFY_HTKT_042")]
    public static void Run(){
        var previous=HostApplicationServices.WorkingDatabase;
        try{
            var rows=Standards012.Layers();
            if(rows.Count!=49 || Standards012.Layer("E-COT").weight!=18 || Standards012.Layer("E-BECAP").weight!=15)
                throw new InvalidOperationException("Expected 49 layers, including E-COT and E-BECAP");
            string path=Environment.GetEnvironmentVariable("TVXD_HTKT_LIBRARY");
            var entries=Library.Load(path).entries.Where(e=>e.category.StartsWith("HTKT",StringComparison.Ordinal)).ToArray();
            if(entries.Length!=51)throw new InvalidOperationException("Expected 51 HTKT entries");
            int pass=0,fail=0;
            foreach(var unit in new[]{UnitsValue.Millimeters,UnitsValue.Meters}){
                foreach(var e in entries){
                    try{
                        using(var db=new Database(true,true)){
                            try{
                                HostApplicationServices.WorkingDatabase=db;
                                db.DisableUndoRecording(false);
                                db.Insunits=unit;
                                StdReport012 report;
                                var scale=UnitsConverter.GetConversionFactor((UnitsValue)e.insunits,unit);
                                var method=typeof(HtktSymbol077).GetMethod("ProfilePlacementScale",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
                                double buttonScale=(double)method.Invoke(null,new object[]{db,e});
                                if(Math.Abs(scale-buttonScale)>1e-10) throw new InvalidOperationException("Button scale does not match the DWG units");
                                var dedicated=HtktSymbol077.Insert(db,e,new Point3d(100,200,0),buttonScale,path);
                                var id=StandardsCad012.InsertAtomic(db,path,e,Point3d.Origin,scale,0,new List<string>(),null,out report);
                                using(var tr=db.TransactionManager.StartOpenCloseTransaction()){
                                    var br=(BlockReference)tr.GetObject(id,OpenMode.ForRead);
                                    var fromHtkt=(BlockReference)tr.GetObject(dedicated,OpenMode.ForRead);
                                    if(fromHtkt.Layer!=br.Layer || fromHtkt.BlockTableRecord!=br.BlockTableRecord) throw new InvalidOperationException("HTKT button did not use the same standard placement");
                                    string target=Standards012.LayerFor(e.category);
                                    if(br.Layer!=target || br.GeometricExtents.MaxPoint.DistanceTo(br.GeometricExtents.MinPoint)<=0)
                                        throw new InvalidOperationException("Insertion produced the wrong layer or empty shape");
                                    var l=(LayerTableRecord)tr.GetObject(br.LayerId,OpenMode.ForRead);
                                    var spec=Standards012.Layer(target);
                                    var lt=(LinetypeTableRecord)tr.GetObject(l.LinetypeObjectId,OpenMode.ForRead);
                                    if(lt.Name!=spec.linetype || l.Color.ColorIndex!=spec.aci || (int)l.LineWeight!=spec.weight || l.IsPlottable!=spec.plot)
                                        throw new InvalidOperationException("Layer settings differ from the profile");
                                }
                                pass++;
                            }finally{HostApplicationServices.WorkingDatabase=previous;}
                        }
                    }catch(System.Exception ex){
                        fail++;
                        Print("HTKT_CASE_FAIL "+unit+" "+e.id+" "+e.name+" "+ex.GetBaseException().Message);
                    }
                }
            }
            Print("HTKT_TEST_SUMMARY pass="+pass+" fail="+fail+" profile="+rows.Count);
        }catch(System.Exception ex){Print("HTKT_RUN_FAIL "+ex);}
        finally{HostApplicationServices.WorkingDatabase=previous;}
    }
}
