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

function sha256(file) {
  return crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex');
}

function replaceExact(text, target, replacement, label) {
  const idx = text.indexOf(target);
  if (idx === -1) throw new Error(`Patch target not found: ${label}`);
  if (text.indexOf(target, idx + target.length) !== -1) {
    throw new Error(`Patch target matched multiple times: ${label}`);
  }
  return text.slice(0, idx) + replacement + text.slice(idx + target.length);
}

const currentSha = sha256(dllPath);
if (currentSha !== BASELINE_DLL_SHA256) {
  throw new Error(`Expected baseline V38 DLL SHA ${BASELINE_DLL_SHA256}, got ${currentSha}`);
}

const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'tvxd-v38-013-'));
try {
  const ilPath = path.join(tmpDir, 'v38.il');
  const resPath = path.join(tmpDir, 'v38.res');
  const outDll = path.join(tmpDir, 'TVXD.Meps.dll');

  execFileSync(ildasm, [`/out=${ilPath}`, dllPath], { stdio: 'inherit' });
  let il = fs.readFileSync(ilPath, 'utf8');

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

  // Fix ildasm -nan(ind) and inf for ilasm
  il = il.replaceAll('-nan(ind)', '(00 00 00 00 00 00 F8 FF)');
  il = il.replaceAll('ldc.r8     inf', 'ldc.r8     (00 00 00 00 00 00 F0 7F)');

  fs.writeFileSync(ilPath, il, 'utf8');
  execFileSync(ilasm, ['/dll', '/quiet', `/res=${resPath}`, `/out=${outDll}`, ilPath], { stdio: 'inherit' });
  fs.copyFileSync(outDll, dllPath);

  const newSha = sha256(dllPath);
  console.log(`Patched TVXD.Meps.dll: ${currentSha} -> ${newSha}`);

  // Update PHIEN_BAN.json and MEPS060/RELEASE.json dll_sha256 BEFORE updating SHA256SUMS.json
  for (const rel of ['PHIEN_BAN.json', path.join('MEPS060', 'RELEASE.json')]) {
    const p = path.join(releaseDir, rel);
    let txt = fs.readFileSync(p, 'utf8');
    txt = txt.replace(/"dll_sha256":\s*"[^"]+"/, `"dll_sha256":  "${newSha}"`);
    fs.writeFileSync(p, txt, 'utf8');
  }

  // Update SHA256SUMS.json for DLL + modified metadata files (leaving all other entries untouched)
  const sumsPath = path.join(releaseDir, 'SHA256SUMS.json');
  const sums = JSON.parse(fs.readFileSync(sumsPath, 'utf8'));
  for (const rel of ['MEPS060/TVXD.Meps.dll', 'PHIEN_BAN.json', 'MEPS060/RELEASE.json']) {
    const entry = sums.find((x) => x.path === rel);
    if (!entry) throw new Error(`${rel} missing from SHA256SUMS.json`);
    entry.sha256 = sha256(path.join(releaseDir, rel));
  }
  fs.writeFileSync(sumsPath, JSON.stringify(sums), 'utf8');
  console.log('Updated PHIEN_BAN.json, MEPS060/RELEASE.json, and SHA256SUMS.json');
} finally {
  fs.rmSync(tmpDir, { recursive: true, force: true });
}
