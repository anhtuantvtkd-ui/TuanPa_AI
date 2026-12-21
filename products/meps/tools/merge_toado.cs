using System;
using System.IO;
using System.Text;
using Tvxd.Meps;

class MergeMeps {
    static string IlText(string value) {
        return "bytearray (" + BitConverter.ToString(Encoding.Unicode.GetBytes(value)).Replace("-", " ") + ")";
    }

    static void WriteHtktCategories(TextWriter writer) {
        for (int i = 0; i < HtktStandards042.Categories.Length; i++) {
            var category = HtktStandards042.Categories[i];
            writer.WriteLine("    dup");
            writer.WriteLine("    ldc.i4 " + (11 + i));
            writer.WriteLine("    ldc.i4.2");
            writer.WriteLine("    newarr [mscorlib]System.String");
            for (int column = 0; column < category.Length; column++) {
                writer.WriteLine("    dup");
                writer.WriteLine("    ldc.i4 " + column);
                writer.WriteLine("    ldstr " + IlText(category[column]));
                writer.WriteLine("    stelem.ref");
            }
            writer.WriteLine("    stelem.ref");
        }
    }

    static void WriteHtktLayers(TextWriter writer) {
        for (int i = 0; i < HtktStandards042.Names.Length; i++) {
            writer.WriteLine("    ldloc.0");
            writer.WriteLine("    newobj instance void Tvxd.Meps.StdLayer012::.ctor()");
            string[] fields = { "name", "description", "linetype", "provenance" };
            string[] values = { HtktStandards042.Names[i], HtktStandards042.Descriptions[i], "Continuous", HtktStandards042.Provenance[i] };
            for (int f = 0; f < fields.Length; f++) {
                writer.WriteLine("    dup");
                writer.WriteLine("    ldstr " + IlText(values[f]));
                writer.WriteLine("    stfld string Tvxd.Meps.StdLayer012::" + fields[f]);
            }
            writer.WriteLine("    dup\n    ldc.i4.3\n    stfld int32 Tvxd.Meps.StdLayer012::sourceAci");
            writer.WriteLine("    dup\n    ldc.i4.3\n    stfld int32 Tvxd.Meps.StdLayer012::aci");
            writer.WriteLine("    dup\n    ldc.i4 " + HtktStandards042.Weights[i] + "\n    stfld int32 Tvxd.Meps.StdLayer012::weight");
            writer.WriteLine("    dup\n    ldc.i4.1\n    stfld bool Tvxd.Meps.StdLayer012::plot");
            writer.WriteLine("    callvirt instance void class [mscorlib]System.Collections.Generic.List`1<class Tvxd.Meps.StdLayer012>::Add(!0)");
        }
    }

    static void Main() {
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        string toadoPartPath = Path.Combine(baseDir, "ToadoPart.il");
        string vietchuPartPath = Path.Combine(baseDir, "VietchuPart.il");
        string tagSeqPartPath = Path.Combine(baseDir, "TagSeqPart.il");
        string modernThemePartPath = Path.Combine(baseDir, "ModernThemeEngine.il");
        string htktWirePartPath = Path.Combine(baseDir, "HtktWireFix027.il");
        string mepsOrigPath = Path.Combine(baseDir, @"base\meps_orig.il");
        if (!File.Exists(mepsOrigPath)) mepsOrigPath = Path.Combine(baseDir, "meps_orig.il");
        string mepsFinalPath = Path.Combine(baseDir, "meps_final.il");

        Console.WriteLine("Reading ToadoPart.il from: " + toadoPartPath);
        var toadoLines = File.ReadAllLines(toadoPartPath);
        int startToado = -1;
        for (int i = 0; i < toadoLines.Length; i++) {
            if (toadoLines[i].StartsWith(".class ") && toadoLines[i].Contains("Tvxd.Meps.ToadoSettings")) {
                startToado = i;
                break;
            }
        }
        var newToadoSection = new StringBuilder();
        if (startToado >= 0) {
            for (int i = startToado; i < toadoLines.Length; i++) {
                newToadoSection.AppendLine(toadoLines[i]);
            }
            Console.WriteLine("Toado section extracted: " + (toadoLines.Length - startToado) + " lines.");
        }

        Console.WriteLine("Reading VietchuPart.il from: " + vietchuPartPath);
        var vietchuLines = File.ReadAllLines(vietchuPartPath);
        int startVietchu = -1;
        for (int i = 0; i < vietchuLines.Length; i++) {
            if (vietchuLines[i].StartsWith(".class ") && vietchuLines[i].Contains("Tvxd.Meps.TextWrite110")) {
                startVietchu = i;
                break;
            }
        }
        var newVietchuSection = new StringBuilder();
        if (startVietchu >= 0) {
            for (int i = startVietchu; i < vietchuLines.Length; i++) {
                newVietchuSection.AppendLine(vietchuLines[i]);
            }
            Console.WriteLine("Vietchu section extracted: " + (vietchuLines.Length - startVietchu) + " lines.");
        }

        Console.WriteLine("Reading TagSeqPart.il from: " + tagSeqPartPath);
        var tagSeqLines = File.ReadAllLines(tagSeqPartPath);
        int startTagSeq = -1;
        for (int i = 0; i < tagSeqLines.Length; i++) {
            if (tagSeqLines[i].StartsWith(".class ") && tagSeqLines[i].Contains("Tvxd.Meps.TagSeqDir073")) {
                startTagSeq = i;
                break;
            }
        }
        var newTagSeqSection = new StringBuilder();
        if (startTagSeq >= 0) {
            for (int i = startTagSeq; i < tagSeqLines.Length; i++) {
                newTagSeqSection.AppendLine(tagSeqLines[i]);
            }
            Console.WriteLine("TagSeq section extracted: " + (tagSeqLines.Length - startTagSeq) + " lines.");
        }

        Console.WriteLine("Reading ModernThemeEngine.il from: " + modernThemePartPath);
        var modernThemeLines = File.Exists(modernThemePartPath) ? File.ReadAllLines(modernThemePartPath) : new string[0];
        int startModernTheme = -1;
        for (int i = 0; i < modernThemeLines.Length; i++) {
            if (modernThemeLines[i].StartsWith(".class ") && modernThemeLines[i].Contains("Tvxd.Meps.ModernThemeEngine")) {
                startModernTheme = i;
                break;
            }
        }
        var newModernThemeSection = new StringBuilder();
        if (startModernTheme >= 0) {
            for (int i = startModernTheme; i < modernThemeLines.Length; i++) {
                if (modernThemeLines[i].StartsWith("// =============================================================")) break;
                newModernThemeSection.AppendLine(modernThemeLines[i]);
            }
            Console.WriteLine("ModernThemeEngine section extracted: " + (modernThemeLines.Length - startModernTheme) + " lines.");
        }

        var newHtktWireSection = new StringBuilder();
        if (File.Exists(htktWirePartPath)) {
            var hwLines = File.ReadAllLines(htktWirePartPath);
            int startHw = -1;
            for (int i = 0; i < hwLines.Length; i++) {
                if (hwLines[i].StartsWith(".class ") && hwLines[i].Contains("Tvxd.Meps.HtktWireFix027")) {
                    startHw = i;
                    break;
                }
            }
            if (startHw >= 0) {
                for (int i = startHw; i < hwLines.Length; i++) {
                    newHtktWireSection.AppendLine(hwLines[i]);
                }
                Console.WriteLine("HtktWireFix027 section extracted: " + (hwLines.Length - startHw) + " lines.");
            }
        }

        var bdgklLines = File.ReadAllLines(Path.Combine(baseDir, "BdgklInputTab.il"));
        int bdgklClass = Array.FindIndex(bdgklLines, line => line.StartsWith(".class "));
        int bdgklAssembly = Array.FindIndex(bdgklLines, line => line.StartsWith(".assembly BdgklInputTab"));
        if (bdgklClass < 0 || bdgklAssembly < 0)
            throw new InvalidDataException("BDGKL IL assembly or classes missing.");
        var bdgklCommandAttrs = new System.Collections.Generic.List<string>();
        int searchAttr = bdgklAssembly;
        while (searchAttr < bdgklClass) {
            int attrStart = Array.FindIndex(bdgklLines, searchAttr, bdgklClass - searchAttr, line => line.Contains("CommandClassAttribute"));
            if (attrStart < 0) break;
            int attrEnd = attrStart;
            while (attrEnd < bdgklClass && !bdgklLines[attrEnd].Split(new[] { "//" }, StringSplitOptions.None)[0].Contains(" )"))
                attrEnd++;
            for (int i = attrStart; i <= attrEnd; i++)
                bdgklCommandAttrs.Add(bdgklLines[i].Replace("[TVXD.Meps]Tvxd.Meps.", "Tvxd.Meps."));
            searchAttr = attrEnd + 1;
        }
        if (bdgklCommandAttrs.Count == 0)
            throw new InvalidDataException("BDGKL command registration missing.");

        var extraAssemblyExterns = new StringBuilder();
        var knownExterns = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal) {
            "mscorlib", "System.Windows.Forms", "Acdbmgd", "accoremgd", "System", "System.Core",
            "System.Drawing", "System.Web.Extensions", "System.IO.Compression", "System.Xml",
            "Meps.SheetSet.Interop", "Acmgd", "Microsoft.CSharp", "WindowsBase", "TVXD.Meps"
        };
        for (int i = 0; i < bdgklAssembly; i++) {
            string trimmed = bdgklLines[i].Trim();
            if (trimmed.StartsWith(".assembly extern ", StringComparison.Ordinal)) {
                string asmName = trimmed.Substring(".assembly extern ".Length).Trim().Trim('\'');
                int braceEnd = i;
                while (braceEnd < bdgklAssembly && !bdgklLines[braceEnd].Trim().StartsWith("}", StringComparison.Ordinal))
                    braceEnd++;
                if (!knownExterns.Contains(asmName)) {
                    knownExterns.Add(asmName);
                    for (int k = i; k <= braceEnd; k++)
                        extraAssemblyExterns.AppendLine(bdgklLines[k]);
                }
                i = braceEnd;
            }
        }

        // Byte replacements for Palette uppercase title and button name
        // 1. "Triển khai và thống kê" -> "TRIỂN KHAI VÀ THỐNG KÊ"
        string origTitle1 = "54 00 72 00 69 00 C3 1E 6E 00 20 00 6B 00 68 00";
        string newTitle1 =  "54 00 52 00 49 00 C2 1E 4E 00 20 00 4B 00 48 00";
        string origTitle2 = "61 00 69 00 20 00 76 00 E0 00 20 00 74 00 68 00";
        string newTitle2 =  "41 00 49 00 20 00 56 00 C0 00 20 00 54 00 48 00";
        string origTitle3 = "D1 1E 6E 00 67 00 20 00 6B 00 EA 00";
        string newTitle3 =  "D0 1E 4E 00 47 00 20 00 4B 00 CA 00";

        // 2. "VIẾT CHỮ" -> "GHI CHÚ MTEXT"
        string origBtnHex = "56 00 49 00 BE 1E 54 00 20 00 43 00 48 00 EE 1E";
        string newBtnHex =  "47 00 48 00 49 00 20 00 43 00 48 00 DA 00 20 00 4D 00 54 00 45 00 58 00 54 00";

        Console.WriteLine("Merging into base IL: " + mepsOrigPath);
        int replacedToado = 0;
        int replacedVietchu = 0;
        int replacedTagSeq = 0;
        int injectedModernTheme = 0;
        int hookedArrangeActions = 0;
        int replacedSectionHeight = 0;
        int replacedTitles = 0;
        int replacedButtons = 0;
        int nanCount = 0;
        int infCount = 0;
        int patchedRouteStatsCommands = 0;
        int patchedHtktLayer = 0;
        int patchedHtktKnown = 0;
        int patchedName095 = 0;
        bool insideName095 = false;
        int patchedWireEnsure = 0;
        int patchedWireCheck = 0;
        int patchedWireStyle = 0;
        int patchedWireProjectXY = 0;
        int patchedLightGridAxis = 0;
        int patchedLightGridMarginDefault = 0;
        int patchedLightGridPickBtn = 0;
        int patchedBdgklTab = 0;
        int patchedFloorsUiTab = 0;
        int htktStandardHooks = 0;
        bool insideStandards = false;
        bool insideLibraryCad = false;
        int htktStyleHooks = 0;
        bool insideNormalizeSide = false;
        int htktEarthHooks = 0;
        bool insideStandardCad = false;
        bool insideNormalizeDelegate = false;
        bool insideStandardInsert = false;
        bool insideHtktPanel = false;
        bool insideHtktPanelApply = false;
        int htktSymbolOnlyHooks = 0;
        int htktPanelStyleHooks = 0;
        bool insideHtktPlacement = false;
        int htktPlacementHooks = 0;
        int htktScaleHooks = 0;
        bool insideHtktSymbol = false;

        using (var reader = new StreamReader(mepsOrigPath, Encoding.UTF8))
        using (var writer = new StreamWriter(mepsFinalPath, false, Encoding.UTF8)) {
            string line;
            bool skippingToado = false;
            bool skippingVietchu = false;
            bool skippingTagSeq = false;
            bool insideArrangeActions = false;
            bool afterToolbox106 = false;
            bool insideRouteStatsCctor = false;
            bool afterCdsInRouteStats = false;
            bool insideHtktLayerName = false;
            bool insideHtktKnown = false;
            bool insideEnsureType = false;
            bool insideWireCheckSettings = false;
            bool insideWireCatalogStyle = false;
            bool insideWireRoute018 = false;
            bool insideLightingPanel120 = false;
            bool insideLightGrid120Class = false;
            bool insideLightGridAxis = false;
            bool skippingLightGridAxisBody = false;

            bool previousLoadsPipeTab = false;
            // The method-end marker identifies the return at the end of the target constructor.
            string pendingReturn = null;
            bool insideFloorsUi = false;
            while ((line = reader.ReadLine()) != null) {
                if (line.StartsWith(".class ") && line.EndsWith(" Tvxd.Meps.HtktPanel080"))
                    insideHtktPanel = true;
                if (insideHtktPanel && line.Contains("void  Apply(class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database db,"))
                    insideHtktPanelApply = true;
                if (insideHtktPanelApply && line.Trim() == "IL_0397:  ldloc.s    V_5") {
                    // Only standard placements need the standard-colour reference;
                    // keep the existing equality check and the legacy style branch.
                    writer.WriteLine("    IL_0397: ldloc.3\n    brfalse PANEL_legacy_style");
                    writer.WriteLine("    ldloc.3\n    ldlen\n    conv.i4\n    ldc.i4.7\n    blt PANEL_legacy_style");
                    writer.WriteLine("    ldloc.3\n    ldc.i4.6\n    ldelem.ref\n    dup\n    brtrue.s PANEL_signature\n    pop\n    br PANEL_legacy_style");
                    writer.WriteLine("    PANEL_signature: ldstr \"L012_CATEGORY_BYLAYER_V1|\"\n    ldc.i4.4");
                    writer.WriteLine("    callvirt instance bool [mscorlib]System.String::StartsWith(string, valuetype [mscorlib]System.StringComparison)\n    brfalse PANEL_legacy_style");
                    writer.WriteLine("    ldloc.s V_19\n    ldloc.s V_21\n    ldloc.s V_8\n    ldfld string Tvxd.Meps.PanelSource094::root");
                    writer.WriteLine("    ldloc.0\n    ldfld string Tvxd.Meps.LibEntry::file\n    call string Tvxd.Meps.Library::SafePath(string, string)");
                    writer.WriteLine("    ldloc.0\n    ldfld string Tvxd.Meps.LibEntry::name\n    ldloc.0\n    ldfld string Tvxd.Meps.LibEntry::category");
                    writer.WriteLine("    call string Tvxd.Meps.Standards012::LayerFor(string)\n    call class Tvxd.Meps.StdLayer012 Tvxd.Meps.Standards012::Layer(string)");
                    writer.WriteLine("    newobj instance void class [mscorlib]System.Collections.Generic.List`1<string>::.ctor()\n    ldc.i4.1");
                    writer.WriteLine("    call void Tvxd.Meps.StandardsCad012::NormalizePlacement(class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database, valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.ObjectId, string, string, class Tvxd.Meps.StdLayer012, class [mscorlib]System.Collections.Generic.List`1<string>, bool)");
                    writer.WriteLine("    br IL_03ac\n    PANEL_legacy_style: ldloc.s V_5");
                    // The unchanged short jump immediately before this block used to
                    // land here; it still lands on the first instruction above.
                    htktPanelStyleHooks++;
                    continue;
                }
                if (line.Contains("end of method HtktPanel080::Apply")) insideHtktPanelApply = false;
                if (line.Contains("end of class Tvxd.Meps.HtktPanel080")) insideHtktPanel = false;
                if (line.StartsWith(".class ") && line.EndsWith(" Tvxd.Meps.StandardsCad012"))
                    insideStandardCad = true;
                if (insideStandardCad && line.Contains("'<InsertAtomic>b__32'(class"))
                    insideNormalizeDelegate = true;
                if (insideNormalizeDelegate && line.Contains("IL_0016:  call") && line.Contains("StandardsCad012::NormalizeSide(")) {
                    writer.WriteLine("    IL_0016: ldarg.0");
                    writer.WriteLine("    ldfld class Tvxd.Meps.LibEntry Tvxd.Meps.StandardsCad012/'<>c__DisplayClass35'::e");
                    writer.WriteLine("    call bool Tvxd.Meps.Htkt077::IsEntry(class Tvxd.Meps.LibEntry)");
                    writer.WriteLine("    call void Tvxd.Meps.StandardsCad012::NormalizePlacement(class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database, valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.ObjectId, string, string, class Tvxd.Meps.StdLayer012, class [mscorlib]System.Collections.Generic.List`1<string>, bool)");
                    while (!line.TrimEnd().EndsWith(")")) line = reader.ReadLine();
                    htktSymbolOnlyHooks++;
                    continue;
                }
                if (line.Contains("end of method '<>c__DisplayClass35'::'<InsertAtomic>b__32'"))
                    insideNormalizeDelegate = false;
                if (insideStandardCad && line.Contains("InsertAtomic(class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database db,"))
                    insideStandardInsert = true;
                if (insideStandardInsert && line.TrimStart().StartsWith(".maxstack"))
                    line = "    .maxstack 9";
                if (insideStandardInsert && line.Contains("IL_0240:  call") && line.Contains("LibraryCad06::Insert(")) {
                    writer.WriteLine("    IL_0240: ldarg.2");
                    writer.WriteLine("    call bool Tvxd.Meps.Htkt077::IsEntry(class Tvxd.Meps.LibEntry)");
                    writer.WriteLine("    call valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.ObjectId Tvxd.Meps.LibraryCad06::Insert(class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database, string, class Tvxd.Meps.LibEntry, valuetype [Acdbmgd]Autodesk.AutoCAD.Geometry.Point3d, float64, float64, class [mscorlib]System.Collections.Generic.List`1<string>, class Tvxd.Meps.LibraryCad06/LayerStyle012, bool)");
                    while (!line.TrimEnd().EndsWith(")")) line = reader.ReadLine();
                    htktSymbolOnlyHooks++;
                    continue;
                }
                if (line.Contains("end of method StandardsCad012::InsertAtomic")) insideStandardInsert = false;
                if (insideStandardCad && line.Contains("void  NormalizeSide(class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database side,")) {
                    line = line.Replace("NormalizeSide(", "NormalizePlacement(");
                    writer.WriteLine(line);
                    do {
                        line = reader.ReadLine();
                        writer.WriteLine(line.Replace(" notes) cil managed", " notes, bool symbolOnly) cil managed"));
                    } while (!line.Contains(" notes) cil managed"));
                    insideNormalizeSide = true;
                    htktSymbolOnlyHooks++;
                    continue;
                }
                if (insideNormalizeSide && line.Trim() == "IL_0209:  nop") {
                    // Apply the same filter to the owned reference database before
                    // verifying shapes. Detach uses the original source layer names.
                    writer.WriteLine("    IL_0209: ldarg.s symbolOnly");
                    writer.WriteLine("    brfalse.s IL_020a");
                    writer.WriteLine("    ldloc.s V_9\n    ldloc.s V_9\n    ldarg.3");
                    writer.WriteLine("    call valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.ObjectId Tvxd.Meps.StandardsCad012::FindDef(class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database, string)");
                    writer.WriteLine("    call void Tvxd.Meps.HtktSymbol077::Detach(class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database, valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.ObjectId)");
                    htktSymbolOnlyHooks++;
                    continue;
                }
                if (insideStandardCad && line.Contains("end of method StandardsCad012::NormalizeSide")) {
                    writer.WriteLine("  } // end of method StandardsCad012::NormalizePlacement");
                    writer.WriteLine("  .method public hidebysig static void NormalizeSide(class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database side, valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.ObjectId root, string file, string entryName, class Tvxd.Meps.StdLayer012 spec, class [mscorlib]System.Collections.Generic.List`1<string> notes) cil managed");
                    writer.WriteLine("  { .maxstack 7\n    ldarg.0\n    ldarg.1\n    ldarg.2\n    ldarg.3\n    ldarg.s spec\n    ldarg.s notes\n    ldc.i4.0");
                    writer.WriteLine("    call void Tvxd.Meps.StandardsCad012::NormalizePlacement(class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database, valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.ObjectId, string, string, class Tvxd.Meps.StdLayer012, class [mscorlib]System.Collections.Generic.List`1<string>, bool)");
                    writer.WriteLine("    ret\n  }");
                    insideNormalizeSide = false;
                    continue;
                }
                if (line.Contains("end of class Tvxd.Meps.StandardsCad012")) insideStandardCad = false;
                if (line.StartsWith(".class ") && line.EndsWith(" Tvxd.Meps.HtktSymbol077"))
                    insideHtktSymbol = true;
                if (insideHtktSymbol && line.Trim() == "IL_006d:  ldc.r8     1.") {
                    writer.WriteLine("    IL_006d: ldloc.1");
                    writer.WriteLine("    callvirt instance class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database [accoremgd]Autodesk.AutoCAD.ApplicationServices.Document::get_Database()");
                    writer.WriteLine("    ldloc.0");
                    writer.WriteLine("    call float64 Tvxd.Meps.HtktSymbol077::ProfilePlacementScale(class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database, class Tvxd.Meps.LibEntry)");
                    htktScaleHooks++;
                    continue;
                }
                if (line.Trim() == "} // end of class Tvxd.Meps.HtktSymbol077") {
                    writer.WriteLine("  .method assembly hidebysig static float64 ProfilePlacementScale(class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database db, class Tvxd.Meps.LibEntry entry) cil managed");
                    writer.WriteLine("  { .maxstack 2");
                    foreach (var pair in HtktStandards042.Categories) {
                        if (!pair[0].StartsWith("HTKT — ", StringComparison.Ordinal)) continue;
                        writer.WriteLine("    ldarg.1\n    ldfld string Tvxd.Meps.LibEntry::category");
                        writer.WriteLine("    ldstr " + IlText(pair[0]));
                        writer.WriteLine("    call bool [mscorlib]System.String::op_Equality(string, string)");
                        writer.WriteLine("    brtrue HTKT_scale_check");
                    }
                    writer.WriteLine("    br HTKT_scale_one");
                    writer.WriteLine("    HTKT_scale_check: ldarg.1\n    ldfld int32 Tvxd.Meps.LibEntry::insunits\n    brfalse.s HTKT_scale_one");
                    writer.WriteLine("    ldarg.0\n    callvirt instance valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.UnitsValue [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database::get_Insunits()\n    brfalse.s HTKT_scale_one");
                    writer.WriteLine("    ldarg.1\n    ldfld int32 Tvxd.Meps.LibEntry::insunits\n    ldarg.0");
                    writer.WriteLine("    callvirt instance valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.UnitsValue [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database::get_Insunits()");
                    writer.WriteLine("    call float64 [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.UnitsConverter::GetConversionFactor(valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.UnitsValue, valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.UnitsValue)");
                    writer.WriteLine("    ret\n    HTKT_scale_one: ldc.r8 1.0\n    ret\n  }");
                    insideHtktSymbol = false;
                }
                if (line.Contains("[opt] string libraryRoot) cil managed"))
                    insideHtktPlacement = true;
                if (insideHtktPlacement && line.Trim() == "bool V_4)")
                    line = line.Replace("bool V_4)", "bool V_4, class Tvxd.Meps.StdReport012 V_5)");
                if (insideHtktPlacement && line.Trim() == "IL_0018:  ldarg.0") {
                    // The seven approved categories also use the profile when placed
                    // with T-HTKT. Other families and the legend route stay independent.
                    writer.WriteLine("    IL_0018: nop");
                    foreach (var pair in HtktStandards042.Categories) {
                        if (!pair[0].StartsWith("HTKT — ", StringComparison.Ordinal)) continue;
                        writer.WriteLine("    ldarg.1\n    ldfld string Tvxd.Meps.LibEntry::category");
                        writer.WriteLine("    ldstr " + IlText(pair[0]));
                        writer.WriteLine("    call bool [mscorlib]System.String::op_Equality(string, string)");
                        writer.WriteLine("    brtrue HTKT_standard_placement");
                    }
                    writer.WriteLine("    br HTKT_legacy_placement");
                    writer.WriteLine("    HTKT_standard_placement: ldarg.0");
                    writer.WriteLine("    ldarg.s libraryRoot\n    dup\n    brtrue.s HTKT_standard_root");
                    writer.WriteLine("    pop\n    call string Tvxd.Meps.HtktSymbol077::get_Root()");
                    writer.WriteLine("    HTKT_standard_root: ldarg.1\n    ldarg.2\n    ldarg.3\n    ldc.r8 0.0\n    ldnull\n    ldnull\n    ldloca.s V_5");
                    writer.WriteLine("    call valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.ObjectId Tvxd.Meps.StandardsCad012::InsertAtomic(class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database, string, class Tvxd.Meps.LibEntry, valuetype [Acdbmgd]Autodesk.AutoCAD.Geometry.Point3d, float64, float64, class [mscorlib]System.Collections.Generic.List`1<string>, class [mscorlib]System.Action`2<class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Transaction, class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database>, class Tvxd.Meps.StdReport012&)");
                    writer.WriteLine("    ret\n    HTKT_legacy_placement: ldarg.0");
                    htktPlacementHooks++;
                    continue;
                }
                if (line.Contains("end of method HtktSymbol077::Insert")) insideHtktPlacement = false;
                if (line.Contains("void  NormalizeSide(class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database side,"))
                    insideNormalizeSide = true;
                if (insideNormalizeSide && line.Trim() == "IL_000f:  brtrue.s   IL_002d") {
                    writer.WriteLine(line);
                    writer.WriteLine("    ldarg.s s\n    ldfld string Tvxd.Meps.StdLayer012::name\n    ldstr \"E-TIEPDIA\"");
                    writer.WriteLine("    call bool [mscorlib]System.String::op_Equality(string, string)");
                    writer.WriteLine("    brfalse.s HTKT_earth_done");
                    writer.WriteLine("    ldarg.s s\n    ldfld string Tvxd.Meps.StdLayer012::linetype\n    ldstr \"DASHED\"");
                    writer.WriteLine("    call bool [mscorlib]System.String::op_Equality(string, string)");
                    writer.WriteLine("    brtrue.s IL_002d");
                    writer.WriteLine("    HTKT_earth_done: nop");
                    htktEarthHooks++;
                    continue;
                }
                if (line.Contains("end of method StandardsCad012::NormalizeSide")) insideNormalizeSide = false;
                if (line.StartsWith(".class ") && line.EndsWith(" Tvxd.Meps.LibraryCad06"))
                    insideLibraryCad = true;
                if (insideLibraryCad && (line.Trim() == "IL_0e8d:  brtrue.s   IL_0eaf" || line.Trim() == "IL_0e8d:  brtrue    IL_0eaf")) {
                    // Standard insertion verifies geometry here and verifies ByLayer
                    // separately after NormalizeSide. The frozen-copy path is unchanged.
                    writer.WriteLine(line);
                    writer.WriteLine("    ldarg.s style");
                    writer.WriteLine("    brtrue IL_0eaf");
                    htktStyleHooks++;
                    continue;
                }
                if (line.Contains("end of class Tvxd.Meps.LibraryCad06")) insideLibraryCad = false;
                if (line.StartsWith(".class ") && line.EndsWith(" Tvxd.Meps.Standards012"))
                    insideStandards = true;
                if (insideStandards) {
                    if (line.Trim() == "IL_02ea:  ldc.i4.s   11") {
                        line = "    IL_02ea:  ldc.i4 " + (11 + HtktStandards042.Categories.Length);
                        htktStandardHooks++;
                    }
                    if (line.Contains("stsfld     string[][] Tvxd.Meps.Standards012::CategoryMap")) {
                        WriteHtktCategories(writer);
                        htktStandardHooks++;
                    }
                    if (line.Trim() == "IL_045d:  nop") {
                        string first = reader.ReadLine(), second = reader.ReadLine(), third = reader.ReadLine();
                        if (first.Trim() != "IL_045e:  ldloc.0" || !second.EndsWith("StdLayer012>::get_Count()") || third.Trim() != "IL_0464:  ldc.i4.s   47")
                            throw new InvalidDataException("Unexpected Standards012 layer count anchor.");
                        writer.WriteLine(line);
                        WriteHtktLayers(writer);
                        writer.WriteLine(first);
                        writer.WriteLine(second);
                        writer.WriteLine("    IL_0464:  ldc.i4 " + (47 + HtktStandards042.Names.Length));
                        htktStandardHooks++;
                        continue;
                    }
                    if (line.Trim() == "IL_0482:  ldc.i4.s   47")
                        line = "    IL_0482:  ldc.i4 " + (47 + HtktStandards042.Names.Length);
                    if (line.Contains("IL_048d:  ldstr") && line.Contains("layer (21 + "))
                        line = line.Replace("layer (21 + ", "layer (23 + ");
                    if (line.Contains("end of class Tvxd.Meps.Standards012")) insideStandards = false;
                }
                if (pendingReturn != null) {
                    if (line.Trim() == "} // end of method FloorsUi054::.ctor") {
                        // Preserve the branch target on the first injected instruction.
                        writer.WriteLine(pendingReturn.Substring(0, pendingReturn.IndexOf(':') + 1) + "  ldarg.0");
                        writer.WriteLine("    call void Tvxd.Meps.BdgklInputTab::AttachToFloorsForm(class [System.Windows.Forms]System.Windows.Forms.Form)");
                        writer.WriteLine("    ret");
                        patchedFloorsUiTab++;
                    } else {
                        writer.WriteLine(pendingReturn);
                    }
                    pendingReturn = null;
                }
                if (line.StartsWith(".class ", StringComparison.Ordinal) &&
                    line.EndsWith(" Tvxd.Meps.FloorsUi054", StringComparison.Ordinal)) insideFloorsUi = true;
                if (line == "} // end of class Tvxd.Meps.FloorsUi054") insideFloorsUi = false;
                if (insideFloorsUi && line.TrimStart().StartsWith("IL_", StringComparison.Ordinal) &&
                    line.EndsWith(":  ret", StringComparison.Ordinal)) {
                    pendingReturn = line;
                    previousLoadsPipeTab = false;
                    continue;
                }

                if (previousLoadsPipeTab && line.TrimStart().StartsWith("IL_0a7b:") &&
                    line.Contains("TabControl/TabPageCollection::Add(")) {
                    writer.WriteLine(line);
                    writer.WriteLine("    ldarg.0");
                    writer.WriteLine("    ldfld class [System.Windows.Forms]System.Windows.Forms.TabControl Tvxd.Meps.BdgklReport034::Tabs");
                    writer.WriteLine("    call void Tvxd.Meps.BdgklInputTab::AttachToTabControl(class [System.Windows.Forms]System.Windows.Forms.TabControl)");
                    patchedBdgklTab++;
                    previousLoadsPipeTab = false;
                    continue;
                }
                previousLoadsPipeTab = line.Contains("ldfld") &&
                    line.EndsWith("Tvxd.Meps.BdgklReport034::PipeTab", StringComparison.Ordinal);

                // Fix nan and inf
                if (line.Contains("-nan(ind)")) {
                    line = line.Replace("-nan(ind)", "(00 00 00 00 00 00 F8 FF)");
                    nanCount++;
                }
                if (line.Contains("ldc.r8     inf")) {
                    line = line.Replace("inf", "(00 00 00 00 00 00 F0 7F)");
                    infCount++;
                }

                // Palette replacements
                if (line.Contains(origTitle1)) {
                    line = line.Replace(origTitle1, newTitle1);
                    replacedTitles++;
                }
                if (line.Contains(origTitle2)) {
                    line = line.Replace(origTitle2, newTitle2);
                    replacedTitles++;
                }
                if (line.Contains(origTitle3)) {
                    line = line.Replace(origTitle3, newTitle3);
                    replacedTitles++;
                }
                if (line.Contains(origBtnHex)) {
                    line = line.Replace(origBtnHex, newBtnHex);
                    replacedButtons++;
                }

                // Hook ArrangeActions to apply ModernThemeEngine
                if (line.Contains("ArrangeActions() cil managed")) {
                    insideArrangeActions = true;
                }
                if (insideArrangeActions && line.Contains("leave.s    IL_039a")) {
                    writer.WriteLine("      ldarg.0");
                    writer.WriteLine("      call       void Tvxd.Meps.ModernThemeEngine::ApplyTheme(class [System.Windows.Forms]System.Windows.Forms.Control)");
                    insideArrangeActions = false;
                    hookedArrangeActions++;
                }

                // Expand TRIEN KHAI VA THONG KE section height from 186 (0xba) to 240 (0xf0)
                if (line.Contains("Tvxd.Meps.CompactView06::Toolbox106")) {
                    afterToolbox106 = true;
                }
                if (afterToolbox106 && line.Contains("ldc.i4     0xba")) {
                    line = line.Replace("0xba", "0xf0");
                    afterToolbox106 = false;
                    replacedSectionHeight++;
                }

                // Whitelist T-KLHD in RouteStats076::Commands
                if (line.Contains("RouteStats076::'<Hook>b__6'")) {
                    insideRouteStatsCctor = true;
                }
                if (insideRouteStatsCctor) {
                    if (line.Contains("ldc.i4.7") && !line.Contains("stelem.ref")) {
                        line = line.Replace("ldc.i4.7", "ldc.i4.8");
                    }
                    if (line.Contains("\"CDS\"")) {
                        afterCdsInRouteStats = true;
                    }
                    if (afterCdsInRouteStats && line.Contains("stelem.ref")) {
                        writer.WriteLine(line);
                        writer.WriteLine("    ldloc.0");
                        writer.WriteLine("    ldc.i4.7");
                        writer.WriteLine("    ldstr      \"T-KLHD\"");
                        writer.WriteLine("    stelem.ref");
                        afterCdsInRouteStats = false;
                        patchedRouteStatsCommands++;
                        continue;
                    }
                    if (line.Contains("} // end of method RouteStats076::.cctor")) {
                        insideRouteStatsCctor = false;
                    }
                }

                // 1. Patch HtktLayer096::Name to resolve HTKT-BE-*, HTKT-GANIVO-*, HTKT-TU-*, Cot den kep *
                if (patchedHtktLayer == 0 && line.Contains("Name(class Tvxd.Meps.LibEntry e)")) insideHtktLayerName = true;
                if (insideHtktLayerName) {
                    if (line.Contains("IL_0096:  ldstr")) {
                        writer.WriteLine("    IL_0096:  ldloc.0");
                        writer.WriteLine("    call       string Tvxd.Meps.HtktWireFix027::ResolveHtktLayer(string)");
                        writer.WriteLine("    dup");
                        writer.WriteLine("    brfalse.s  IL_0096_THROW");
                        writer.WriteLine("    ret");
                        writer.WriteLine("    IL_0096_THROW: pop");
                        writer.WriteLine(line.Replace("IL_0096:", "         "));
                        patchedHtktLayer++;
                        insideHtktLayerName = false;
                        continue;
                    }
                    if (line.Contains("} // end of method")) insideHtktLayerName = false;
                }

                // 1a. TASK-0043: Library::Name095 falls back to the raw name when its
                // table has no row. Route that fallback through StandardName044 so the
                // remaining HTKT blocks also get E- names.
                if (line.Contains("Name095(string name) cil managed")) insideName095 = true;
                if (insideName095) {
                    if (line.Trim() == "IL_0214:  ldarg.0") {
                        writer.WriteLine(line);
                        writer.WriteLine("    call       string Tvxd.Meps.HtktWireFix027::StandardName044(string)");
                        patchedName095++;
                        continue;
                    }
                    if (line.Contains("} // end of method Library::Name095")) insideName095 = false;
                }

                // 1b. Patch HtktLayer096::Known to accept E-HT-TTLL
                if (patchedHtktKnown == 0 && line.Contains("Known(string name)")) insideHtktKnown = true;
                if (insideHtktKnown) {
                    if (line.Contains("IL_0000:  nop")) {
                        writer.WriteLine(line);
                        writer.WriteLine("    ldarg.0");
                        writer.WriteLine("    ldstr      \"E-HT-TTLL\"");
                        writer.WriteLine("    call       bool [mscorlib]System.String::Equals(string, string)");
                        writer.WriteLine("    brfalse.s  IL_0001");
                        writer.WriteLine("    ldc.i4.1");
                        writer.WriteLine("    ret");
                        patchedHtktKnown++;
                        insideHtktKnown = false;
                        continue;
                    }
                    if (line.Contains("} // end of method")) insideHtktKnown = false;
                }

                // 2. Patch WireCad010::EnsureType to load DIEN_SS_*_SS from linetypes076
                if (line.Contains("EnsureType(class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database db,")) insideEnsureType = true;
                if (insideEnsureType) {
                    if (line.Contains("IL_0000:  nop")) {
                        writer.WriteLine(line);
                        writer.WriteLine("    ldarg.0");
                        writer.WriteLine("    ldarg.1");
                        writer.WriteLine("    ldarg.2");
                        writer.WriteLine("    ldfld      string Tvxd.Meps.WireStyle010::linetype");
                        writer.WriteLine("    call       valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.ObjectId Tvxd.Meps.HtktWireFix027::EnsureCustomLinetype(class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Database, class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Transaction, string)");
                        writer.WriteLine("    stloc.s    V_7");
                        writer.WriteLine("    ldloca.s   V_7");
                        writer.WriteLine("    call       instance bool [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.ObjectId::get_IsNull()");
                        writer.WriteLine("    brtrue.s   IL_0001");
                        writer.WriteLine("    ldloc.s    V_7");
                        writer.WriteLine("    ret");
                        patchedWireEnsure++;
                        continue;
                    }
                    if (line.Contains("} // end of method WireCad010::EnsureType")) insideEnsureType = false;
                }

                // 3. Patch WireModel010::CheckSettings to allow custom DIEN_SS_*_SS linetypes regardless of MSLTSCALE
                if (line.Contains("CheckSettings(class Tvxd.Meps.WireStyle010 s,")) insideWireCheckSettings = true;
                if (insideWireCheckSettings) {
                    if (line.Contains("IL_000e:  nop")) {
                        writer.WriteLine(line);
                        writer.WriteLine("    ldarg.0");
                        writer.WriteLine("    ldfld      string Tvxd.Meps.WireStyle010::linetype");
                        writer.WriteLine("    call       bool Tvxd.Meps.HtktWireFix027::IsCustomLinetype(string)");
                        writer.WriteLine("    brfalse.s  IL_000f");
                        writer.WriteLine("    ret");
                        patchedWireCheck++;
                        continue;
                    }
                    if (line.Contains("} // end of method WireModel010::CheckSettings")) insideWireCheckSettings = false;
                }

                // 4. Patch WireCatalog061::Style to sync units/globalScale/settings for DIEN_SS_* custom linetypes
                if (patchedWireStyle == 0 && line.Contains("Style(class Tvxd.Meps.WireChoice061 w,")) insideWireCatalogStyle = true;
                if (insideWireCatalogStyle) {
                    if (line.Contains("IL_0286:  ldloc.0")) {
                        writer.WriteLine("    IL_0286:  nop");
                        writer.WriteLine("    ldloc.0");
                        writer.WriteLine("    ldfld      string Tvxd.Meps.WireStyle010::linetype");
                        writer.WriteLine("    call       bool Tvxd.Meps.HtktWireFix027::IsCustomLinetype(string)");
                        writer.WriteLine("    brfalse.s  IL_0286_SKIP_CUSTOM");
                        writer.WriteLine("    ldloc.0");
                        writer.WriteLine("    ldarg.2");
                        writer.WriteLine("    stfld      int32 Tvxd.Meps.WireStyle010::units");
                        writer.WriteLine("    ldloc.0");
                        writer.WriteLine("    ldarg.3");
                        writer.WriteLine("    stfld      float64 Tvxd.Meps.WireStyle010::globalScale");
                        writer.WriteLine("    ldarg.s    settings");
                        writer.WriteLine("    brfalse.s  IL_0286_SKIP_CUSTOM");
                        writer.WriteLine("    ldloc.0");
                        writer.WriteLine("    ldarg.s    settings");
                        writer.WriteLine("    ldfld      int32 Tvxd.Meps.WireSettings010::msltscale");
                        writer.WriteLine("    stfld      int32 Tvxd.Meps.WireStyle010::msltscale");
                        writer.WriteLine("    ldloc.0");
                        writer.WriteLine("    ldarg.s    settings");
                        writer.WriteLine("    ldfld      float64 Tvxd.Meps.WireSettings010::annoScale");
                        writer.WriteLine("    stfld      float64 Tvxd.Meps.WireStyle010::annoScale");
                        writer.WriteLine("    ldloc.0");
                        writer.WriteLine("    ldarg.s    settings");
                        writer.WriteLine("    ldfld      string Tvxd.Meps.WireSettings010::annoName");
                        writer.WriteLine("    stfld      string Tvxd.Meps.WireStyle010::annoName");
                        writer.WriteLine("    IL_0286_SKIP_CUSTOM: ldloc.0");
                        patchedWireStyle++;
                        insideWireCatalogStyle = false;
                        continue;
                    }
                    if (line.Contains("} // end of method WireCatalog061::Style")) insideWireCatalogStyle = false;
                }

                // 5. TASK-0060 (V50): Auto-project picked points to XY plane (Z = 0) in WirePlugin010::Route018
                if (line.Contains("Route018(class Tvxd.Meps.WirePlugin010/Request r)")) insideWireRoute018 = true;
                if (insideWireRoute018) {
                    if (line.Contains("PromptPointResult::get_Value()")) {
                        writer.WriteLine(line);
                        writer.WriteLine("          call       valuetype [Acdbmgd]Autodesk.AutoCAD.Geometry.Point3d Tvxd.Meps.HtktWireFix027::ProjectPointToXY(valuetype [Acdbmgd]Autodesk.AutoCAD.Geometry.Point3d)");
                        patchedWireProjectXY++;
                        continue;
                    }
                    if (line.Contains("} // end of method WirePlugin010::Route018")) insideWireRoute018 = false;
                }

                // 6. TASK-0061 (V51): Default Bien X / Bien Y = 0.00 (auto half-step) in CompactView06::LightingPanel120
                if (line.Contains("LightingPanel120() cil managed")) insideLightingPanel120 = true;
                if (insideLightingPanel120) {
                    if (line.Contains("IL_018a:  ldc.i4     0x1f4")) {
                        writer.WriteLine("    IL_018a:  ldc.i4.0");
                        patchedLightGridMarginDefault++;
                        continue;
                    }
                    if (line.Contains("IL_01b2:  ldc.i4     0x1f4")) {
                        writer.WriteLine("    IL_01b2:  ldc.i4.0");
                        patchedLightGridMarginDefault++;
                        continue;
                    }
                    if (line.Contains("IL_03eb:  ldloc.0")) {
                        writer.WriteLine("    IL_03eb:  ldloc.0");
                        writer.WriteLine("    call       void Tvxd.Meps.LightGridPick062::AttachPickButton(class [System.Windows.Forms]System.Windows.Forms.TableLayoutPanel)");
                        writer.WriteLine("    ldloc.0");
                        patchedLightGridPickBtn++;
                        continue;
                    }
                    if (line.Contains("} // end of method CompactView06::LightingPanel120")) insideLightingPanel120 = false;
                }

                // 7. TASK-0061 (V51): Replace LightGrid120::Axis body with HtktWireFix027::ComputeLightGridAxis
                if (line.StartsWith(".class ") && line.EndsWith(" Tvxd.Meps.LightGrid120")) insideLightGrid120Class = true;
                if (insideLightGrid120Class && line.Contains("} // end of class Tvxd.Meps.LightGrid120")) insideLightGrid120Class = false;
                if (insideLightGrid120Class && line.Contains("Axis(float64 p,") && !insideLightGridAxis) insideLightGridAxis = true;
                if (insideLightGridAxis) {
                    if (skippingLightGridAxisBody) {
                        if (line.Contains("} // end of method LightGrid120::Axis")) {
                            writer.WriteLine(line);
                            skippingLightGridAxisBody = false;
                            insideLightGridAxis = false;
                        }
                        continue;
                    }
                    if (line.Trim() == "{") {
                        writer.WriteLine(line);
                        writer.WriteLine("    .maxstack 6");
                        writer.WriteLine("    ldarg.0");
                        writer.WriteLine("    ldarg.1");
                        writer.WriteLine("    ldarg.2");
                        writer.WriteLine("    ldarg.3");
                        writer.WriteLine("    ldarg.s ax");
                        writer.WriteLine("    call float64[] Tvxd.Meps.HtktWireFix027::ComputeLightGridAxis(float64, float64, int32, float64, string)");
                        writer.WriteLine("    ret");
                        patchedLightGridAxis++;
                        skippingLightGridAxisBody = true;
                        continue;
                    }
                    if (line.Contains("} // end of method LightGrid120::Axis")) insideLightGridAxis = false;
                }

                if (line.StartsWith(".assembly TVXD.Meps")) {
                    if (extraAssemblyExterns.Length > 0)
                        writer.Write(extraAssemblyExterns.ToString());
                    writer.WriteLine(line);
                    writer.WriteLine(reader.ReadLine());
                    foreach (var attrLine in bdgklCommandAttrs)
                        writer.WriteLine(attrLine);
                    continue;
                }

                // Inject added classes before disassembly completion marker
                if (line.StartsWith("// *********** DISASSEMBLY COMPLETE")) {
                    for (int i = bdgklClass; i < bdgklLines.Length; i++) {
                        if (bdgklLines[i].StartsWith("// *********** DISASSEMBLY COMPLETE")) break;
                        string payloadLine = bdgklLines[i].Replace("[TVXD.Meps]Tvxd.Meps.", "Tvxd.Meps.");
                        // ILDasm reuses RVA-derived labels across DLLs. Prefix only this payload's declarations and references.
                        payloadLine = System.Text.RegularExpressions.Regex.Replace(payloadLine,
                            @"^(\.data\s+cil\s+|\s*\.field\s+.*\s+at\s+)(I_[0-9A-Fa-f]+)(?=\s|$)",
                            "$1BDGKL_$2");
                        writer.WriteLine(payloadLine);
                    }
                    if (newHtktWireSection.Length > 0) {
                        writer.Write(newHtktWireSection.ToString());
                    }
                    if (newModernThemeSection.Length > 0) {
                        writer.Write(newModernThemeSection.ToString());
                        injectedModernTheme++;
                    }
                }

                // Section replacements
                if (!skippingToado && !skippingVietchu && !skippingTagSeq) {
                    if (line.StartsWith(".class ") && line.Contains("Tvxd.Meps.ToadoSettings")) {
                        skippingToado = true;
                        writer.Write(newToadoSection.ToString());
                        replacedToado++;
                        continue;
                    }
                    if (line.StartsWith(".class ") && line.Contains("Tvxd.Meps.TextWrite110")) {
                        skippingVietchu = true;
                        writer.Write(newVietchuSection.ToString());
                        replacedVietchu++;
                        continue;
                    }
                    if (line.StartsWith(".class ") && line.Contains("Tvxd.Meps.TagSeqDir073")) {
                        skippingTagSeq = true;
                        writer.Write(newTagSeqSection.ToString());
                        replacedTagSeq++;
                        continue;
                    }
                    writer.WriteLine(line);
                } else if (skippingToado) {
                    if (line.StartsWith(".class ") && !line.Contains("Tvxd.Meps.Toado")) {
                        skippingToado = false;
                        if (line.StartsWith(".class ") && line.Contains("Tvxd.Meps.TextWrite110")) {
                            skippingVietchu = true;
                            writer.Write(newVietchuSection.ToString());
                            replacedVietchu++;
                            continue;
                        }
                        if (line.StartsWith(".class ") && line.Contains("Tvxd.Meps.TagSeqDir073")) {
                            skippingTagSeq = true;
                            writer.Write(newTagSeqSection.ToString());
                            replacedTagSeq++;
                            continue;
                        }
                        writer.WriteLine(line);
                    }
                } else if (skippingVietchu) {
                    if (line.StartsWith(".class ") && !line.Contains("Tvxd.Meps.TextWrite110")) {
                        skippingVietchu = false;
                        if (line.StartsWith(".class ") && line.Contains("Tvxd.Meps.ToadoSettings")) {
                            skippingToado = true;
                            writer.Write(newToadoSection.ToString());
                            replacedToado++;
                            continue;
                        }
                        if (line.StartsWith(".class ") && line.Contains("Tvxd.Meps.TagSeqDir073")) {
                            skippingTagSeq = true;
                            writer.Write(newTagSeqSection.ToString());
                            replacedTagSeq++;
                            continue;
                        }
                        writer.WriteLine(line);
                    }
                } else if (skippingTagSeq) {
                    // TagSeq ends after TagSeqCad073
                    if (line.StartsWith(".class ") && !line.Contains("Tvxd.Meps.TagSeqDir073") &&
                        !line.Contains("Tvxd.Meps.TagSeqEntry073") &&
                        !line.Contains("Tvxd.Meps.TagSeqOptions073") &&
                        !line.Contains("Tvxd.Meps.TagSeqRow073") &&
                        !line.Contains("Tvxd.Meps.TagSequence073") &&
                        !line.Contains("Tvxd.Meps.TagSeqCad073")) {
                        skippingTagSeq = false;
                        if (line.StartsWith(".class ") && line.Contains("Tvxd.Meps.ToadoSettings")) {
                            skippingToado = true;
                            writer.Write(newToadoSection.ToString());
                            replacedToado++;
                            continue;
                        }
                        if (line.StartsWith(".class ") && line.Contains("Tvxd.Meps.TextWrite110")) {
                            skippingVietchu = true;
                            writer.Write(newVietchuSection.ToString());
                            replacedVietchu++;
                            continue;
                        }
                        writer.WriteLine(line);
                    }
                }
            }
        }

        Console.WriteLine(string.Format("Done! Replaced Toado ({0}), Vietchu ({1}), TagSeq ({2}), Injected ModernTheme ({3}), Hooked ArrangeActions ({4}), Height ({5}), Titles ({6}), Buttons ({7}), Fixed nan ({8}), inf ({9}), RouteStats076 ({10}), HtktLayer ({11}), HtktKnown ({12}), WireEnsure ({13}), WireCheck ({14}), WireStyle ({15}).",
            replacedToado, replacedVietchu, replacedTagSeq, injectedModernTheme, hookedArrangeActions, replacedSectionHeight, replacedTitles, replacedButtons, nanCount, infCount, patchedRouteStatsCommands, patchedHtktLayer, patchedHtktKnown, patchedWireEnsure, patchedWireCheck, patchedWireStyle));
        if (htktSymbolOnlyHooks != 4)
            throw new InvalidDataException("Unexpected HTKT symbol-only hook count: " + htktSymbolOnlyHooks);
        if (htktPanelStyleHooks != 1)
            throw new InvalidDataException("Unexpected HTKT panel style hook count: " + htktPanelStyleHooks);
        if (htktStandardHooks != 3 || htktStyleHooks != 1 || htktEarthHooks != 1 || htktPlacementHooks != 1 || htktScaleHooks != 1)
            throw new InvalidDataException("Unexpected HTKT hook counts: " + htktStandardHooks + "/" + htktStyleHooks + "/" + htktEarthHooks + "/" + htktPlacementHooks + "/" + htktScaleHooks);
        if (patchedName095 != 1)
            throw new InvalidDataException("Expected one Library::Name095 fallback hook, found " + patchedName095 + ".");
        Console.WriteLine("HTKT standards hooks: " + htktStandardHooks);
        Console.WriteLine("BDGKL INPUT BKL hooks: " + patchedBdgklTab);
        Console.WriteLine("BDGKL FloorsUi054 hooks: " + patchedFloorsUiTab);
        if (patchedFloorsUiTab != 1) {
            throw new InvalidDataException("Expected one BDGKL FloorsUi054 IL hook, found " + patchedFloorsUiTab + ".");
        }
        if (patchedBdgklTab != 1) {
            throw new InvalidDataException("Expected one BDGKL INPUT BKL IL hook, found " + patchedBdgklTab + ".");
        }
        if (patchedHtktLayer != 1 || patchedHtktKnown != 1 || patchedWireEnsure != 1 || patchedWireCheck != 1 || patchedWireStyle != 1) {
            throw new Exception("Missing required Task-0027 IL hook!");
        }
        Console.WriteLine("WirePlugin010 ProjectPointToXY hooks: " + patchedWireProjectXY);
        if (patchedWireProjectXY != 2) {
            throw new InvalidDataException("Expected 2 WirePlugin010::Route018 ProjectPointToXY hooks, found " + patchedWireProjectXY + ".");
        }
        Console.WriteLine("LightGrid120 hooks: Axis=" + patchedLightGridAxis + ", MarginDefault=" + patchedLightGridMarginDefault + ", PickBtn=" + patchedLightGridPickBtn);
        if (patchedLightGridAxis != 1 || patchedLightGridMarginDefault != 2 || patchedLightGridPickBtn != 1) {
            throw new InvalidDataException("Unexpected LightGrid120 hook counts: Axis=" + patchedLightGridAxis + ", MarginDefault=" + patchedLightGridMarginDefault + ", PickBtn=" + patchedLightGridPickBtn);
        }
    }
}
