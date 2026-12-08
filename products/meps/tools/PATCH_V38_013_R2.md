# TASK-0049 R2: nét 0,13 mm cho layer, bảng HTKT và block đã đặt

Bản vá nối tiếp `patch_v38_013.mjs` (TASK-0049, DLL `d02191fab…`). Chủ dự án duyệt 4 đề xuất trong rà soát PR #36 ngày 08/12/2026. Script vẫn đi từ DLL gốc gói #39 `413148dac…` và áp cả phần TASK-0049 lẫn phần R2.

## Thay đổi

| # | Vị trí (IL) | Trước | Sau |
|---|---|---|---|
| 1 | `Standards012::Layers` | 10 layer thiết bị điện (`DeviceLayers018`: E-DEN, E-QUAT, E-CT, E-OC, E-TU, E-TB, E-DH, E-NHE, E-BAOCHAY, E-SDNL-TB) và E-COT có hồ sơ 0,18 mm | Hồ sơ 0,13 mm |
| 1 | `StandardsCad012::UpgradeDeviceWeight` | Chỉ nâng nét cũ của T_CHUAN (0,25/0,30) lên 0,18 | Layer hồ sơ 0,13: layer có sẵn ở 0,18 (V38 trước R2) hoặc ở nét cũ T_CHUAN được nâng lên 0,13 khi chèn. Các thuộc tính khác vẫn phải khớp. Không còn báo "độ đậm 13 ≠ 18" |
| 1 | `HtktLayer096::Ensure` | Layer E-HT-* có sẵn khác 0,18 thì dừng chèn; layer mới 0,18 | Layer có sẵn ở 0,18 được nâng lên 0,13 trong cùng giao dịch; layer 0,13 được chấp nhận; layer mới 0,13; mô tả và thông báo ghi 0,13 |
| 2 | `Plugin::NetUpgrade013` (lệnh mới `MEPS_NET013`) | Không có | Nâng mọi định nghĩa block MEPS đã có trong bản vẽ (có dấu MEPS hoặc là bảng HTKT, kèm khối lồng và bản sao động ẩn danh), các block đã đặt và thuộc tính của chúng, cùng layer thiết bị điện/HTKT đang 0,18 lên 0,13. Một lần Undo hoàn tác cả lệnh |
| 3 | `MEPS060/WirePattern076.lsp` (`DAYCHUAN`) | Đặt `CELWEIGHT 20` rồi để nguyên | Lưu `CELWEIGHT` cũ, đặt 20 để vẽ dây, tự trả lại khi bắt đầu một lệnh khác ngoài LINE/PLINE/ZOOM/PAN/REGEN/U/UNDO/REDO (ví dụ INSERT, BEDIT, QSAVE) |
| 4 | `LibraryCad06::Insert` (overload có `sourcePanel`) | Nhánh `sourcePanel=true` bỏ qua `BlockStyle095::Apply`, kiểm `Issue` và gán 0,13 cho reference/attribute | Không bỏ qua bước nào (4 cổng `brtrue` thay bằng `pop`) |
| 4 | `HtktPanel080::Apply` | Reference thân bảng gán ByBlock (-2) hoặc 0,18 | 0,13 |

`TextWrite110` và `Tbl155` (chữ, bảng biểu) giữ nguyên vì không thuộc luồng block.

## Mã C# tương ứng

Repo không có nguồn C# của `HtktLayer096`, `HtktPanel080`, `Standards012::Layers` bản V38 và `UpgradeDeviceWeight`; các hàm này chỉ có ở dạng IL. Phần sửa nằm trong `patch_v38_013.mjs`, mỗi sửa đổi được giới hạn trong đúng một method. Lệnh mới tương đương đoạn C# sau:

```csharp
[CommandMethod("MEPS_NET013")]
public static void NetUpgrade013(){
  var doc=Application.DocumentManager.MdiActiveDocument;if(doc==null)return;var db=doc.Database;var ed=doc.Editor;int defs=0,refs=0,layers=0;
  try{using(var tr=db.TransactionManager.StartTransaction()){
    var seen=new HashSet<ObjectId>();var list=new List<ObjectId>();
    foreach(ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead)){var b=(BlockTableRecord)tr.GetObject(id,OpenMode.ForRead);
      if(b.IsLayout||b.IsFromExternalReference||b.IsDependent)continue;
      if(LibraryCad.ReadMarker(tr,b)==null&&!HtktPanel080.IsPanelDefinition(tr,b))continue;
      AddClosure013(tr,id,seen,list);if(b.IsDynamicBlock)foreach(ObjectId a in b.GetAnonymousBlockIds())AddClosure013(tr,a,seen,list);}
    foreach(var d in list){var b=(BlockTableRecord)tr.GetObject(d,OpenMode.ForRead);if(b.IsLayout)continue;
      foreach(ObjectId e in b)BlockStyle095.Paint(tr,e);defs++;                       // thực thể, attribute, đỉnh polyline cũ, dim → 0,13
      foreach(ObjectId r in b.GetBlockReferenceIds(true,false)){BlockStyle095.Paint(tr,r);refs++;}}
    foreach(ObjectId lid in (LayerTable)tr.GetObject(db.LayerTableId,OpenMode.ForRead)){var l=(LayerTableRecord)tr.GetObject(lid,OpenMode.ForRead);
      if(l.IsDependent||l.LineWeight!=LineWeight.LineWeight018)continue;
      if(Standards012.Device018(l.Name)||HtktLayer096.Known(l.Name)||string.Equals(l.Name,"E-COT",StringComparison.OrdinalIgnoreCase)){l.UpgradeOpen();l.LineWeight=LineWeight.LineWeight013;layers++;}}
    tr.Commit();}
   ed.Regen();ed.WriteMessage(string.Format("\nMEPS_NET013: {0} định nghĩa khối, {1} khối/thuộc tính đã đặt, {2} layer đưa về 0.13 mm.\n",defs,refs,layers));}
  catch(Exception ex){ed.WriteMessage("\nMEPS_NET013 lỗi, chưa thay đổi bản vẽ: "+ex.Message+"\n");}}
```

`BlockStyle095::Paint` và `HtktLayer096::Known` được đổi từ `private` sang `assembly` để lệnh gọi được.

## Dựng lại

Windows (công cụ NETFX như `BUILD_V38.md`):

```powershell
git show 909a7a3:products/meps/release/TVXD.BG_V4/MEPS060/TVXD.Meps.dll > $env:TEMP\base413.dll
$env:MEPS_BASE_DLL="$env:TEMP\base413.dll"; node products\meps\tools\patch_v38_013.mjs
```

Linux (bản R2 dựng theo cách này): tải NuGet `runtime.linux-x64.Microsoft.NETCore.ILDAsm` và `…ILAsm` 8.0.0, đặt `MEPS_ILDASM`, `MEPS_ILASM`, `MEPS_BASE_DLL` rồi chạy cùng lệnh `node`. Đặt thêm `MEPS_KEEP_IL=<tệp>` để giữ IL đã vá khi cần soát. ilasm không cho kết quả tất định (MVID), nên mỗi lần dựng ra SHA khác. Bản giao kiểm thử là DLL đã commit.

## Kiểm thử trên AutoCAD 2021

Biên dịch `products/meps/test/VerifyR2Task0049.cs` như fixture `VerifyInsert013Task0049.cs`. Trên bản vẽ mm mới:

```text
TASK0049R2_LAYER
TASK0049R2_NET013
TASK0049_VERIFY_ALL
VERIFY_SYMBOL_0043
```

Kiểm tay thêm: gắn bảng HTKT bằng `T-HTKTNHAN` trên một ký hiệu HTKT vừa đặt; chạy `DAYCHUAN`, vẽ một PLINE, rồi `INSERT` một block và xem `CELWEIGHT` đã trở về giá trị cũ; chạy `MEPS_NET013` trên một bản vẽ V37/V38 cũ rồi `U`.
