import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import os from 'node:os';
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const BASELINE_DLL_SHA256 = '413148dac2a2d9f9269dafa1b85e66830b1bc18689a065ae0a4c8a0ae5ffeae2';
const toolsDir = path.dirname(fileURLToPath(import.meta.url));
const releaseDir = path.resolve(toolsDir, '../release/TVXD.BG_V4');
const dllPath = path.join(releaseDir, 'MEPS060', 'TVXD.Meps.dll');

const ildasm = process.env.MEPS_ILDASM || 'C:/Program Files (x86)/Microsoft SDKs/Windows/v10.0A/bin/NETFX 4.8 Tools/ildasm.exe';
const ilasm = process.env.MEPS_ILASM || 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/ilasm.exe';
// NETFX tools take /switch, the .NET Core ildasm/ilasm (NuGet runtime.<rid>.Microsoft.NETCore.ILDAsm/ILAsm 8.0.0) take -switch.
const sw = process.platform === 'win32' && !/netcore/i.test(ilasm) ? '/' : '-';

function sha256(file) {
  return crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex');
}

function replaceExact(text, target, replacement, label) {
  // Targets were written against Windows ildasm (CRLF); the IL is normalised to LF before patching.
  target = target.replace(/\r\n/g, '\n');
  replacement = replacement.replace(/\r\n/g, '\n');
  const idx = text.indexOf(target);
  if (idx === -1) throw new Error(`Patch target not found: ${label}`);
  if (text.indexOf(target, idx + target.length) !== -1) {
    throw new Error(`Patch target matched multiple times: ${label}`);
  }
  return text.slice(0, idx) + replacement + text.slice(idx + target.length);
}

// The patch always starts from the package #39 DLL. The release folder already holds a patched DLL after the first run,
// so the baseline can be given with MEPS_BASE_DLL (e.g. `git show 909a7a3:products/meps/release/TVXD.BG_V4/MEPS060/TVXD.Meps.dll`).
const basePath = process.env.MEPS_BASE_DLL || dllPath;
const currentSha = sha256(basePath);
if (currentSha !== BASELINE_DLL_SHA256) {
  throw new Error(`Expected baseline V38 DLL SHA ${BASELINE_DLL_SHA256}, got ${currentSha} (${basePath}); set MEPS_BASE_DLL to the baseline DLL`);
}

const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'tvxd-v38-013-'));
try {
  const ilPath = path.join(tmpDir, 'v38.il');
  const resPath = path.join(tmpDir, 'v38.res');
  const outDll = path.join(tmpDir, 'TVXD.Meps.dll');

  execFileSync(ildasm, [`${sw}out=${ilPath}`, basePath], { stdio: 'inherit' });
  let il = fs.readFileSync(ilPath, 'utf8').replace(/\r\n/g, '\n');

  // 1. BlockStyle095::Paint (Entity.LineWeight, Dimension.Dimlwd, Dimension.Dimlwe)
  il = replaceExact(
    il,
    '    IL_0021:  ldloc.0\r\n    IL_0022:  ldc.i4.s   18\r\n    IL_0024:  callvirt   instance void [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Entity::set_LineWeight',
    '    IL_0021:  ldloc.0\r\n    IL_0022:  ldc.i4.s   13\r\n    IL_0024:  callvirt   instance void [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Entity::set_LineWeight',
    'BlockStyle095::Paint Entity.set_LineWeight'
  );
  il = replaceExact(
    il,
    '    IL_0040:  ldloc.1\r\n    IL_0041:  ldc.i4.s   18\r\n    IL_0043:  callvirt   instance void [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Dimension::set_Dimlwd',
    '    IL_0040:  ldloc.1\r\n    IL_0041:  ldc.i4.s   13\r\n    IL_0043:  callvirt   instance void [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Dimension::set_Dimlwd',
    'BlockStyle095::Paint Dimension.set_Dimlwd'
  );
  il = replaceExact(
    il,
    '    IL_0049:  ldloc.1\r\n    IL_004a:  ldc.i4.s   18\r\n    IL_004c:  callvirt   instance void [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Dimension::set_Dimlwe',
    '    IL_0049:  ldloc.1\r\n    IL_004a:  ldc.i4.s   13\r\n    IL_004c:  callvirt   instance void [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Dimension::set_Dimlwe',
    'BlockStyle095::Paint Dimension.set_Dimlwe'
  );

  // 2. BlockStyle095::EntityIssue
  il = replaceExact(
    il,
    '    IL_0028:  callvirt   instance valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.LineWeight [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Entity::get_LineWeight()\r\n    IL_002d:  ldc.i4.s   18',
    '    IL_0028:  callvirt   instance valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.LineWeight [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Entity::get_LineWeight()\r\n    IL_002d:  ldc.i4.s   13',
    'BlockStyle095::EntityIssue Entity.get_LineWeight'
  );
  il = replaceExact(
    il,
    '    IL_009d:  callvirt   instance valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.LineWeight [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Dimension::get_Dimlwd()\r\n    IL_00a2:  ldc.i4.s   18',
    '    IL_009d:  callvirt   instance valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.LineWeight [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Dimension::get_Dimlwd()\r\n    IL_00a2:  ldc.i4.s   13',
    'BlockStyle095::EntityIssue Dimension.get_Dimlwd'
  );
  il = replaceExact(
    il,
    '    IL_00a7:  callvirt   instance valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.LineWeight [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Dimension::get_Dimlwe()\r\n    IL_00ac:  ldc.i4.s   18',
    '    IL_00a7:  callvirt   instance valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.LineWeight [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Dimension::get_Dimlwe()\r\n    IL_00ac:  ldc.i4.s   13',
    'BlockStyle095::EntityIssue Dimension.get_Dimlwe'
  );

  // 3. BlockStyle095::Apply error message ("0.18 mm: " -> "0.13 mm: ")
  il = replaceExact(
    il,
    '                                      2E 00 31 00 38 00 20 00 6D 00 6D 00 3A 00 20 00 ) // ..1.8. .m.m.:. .',
    '                                      2E 00 31 00 33 00 20 00 6D 00 6D 00 3A 00 20 00 ) // ..1.3. .m.m.:. .',
    'BlockStyle095::Apply error message'
  );

  // 4. LibraryCad06::Insert (error message, br.LineWeight, ar.LineWeight)
  il = replaceExact(
    il,
    '                                      31 00 38 00 20 00 6D 00 6D 00 3A 00 20 00 )       // 1.8. .m.m.:. .',
    '                                      31 00 33 00 20 00 6D 00 6D 00 3A 00 20 00 )       // 1.3. .m.m.:. .',
    'LibraryCad06::Insert error message'
  );
  il = replaceExact(
    il,
    '      IL_155b:  ldloc.s    V_62\r\n      IL_155d:  ldc.i4.s   18\r\n      IL_155f:  callvirt   instance void [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Entity::set_LineWeight',
    '      IL_155b:  ldloc.s    V_62\r\n      IL_155d:  ldc.i4.s   13\r\n      IL_155f:  callvirt   instance void [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Entity::set_LineWeight',
    'LibraryCad06::Insert br.LineWeight'
  );
  il = replaceExact(
    il,
    '        IL_16ee:  ldloc.s    V_66\r\n        IL_16f0:  ldc.i4.s   18\r\n        IL_16f2:  callvirt   instance void [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Entity::set_LineWeight',
    '        IL_16ee:  ldloc.s    V_66\r\n        IL_16f0:  ldc.i4.s   13\r\n        IL_16f2:  callvirt   instance void [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Entity::set_LineWeight',
    'LibraryCad06::Insert ar.LineWeight'
  );

  // 5. HtktLayer096::Normalize & HtktLayer096::EntityIssue
  il = replaceExact(
    il,
    '        IL_026b:  ldloc.s    V_12\r\n        IL_026d:  ldc.i4.s   18\r\n        IL_026f:  callvirt   instance void [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Entity::set_LineWeight',
    '        IL_026b:  ldloc.s    V_12\r\n        IL_026d:  ldc.i4.s   13\r\n        IL_026f:  callvirt   instance void [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Entity::set_LineWeight',
    'HtktLayer096::Normalize set_LineWeight'
  );
  il = replaceExact(
    il,
    '    IL_0043:  callvirt   instance valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.LineWeight [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Entity::get_LineWeight()\r\n    IL_0048:  ldc.i4.s   18',
    '    IL_0043:  callvirt   instance valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.LineWeight [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Entity::get_LineWeight()\r\n    IL_0048:  ldc.i4.s   13',
    'HtktLayer096::EntityIssue get_LineWeight'
  );
  il = replaceExact(
    il,
    '                                    6F 00 75 00 73 00 2F 00 30 00 2E 00 31 00 38 00   // o.u.s./.0...1.8.',
    '                                    6F 00 75 00 73 00 2F 00 30 00 2E 00 31 00 33 00   // o.u.s./.0...1.3.',
    'HtktLayer096::EntityIssue error message'
  );

  // 6. StandardsCad012::EntityIssue & Paint & InsertAtomic signature
  il = replaceExact(
    il,
    '    IL_0118:  callvirt   instance valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.LineWeight [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Entity::get_LineWeight()\r\n    IL_011d:  ldc.i4.s   18',
    '    IL_0118:  callvirt   instance valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.LineWeight [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Entity::get_LineWeight()\r\n    IL_011d:  ldc.i4.s   13',
    'StandardsCad012::EntityIssue get_LineWeight'
  );
  il = replaceExact(
    il,
    '    IL_0060:  ldloc.0\r\n    IL_0061:  ldc.i4.s   18\r\n    IL_0063:  callvirt   instance void [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Entity::set_LineWeight',
    '    IL_0060:  ldloc.0\r\n    IL_0061:  ldc.i4.s   13\r\n    IL_0063:  callvirt   instance void [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Entity::set_LineWeight',
    'StandardsCad012::Paint Entity.set_LineWeight'
  );
  il = replaceExact(
    il,
    '    IL_00ca:  ldloc.1\r\n    IL_00cb:  ldc.i4.s   18\r\n    IL_00cd:  callvirt   instance void [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Dimension::set_Dimlwd',
    '    IL_00ca:  ldloc.1\r\n    IL_00cb:  ldc.i4.s   13\r\n    IL_00cd:  callvirt   instance void [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Dimension::set_Dimlwd',
    'StandardsCad012::Paint Dimension.set_Dimlwd'
  );
  il = replaceExact(
    il,
    '    IL_00d3:  ldloc.1\r\n    IL_00d4:  ldc.i4.s   18\r\n    IL_00d6:  callvirt   instance void [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Dimension::set_Dimlwe',
    '    IL_00d3:  ldloc.1\r\n    IL_00d4:  ldc.i4.s   13\r\n    IL_00d6:  callvirt   instance void [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Dimension::set_Dimlwe',
    'StandardsCad012::Paint Dimension.set_Dimlwe'
  );
  il = replaceExact(
    il,
    '        IL_01c4:  ldstr      "|TVXD_T_CHUAN_DIEN_1.0+ACI3+WIRE-ACI2+E-DH_013+BLO"\r\n        + "CK018_096"',
    '        IL_01c4:  ldstr      "|TVXD_T_CHUAN_DIEN_1.0+ACI3+WIRE-ACI2+E-DH_013+BLO"\r\n        + "CK013_049"',
    'StandardsCad012::InsertAtomic signature suffix'
  );

  // ===== TASK-0049 R2 (Claude, 08/12/2026): layer 0.13, panel source, MEPS_NET013 =====
  // Edits inside one method only. `start` is a line that opens the method (unique in the
  // whole IL), the method ends at its "// end of method" line.
  // Edits inside one method only: the method is located by its unique "} // end of method X" line
  // (or, for overloads, by a unique header line) so a replacement can never hit another method.
  const inMethod = (text, anchor, label, edit) => {
    let s, e;
    if (anchor.startsWith('end:')) {
      const marker = `} // end of method ${anchor.slice(4)}\n`;
      e = text.indexOf(marker);
      if (e === -1 || text.indexOf(marker, e + 1) !== -1) throw new Error(`Method end not unique: ${label}`);
      s = text.lastIndexOf('  .method ', e);
    } else {
      s = text.indexOf(anchor);
      if (s === -1 || text.indexOf(anchor, s + 1) !== -1) throw new Error(`Method header not unique: ${label}`);
      e = text.indexOf('// end of method', s);
    }
    if (s === -1 || e === -1) throw new Error(`Method not found: ${label}`);
    // Inserted instructions can push short branches out of range: use the long forms in every edited method.
    const body = edit(text.slice(s, e)).replace(/\b(br|brfalse|brtrue|beq|bge|bgt|ble|blt|bne\.un|bge\.un|bgt\.un|ble\.un|blt\.un|leave)\.s( +)/g, (x, op, sp) => `${op} ${sp}`);
    return text.slice(0, s) + body + text.slice(e);
  };
  // UTF-16LE bytearray literal for strings with Vietnamese characters.
  const bytes = (str) => {
    const b = Buffer.from(str, 'utf16le');
    return 'bytearray (' + Array.from(b, (x) => x.toString(16).toUpperCase().padStart(2, '0')).join(' ') + ')';
  };
  const T = '[Acdbmgd]Autodesk.AutoCAD.DatabaseServices.';
  const LW = `valuetype ${T}LineWeight`;

  // R2-1. Device layer profile 0.18 -> 0.13 (Standards012::Layers: DeviceLayers018 and E-COT).
  il = inMethod(il, 'end:Standards012::Layers', 'Standards012::Layers', (m) => {
    m = replaceExact(m, '    IL_0129:  ldc.i4.s   18\n', '    IL_0129:  ldc.i4.s   13\n', 'Standards012::Layers device weight');
    m = replaceExact(m, '    IL_049f:  ldc.i4     0x12\n', '    IL_049f:  ldc.i4     0xd\n', 'Standards012::Layers E-COT weight');
    m = replaceExact(m, '    IL_0486:  ldstr      "TASK-0042: 0.18 mm theo E-X-COT-HT-CH (790cd8f14b2"\n    + "a); ACI 3, Continuous, in."',
      '    IL_0486:  ldstr      "TASK-0042 + TASK-0049 R2: 0.13 mm (truoc la 0.18 mm theo E-X-COT-HT-CH 790cd8f14b2a); ACI 3, Continuous, in."',
      'Standards012::Layers E-COT provenance');
    return m;
  });

  // R2-2. StandardsCad012::UpgradeDeviceWeight: for a 0.13 profile layer, an existing layer at 0.18 (V38 before R2)
  // or at its legacy T_CHUAN weight is upgraded to 0.13 (other properties must still match), instead of a conflict.
  il = inMethod(il, 'end:StandardsCad012::UpgradeDeviceWeight', 'StandardsCad012::UpgradeDeviceWeight', (m) => {
    m = replaceExact(m,
      '    IL_000d:  ldloc.0\n    IL_000e:  ldc.i4.0\n    IL_000f:  ble.s      IL_001b\n\n    IL_0011:  ldloc.0\n    IL_0012:  ldc.i4.s   18\n    IL_0014:  ceq\n    IL_0016:  ldc.i4.0\n    IL_0017:  ceq\n    IL_0019:  br.s       IL_001c\n\n    IL_001b:  ldc.i4.0\n',
      '    IL_000d:  ldarg.1\n              ldfld      int32 Tvxd.Meps.StdLayer012::weight\n              ldc.i4.s   13\n              ceq\n',
      'UpgradeDeviceWeight gate');
    const getLw = m.match(/      IL_007e:  callvirt   [^\n]*get_LineWeight\(\)\n/);
    if (!getLw) throw new Error('UpgradeDeviceWeight get_LineWeight not found');
    m = replaceExact(m,
      '      IL_007d:  ldloc.3\n' + getLw[0] + '      IL_0083:  ldloc.0\n      IL_0084:  ceq\n',
      '      IL_007d:  ldloc.3\n' + getLw[0] +
      '              stloc.0\n              ldloc.0\n              ldc.i4.s   18\n              beq.s      R2_UDW_OLD\n' +
      '              ldloc.0\n              ldarg.1\n              ldfld      string Tvxd.Meps.StdLayer012::name\n' +
      '              call       int32 Tvxd.Meps.Standards012::LegacyDeviceWeight(string)\n              ceq\n              br.s       R2_UDW_END\n' +
      '      R2_UDW_OLD: ldc.i4.1\n      R2_UDW_END: nop\n',
      'UpgradeDeviceWeight weight check');
    m = replaceExact(m, '      IL_0110:  ldc.i4.s   18\n', '      IL_0110:  ldc.i4.s   13\n', 'UpgradeDeviceWeight set 13');
    m = replaceExact(m, '2E 00 31 00 38 00 20 00 6D 00 6D 00 20 00 74 00', '2E 00 31 00 33 00 20 00 6D 00 6D 00 20 00 74 00', 'UpgradeDeviceWeight message');
    return m;
  });
  il = il.replace('" thành 0.18 mm theo yêu cầu chuẩn hóa."', '" thành 0.13 mm theo yêu cầu chuẩn hóa."');

  // R2-3. HtktLayer096::Ensure: profile 0.13; an existing HTKT layer at 0.18 is upgraded to 0.13 (same transaction,
  // committed with the rest) instead of stopping the insert. New layers are created at 0.13.
  il = inMethod(il, 'end:HtktLayer096::Ensure', 'HtktLayer096::Ensure', (m) => {
    const g = m.match(/      IL_013e:  callvirt   [^\n]*get_LineWeight\(\)\n/);
    if (!g) throw new Error('HtktLayer096::Ensure get_LineWeight not found');
    const setLw = `callvirt   instance void ${T}LayerTableRecord::set_LineWeight(${LW})`;
    m = replaceExact(m,
      '      IL_013c:  ldloc.s    V_6\n' + g[0] + '      IL_0143:  ldc.i4.s   18\n      IL_0145:  bne.un.s   IL_0169\n',
      '      IL_013c:  ldloc.s    V_6\n' + g[0] + '                ldc.i4.s   18\n                bne.un.s   R2_HL_CHK\n' +
      `                ldloc.s    V_6\n                callvirt   instance void ${T}DBObject::UpgradeOpen()\n` +
      `                ldloc.s    V_6\n                ldc.i4.s   13\n                ${setLw}\n` +
      '      R2_HL_CHK: ldloc.s    V_6\n' + g[0].replace('IL_013e:', '        ') + '      IL_0143:  ldc.i4.s   13\n      IL_0145:  bne.un.s   IL_0169\n',
      'HtktLayer096::Ensure existing layer weight');
    m = replaceExact(m, '      IL_01c0:  ldc.i4.s   18\n', '      IL_01c0:  ldc.i4.s   13\n', 'HtktLayer096::Ensure new layer weight');
    m = replaceExact(m, '6F 00 75 00 73 00 2C 00 30 00 2E 00 31 00 38 00', '6F 00 75 00 73 00 2C 00 30 00 2E 00 31 00 33 00', 'HtktLayer096::Ensure message');
    m = replaceExact(m, '38 00 20 00 6D 00 6D 00 )', '33 00 20 00 6D 00 6D 00 )', 'HtktLayer096::Ensure description');
    return m;
  });
  il = replaceExact(il, '.method private hidebysig static bool  Known(string name) cil managed',
    '.method assembly hidebysig static bool  Known(string name) cil managed', 'HtktLayer096::Known access');

  // R2-4. LibraryCad06::Insert: the panel-source import (sourcePanel=true) no longer skips the 0.13 steps:
  // BlockStyle095::Apply on the copied definition, its Issue check, and 0.13 on the reference and attributes.
  il = inMethod(il, '                 bool sourcePanel) cil managed', 'LibraryCad06::Insert(sourcePanel)', (m) => {
    for (const [a, b] of [['0fae', '0fba'], ['13e5', '1411'], ['1559', '1565'], ['16ec', '16f8']]) {
      const re = new RegExp(`( +)IL_${a}:  brtrue\\.s   IL_${b}\\n`);
      const hit = m.match(re);
      if (!hit) throw new Error(`LibraryCad06::Insert sourcePanel gate IL_${a} not found`);
      m = m.replace(re, `${hit[1]}IL_${a}:  pop\n`);
    }
    return m;
  });

  // R2-5. HtktPanel080::Apply: the body reference of the panel is 0.13 instead of ByBlock (-2) / 0.18.
  il = inMethod(il, 'end:HtktPanel080::Apply', 'HtktPanel080::Apply', (m) => {
    m = replaceExact(m, '          IL_0601:  ldc.i4.s   -2\n', '          IL_0601:  ldc.i4.s   13\n', 'HtktPanel080::Apply ByBlock');
    m = replaceExact(m, '          IL_0646:  ldc.i4.s   18\n', '          IL_0646:  ldc.i4.s   13\n', 'HtktPanel080::Apply 0.18');
    return m;
  });

  // R2-6. MEPS_NET013: upgrades MEPS block definitions already in the drawing (marker or HTKT panel, their closure and
  // dynamic anonymous copies), their placed references and attributes, and 0.18 device/HTKT layers to 0.13 mm.
  // C# reference: products/meps/src/Modules/NetUpgrade013.cs.
  il = replaceExact(il,
    '.method private hidebysig static void  Paint(class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Transaction tr,\n                                               valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.ObjectId id) cil managed',
    '.method assembly hidebysig static void  Paint(class [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.Transaction tr,\n                                               valuetype [Acdbmgd]Autodesk.AutoCAD.DatabaseServices.ObjectId id) cil managed',
    'BlockStyle095::Paint access');
  {
    const OID = `valuetype ${T}ObjectId`;
    const SET = `class [System.Core]System.Collections.Generic.HashSet\`1<${OID}>`;
    const LST = `class [mscorlib]System.Collections.Generic.List\`1<${OID}>`;
    const GETOBJ = `callvirt   instance class ${T}DBObject ${T}Transaction::GetObject(${OID}, valuetype ${T}OpenMode)`;
    const OIC = `${T}ObjectIdCollection`;
    const msgOk = bytes('\nMEPS_NET013: {0} định nghĩa khối, {1} khối/thuộc tính đã đặt, {2} layer đưa về 0.13 mm.\n');
    const msgErr = bytes('\nMEPS_NET013 lỗi, chưa thay đổi bản vẽ: ');
    const methods = `
  .method assembly hidebysig static void  AddClosure013(class ${T}Transaction tr, ${OID} root, ${SET} seen, ${LST} list) cil managed
  {
    .maxstack  4
    .locals init (${LST} V_0, int32 V_1, ${OID} V_2)
    ldarg.0
    ldarg.1
    call       ${LST} Tvxd.Meps.LibraryCad::Closure(class ${T}Transaction, ${OID})
    stloc.0
    ldc.i4.0
    stloc.1
    br.s       CHK
    LOOP: ldloc.0
    ldloc.1
    callvirt   instance !0 ${LST}::get_Item(int32)
    stloc.2
    ldarg.2
    ldloc.2
    callvirt   instance bool ${SET}::Add(!0)
    brfalse.s  NEXT
    ldarg.3
    ldloc.2
    callvirt   instance void ${LST}::Add(!0)
    NEXT: ldloc.1
    ldc.i4.1
    add
    stloc.1
    CHK: ldloc.1
    ldloc.0
    callvirt   instance int32 ${LST}::get_Count()
    blt.s      LOOP
    ret
  } // end of method Plugin::AddClosure013

  .method public hidebysig static void  NetUpgrade013() cil managed
  {
    .custom instance void [accoremgd]Autodesk.AutoCAD.Runtime.CommandMethodAttribute::.ctor(string) = ( 01 00 0B 4D 45 50 53 5F 4E 45 54 30 31 33 00 00 )
    .maxstack  6
    .locals init (class [accoremgd]Autodesk.AutoCAD.ApplicationServices.Document V_0,
             class ${T}Database V_1,
             class [accoremgd]Autodesk.AutoCAD.EditorInput.Editor V_2,
             class ${T}Transaction V_3,
             ${SET} V_4,
             ${LST} V_5,
             class ${T}SymbolTableEnumerator V_6,
             ${OID} V_7,
             class ${T}BlockTableRecord V_8,
             int32 V_9,
             class ${OIC} V_10,
             int32 V_11,
             int32 V_12,
             int32 V_13,
             int32 V_14,
             class ${T}BlockTableRecordEnumerator V_15,
             class ${T}LayerTableRecord V_16,
             string V_17,
             class [mscorlib]System.Exception V_18)
    call       class [accoremgd]Autodesk.AutoCAD.ApplicationServices.DocumentCollection [accoremgd]Autodesk.AutoCAD.ApplicationServices.Core.Application::get_DocumentManager()
    callvirt   instance class [accoremgd]Autodesk.AutoCAD.ApplicationServices.Document [accoremgd]Autodesk.AutoCAD.ApplicationServices.DocumentCollection::get_MdiActiveDocument()
    stloc.0
    ldloc.0
    brtrue.s   HAVE
    ret
    HAVE: ldloc.0
    callvirt   instance class ${T}Database [accoremgd]Autodesk.AutoCAD.ApplicationServices.Document::get_Database()
    stloc.1
    ldloc.0
    callvirt   instance class [accoremgd]Autodesk.AutoCAD.EditorInput.Editor [accoremgd]Autodesk.AutoCAD.ApplicationServices.Document::get_Editor()
    stloc.2
    .try
    {
      ldloc.1
      callvirt   instance class ${T}TransactionManager ${T}Database::get_TransactionManager()
      callvirt   instance class ${T}Transaction ${T}TransactionManager::StartTransaction()
      stloc.3
      .try
      {
        newobj     instance void ${SET}::.ctor()
        stloc.s    V_4
        newobj     instance void ${LST}::.ctor()
        stloc.s    V_5
        ldloc.3
        ldloc.1
        callvirt   instance ${OID} ${T}Database::get_BlockTableId()
        ldc.i4.0
        ${GETOBJ}
        castclass  ${T}BlockTable
        callvirt   instance class ${T}SymbolTableEnumerator ${T}SymbolTable::GetEnumerator()
        stloc.s    V_6
        br         BT_NEXT
        BT_LOOP: ldloc.s    V_6
        callvirt   instance ${OID} ${T}SymbolTableEnumerator::get_Current()
        stloc.s    V_7
        ldloc.3
        ldloc.s    V_7
        ldc.i4.0
        ${GETOBJ}
        castclass  ${T}BlockTableRecord
        stloc.s    V_8
        ldloc.s    V_8
        callvirt   instance bool ${T}BlockTableRecord::get_IsLayout()
        brtrue     BT_NEXT
        ldloc.s    V_8
        callvirt   instance bool ${T}BlockTableRecord::get_IsFromExternalReference()
        brtrue     BT_NEXT
        ldloc.s    V_8
        callvirt   instance bool ${T}SymbolTableRecord::get_IsDependent()
        brtrue     BT_NEXT
        ldloc.3
        ldloc.s    V_8
        call       string[] Tvxd.Meps.LibraryCad::ReadMarker(class ${T}Transaction, class ${T}BlockTableRecord)
        brtrue.s   BT_TAKE
        ldloc.3
        ldloc.s    V_8
        call       bool Tvxd.Meps.HtktPanel080::IsPanelDefinition(class ${T}Transaction, class ${T}BlockTableRecord)
        brfalse    BT_NEXT
        BT_TAKE: ldloc.3
        ldloc.s    V_7
        ldloc.s    V_4
        ldloc.s    V_5
        call       void Tvxd.Meps.Plugin::AddClosure013(class ${T}Transaction, ${OID}, ${SET}, ${LST})
        ldloc.s    V_8
        callvirt   instance bool ${T}BlockTableRecord::get_IsDynamicBlock()
        brfalse    BT_NEXT
        ldloc.s    V_8
        callvirt   instance class ${OIC} ${T}BlockTableRecord::GetAnonymousBlockIds()
        stloc.s    V_10
        ldc.i4.0
        stloc.s    V_11
        br.s       AN_CHK
        AN_LOOP: ldloc.3
        ldloc.s    V_10
        ldloc.s    V_11
        callvirt   instance ${OID} ${OIC}::get_Item(int32)
        ldloc.s    V_4
        ldloc.s    V_5
        call       void Tvxd.Meps.Plugin::AddClosure013(class ${T}Transaction, ${OID}, ${SET}, ${LST})
        ldloc.s    V_11
        ldc.i4.1
        add
        stloc.s    V_11
        AN_CHK: ldloc.s    V_11
        ldloc.s    V_10
        callvirt   instance int32 ${OIC}::get_Count()
        blt.s      AN_LOOP
        BT_NEXT: ldloc.s    V_6
        callvirt   instance bool ${T}SymbolTableEnumerator::MoveNext()
        brtrue     BT_LOOP
        ldc.i4.0
        stloc.s    V_9
        br         P_CHK
        P_LOOP: ldloc.3
        ldloc.s    V_5
        ldloc.s    V_9
        callvirt   instance !0 ${LST}::get_Item(int32)
        ldc.i4.0
        ${GETOBJ}
        castclass  ${T}BlockTableRecord
        stloc.s    V_8
        ldloc.s    V_8
        callvirt   instance bool ${T}BlockTableRecord::get_IsLayout()
        brtrue     P_INC
        ldloc.s    V_8
        callvirt   instance class ${T}BlockTableRecordEnumerator ${T}BlockTableRecord::GetEnumerator()
        stloc.s    V_15
        br.s       E_NEXT
        E_LOOP: ldloc.3
        ldloc.s    V_15
        callvirt   instance ${OID} ${T}BlockTableRecordEnumerator::get_Current()
        call       void Tvxd.Meps.BlockStyle095::Paint(class ${T}Transaction, ${OID})
        E_NEXT: ldloc.s    V_15
        callvirt   instance bool ${T}BlockTableRecordEnumerator::MoveNext()
        brtrue.s   E_LOOP
        ldloc.s    V_12
        ldc.i4.1
        add
        stloc.s    V_12
        ldloc.s    V_8
        ldc.i4.1
        ldc.i4.0
        callvirt   instance class ${OIC} ${T}BlockTableRecord::GetBlockReferenceIds(bool, bool)
        stloc.s    V_10
        ldc.i4.0
        stloc.s    V_11
        br.s       R_CHK
        R_LOOP: ldloc.3
        ldloc.s    V_10
        ldloc.s    V_11
        callvirt   instance ${OID} ${OIC}::get_Item(int32)
        call       void Tvxd.Meps.BlockStyle095::Paint(class ${T}Transaction, ${OID})
        ldloc.s    V_13
        ldc.i4.1
        add
        stloc.s    V_13
        ldloc.s    V_11
        ldc.i4.1
        add
        stloc.s    V_11
        R_CHK: ldloc.s    V_11
        ldloc.s    V_10
        callvirt   instance int32 ${OIC}::get_Count()
        blt.s      R_LOOP
        P_INC: ldloc.s    V_9
        ldc.i4.1
        add
        stloc.s    V_9
        P_CHK: ldloc.s    V_9
        ldloc.s    V_5
        callvirt   instance int32 ${LST}::get_Count()
        blt        P_LOOP
        ldloc.3
        ldloc.1
        callvirt   instance ${OID} ${T}Database::get_LayerTableId()
        ldc.i4.0
        ${GETOBJ}
        castclass  ${T}LayerTable
        callvirt   instance class ${T}SymbolTableEnumerator ${T}SymbolTable::GetEnumerator()
        stloc.s    V_6
        br         L_NEXT
        L_LOOP: ldloc.3
        ldloc.s    V_6
        callvirt   instance ${OID} ${T}SymbolTableEnumerator::get_Current()
        ldc.i4.0
        ${GETOBJ}
        castclass  ${T}LayerTableRecord
        stloc.s    V_16
        ldloc.s    V_16
        callvirt   instance bool ${T}SymbolTableRecord::get_IsDependent()
        brtrue     L_NEXT
        ldloc.s    V_16
        callvirt   instance ${LW} ${T}LayerTableRecord::get_LineWeight()
        ldc.i4.s   18
        bne.un     L_NEXT
        ldloc.s    V_16
        callvirt   instance string ${T}SymbolTableRecord::get_Name()
        stloc.s    V_17
        ldloc.s    V_17
        call       bool Tvxd.Meps.Standards012::Device018(string)
        brtrue.s   L_TAKE
        ldloc.s    V_17
        call       bool Tvxd.Meps.HtktLayer096::Known(string)
        brtrue.s   L_TAKE
        ldloc.s    V_17
        ldstr      "E-COT"
        ldc.i4.5
        call       bool [mscorlib]System.String::Equals(string, string, valuetype [mscorlib]System.StringComparison)
        brfalse    L_NEXT
        L_TAKE: ldloc.s    V_16
        callvirt   instance void ${T}DBObject::UpgradeOpen()
        ldloc.s    V_16
        ldc.i4.s   13
        callvirt   instance void ${T}LayerTableRecord::set_LineWeight(${LW})
        ldloc.s    V_14
        ldc.i4.1
        add
        stloc.s    V_14
        L_NEXT: ldloc.s    V_6
        callvirt   instance bool ${T}SymbolTableEnumerator::MoveNext()
        brtrue     L_LOOP
        ldloc.3
        callvirt   instance void ${T}Transaction::Commit()
        leave.s    TR_END
      }
      finally
      {
        ldloc.3
        callvirt   instance void [mscorlib]System.IDisposable::Dispose()
        endfinally
      }
      TR_END: ldloc.2
      callvirt   instance void [accoremgd]Autodesk.AutoCAD.EditorInput.Editor::Regen()
      ldloc.2
      ldstr      ${msgOk}
      ldloc.s    V_12
      box        [mscorlib]System.Int32
      ldloc.s    V_13
      box        [mscorlib]System.Int32
      ldloc.s    V_14
      box        [mscorlib]System.Int32
      call       string [mscorlib]System.String::Format(string, object, object, object)
      callvirt   instance void [accoremgd]Autodesk.AutoCAD.EditorInput.Editor::WriteMessage(string)
      leave.s    DONE
    }
    catch [mscorlib]System.Exception
    {
      stloc.s    V_18
      ldloc.2
      ldstr      ${msgErr}
      ldloc.s    V_18
      callvirt   instance string [mscorlib]System.Exception::get_Message()
      ldstr      "\\n"
      call       string [mscorlib]System.String::Concat(string, string, string)
      callvirt   instance void [accoremgd]Autodesk.AutoCAD.EditorInput.Editor::WriteMessage(string)
      leave.s    DONE
    }
    DONE: ret
  } // end of method Plugin::NetUpgrade013

`;
    const pluginEnd = '} // end of class Tvxd.Meps.Plugin\n';
    const at = il.indexOf(pluginEnd);
    if (at === -1 || il.indexOf(pluginEnd, at + 1) !== -1) throw new Error('Plugin class end not unique');
    il = il.slice(0, at) + methods + il.slice(at);
  }
  // ===== end R2 =====

  // Fix ildasm -nan(ind) and inf for ilasm
  il = il.replaceAll('-nan(ind)', '(00 00 00 00 00 00 F8 FF)');
  il = il.replaceAll('ldc.r8     inf', 'ldc.r8     (00 00 00 00 00 00 F0 7F)');

  fs.writeFileSync(ilPath, il, 'utf8');
  if (process.env.MEPS_KEEP_IL) fs.copyFileSync(ilPath, process.env.MEPS_KEEP_IL);
  const asmArgs = [`${sw}dll`, `${sw}quiet`];
  if (fs.existsSync(resPath)) asmArgs.push(`${sw}res=${resPath}`);
  asmArgs.push(sw === '/' ? `/out=${outDll}` : `-output=${outDll}`, ilPath);
  execFileSync(ilasm, asmArgs, { stdio: 'inherit' });
  fs.copyFileSync(outDll, dllPath);

  const newSha = sha256(dllPath);
  console.log(`Patched TVXD.Meps.dll: ${currentSha} -> ${newSha}`);

  // Update PHIEN_BAN.json and MEPS060/RELEASE.json dll_sha256 BEFORE updating SHA256SUMS.json
  for (const rel of ['PHIEN_BAN.json', path.join('MEPS060', 'RELEASE.json')]) {
    const p = path.join(releaseDir, rel);
    let txt = fs.readFileSync(p, 'utf8');
    txt = txt.replace(/"dll_sha256":\s*"[^"]+"/, `"dll_sha256":  "${newSha}"`);
    const note = 'TASK-0049 R2 (Claude): layer thiet bi dien (E-DEN..E-SDNL-TB, E-COT) va HTKT (E-HT-*) chuyen 0.13 mm, tu nang layer 0.18 cu khi chen; '
      + 'bang HTKT (sourcePanel, HtktPanel080::Apply) gan 0.13; lenh MEPS_NET013 nang dinh nghia block MEPS cu va layer 0.18 len 0.13; '
      + 'DAYCHUAN tra lai CELWEIGHT. Va IL tu DLL goc 413148dac2a2d9f9269dafa1b85e66830b1bc18689a065ae0a4c8a0ae5ffeae2 bang tools/patch_v38_013.mjs.';
    if (!txt.includes('"dll_patch_20261208"')) txt = txt.replace(/("dll_sha256":\s*"[^"]+",)/, `$1\n  "dll_patch_20261208": ${JSON.stringify(note)},`);
    fs.writeFileSync(p, txt, 'utf8');
  }

  // Update SHA256SUMS.json for DLL + modified metadata files (leaving all other entries untouched)
  const sumsPath = path.join(releaseDir, 'SHA256SUMS.json');
  const sums = JSON.parse(fs.readFileSync(sumsPath, 'utf8'));
  // Text files are hashed as the package ships them (CRLF, as a Windows checkout with core.autocrlf gives them),
  // so the result is the same whether the script runs on Windows or on a Linux checkout (LF).
  const packaged = (rel) => {
    const buf = fs.readFileSync(path.join(releaseDir, rel));
    if (rel.endsWith('.dll')) return crypto.createHash('sha256').update(buf).digest('hex');
    return crypto.createHash('sha256').update(Buffer.from(buf.toString('latin1').replace(/\r?\n/g, '\r\n'), 'latin1')).digest('hex');
  };
  for (const rel of ['MEPS060/TVXD.Meps.dll', 'PHIEN_BAN.json', 'MEPS060/RELEASE.json', 'MEPS060/WirePattern076.lsp']) {
    const entry = sums.find((x) => x.path === rel);
    if (!entry) throw new Error(`${rel} missing from SHA256SUMS.json`);
    entry.sha256 = packaged(rel);
  }
  fs.writeFileSync(sumsPath, JSON.stringify(sums), 'utf8');
  console.log('Updated PHIEN_BAN.json, MEPS060/RELEASE.json, and SHA256SUMS.json');
} finally {
  fs.rmSync(tmpDir, { recursive: true, force: true });
}
