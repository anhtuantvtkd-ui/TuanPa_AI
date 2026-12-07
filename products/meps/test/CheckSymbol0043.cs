using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices.Core;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Tvxd.Meps;

public static class CheckSymbol0043 {
    static string LibraryPath {get{return Environment.GetEnvironmentVariable("TVXD_LIB0043");}}
    static void Report(string line){Application.DocumentManager.MdiActiveDocument.Editor.WriteMessage("\n"+line);}
    static readonly string[] Ids={"4876610c1341","f65a893c6c57","9c043d660b2e","8a309af77ca7","2190d790a34a","a57d1e8749a0"};

    static IEnumerable<Entity> Entities(Transaction tr,ObjectId def,HashSet<ObjectId> seen) {
        if(!seen.Add(def)) yield break;
        foreach(ObjectId id in (BlockTableRecord)tr.GetObject(def,OpenMode.ForRead)) {
            var ent=tr.GetObject(id,OpenMode.ForRead) as Entity;
            if(ent==null)continue;
            yield return ent;
            var child=ent as BlockReference;
            if(child!=null)foreach(var nested in Entities(tr,child.BlockTableRecord,seen))yield return nested;
        }
    }

    static ObjectId placed;
    [CommandMethod("SYMBOL0043_INSERT_UNDO")]
    public static void InsertForUndo() {
        var db=Application.DocumentManager.MdiActiveDocument.Database;
        var e=Library.Load(LibraryPath).entries.Single(x=>x.id=="9c043d660b2e");
        placed=HtktSymbol077.Insert(db,e,Point3d.Origin,UnitsConverter.GetConversionFactor((UnitsValue)e.insunits,db.Insunits),LibraryPath);
        Report("SYMBOL0043_UNDO_PLACED "+placed.Handle);
    }

    [CommandMethod("SYMBOL0043_CHECK_UNDO")]
    public static void CheckUndo() {
        if(!placed.IsNull && (placed.IsErased || !placed.IsValid)) Report("SYMBOL0043_UNDO_PASS");
        else Report("SYMBOL0043_UNDO_FAIL");
    }

    [CommandMethod("VERIFY_SYMBOL_0043")]
    public static void Verify(){
        var previous=HostApplicationServices.WorkingDatabase;
        try{
            var entries=Library.Load(LibraryPath).entries;
            int passed=0;
            foreach(var key in Ids) using(var db=new Database(true,true)){
                var entry=entries.Single(x=>x.id==key);
                try{
                    HostApplicationServices.WorkingDatabase=db;
                    db.DisableUndoRecording(false);
                    db.Insunits=UnitsValue.Millimeters;
                    var scale=UnitsConverter.GetConversionFactor((UnitsValue)entry.insunits,db.Insunits);
                    var id=HtktSymbol077.Insert(db,entry,Point3d.Origin,scale,LibraryPath);
                    int fills, solidFills;
                    using(var tr=db.TransactionManager.StartOpenCloseTransaction()){
                        var br=(BlockReference)tr.GetObject(id,OpenMode.ForRead);
                        var all=Entities(tr,br.BlockTableRecord,new HashSet<ObjectId>()).ToArray();
                        var attr=br.AttributeCollection.Count;
                        var text=all.Count(e=>e is DBText || e is MText);
                        var table=all.Count(e=>HtktSymbol077.IsTagPanel(e));
                        fills=all.Count(e=>e is Hatch || e is Solid || e is Wipeout);
                        solidFills=all.Count(e=>e is Solid || (e is Hatch && ((Hatch)e).IsSolidFill));
                        if(attr!=0||text!=0||table!=0)throw new InvalidOperationException("Unexpected text="+text+" table="+table+" attr="+attr);
                        if(key=="9c043d660b2e"&&solidFills==0)throw new InvalidOperationException("Low-voltage pole fill lost");
                    }
                    string tag="unknown";
                    try{
                        var values=HtktPanel080.Values(db,id,LibraryPath);
                        foreach(var field in values.Keys.ToArray())
                            if(String.IsNullOrWhiteSpace(values[field])) values[field]="MEPS-QA";
                        HtktPanel080.Apply(db,id,values,LibraryPath);
                        var actual=HtktPanel080.Values(db,id,LibraryPath);
                        if(values.Any(pair=>!actual.ContainsKey(pair.Key)||pair.Value!=actual[pair.Key]))
                            throw new InvalidOperationException("Label values did not round-trip");
                        tag="applied";
                    }catch(System.Exception ex){
                        if(key!="4876610c1341" || !ex.GetBaseException().Message.StartsWith("Thiếu mẫu bảng nhãn gốc", StringComparison.Ordinal)) throw;
                        tag="no-source-panel";
                    }
                    passed++;
                    Report("SYMBOL0043_CASE "+key+" fills="+fills+" solidFills="+solidFills+" tag="+tag);
                }catch(System.Exception ex){Report("SYMBOL0043_FAIL "+key+" "+ex.GetBaseException().Message);}
                finally{HostApplicationServices.WorkingDatabase=previous;}
            }
            Report("SYMBOL0043_TOTAL "+passed+"/"+Ids.Length);
        }catch(System.Exception e){Report("SYMBOL0043_FAILURE "+e);}
        finally{HostApplicationServices.WorkingDatabase=previous;}
    }
}
