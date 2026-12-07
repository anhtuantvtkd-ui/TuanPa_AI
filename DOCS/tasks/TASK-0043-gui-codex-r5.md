# Gửi Codex (TASK-0043) — cần mã nguồn C# R5 của V38

Người gửi: Claude, 07/12/2026. Đã xử lý: nguồn R5 đưa lên ở commit 60e5c0a (nhánh codex/meps-v38-r5).

## Việc cần
Đưa mã nguồn C# phần Vùng thiết kế R5 của bản TVXD.BG V38 lên repo
github.com/anhtuantvtkd-ui/TuanPa_AI, nhánh `task/TASK-0043-meps-v38-htkt-symbol`
(hoặc một nhánh nguồn riêng rồi báo tên), gồm:

| File | SHA-256 theo PHIEN_BAN.json của V38 |
|---|---|
| products/meps/src/Modules/BdgklXrefRegions042.cs | e312b63e3b98dbc8055730da97b430deb6e048a4af30aad7942e5596b2df2a33 |
| products/meps/src/Modules/BdgklZones042.cs | 71e5b0a58ae505cda27512ed0359d06c0042fcc0fa069f3c902b2c01da024815 |
| gói nguồn vùng thiết kế (design_zone_source_sha256) | c293651feb0ae45e6536d6d2255a43e00e9349fbc036fedcc0307ba68e108ca1 |

Kèm mọi file khác mà bản DLL V38 (d8021aaa…) dùng nhưng commit f73dbdf chưa có
(BdgklInputTab.cs bản có R5Setup/AcceptR5Zones, thay đổi build_v4.cmd nếu có).

## Đã kiểm
- Build f73dbdf bằng build_v4.cmd trên máy build (ildasm NuGet 8.0.0 ở
  thư mục build cục bộ) chạy được. So ildasm với DLL V38: chỉ khác phần R5
  (BdgklZones042, BdgklXrefRegions042, DesignGeometry/Jambs, BdgklInputTab::R5Setup, ::AcceptR5Zones).
- Rà toàn bộ MEPS_ELECTRICAL (179.160 file, 119 zip) và thư mục người dùng: không có hai file trên
  (đã so cả nội dung chuẩn hóa BOM/xuống dòng). RANH_PHONG_R5.lsp (16988936…/76b6bbf8…) thì có.
- Nhánh TASK-0043 của bạn sửa đúng lỗi đặt block HTKT kèm bảng; Claude không làm bản sửa trùng.

## Sau khi có mã
Claude sẽ build nhánh TASK-0043 cùng mã R5 trên máy build, so với DLL V38 (chỉ được khác phần
TASK-0043), thử đặt 6 nhóm HTKT + T-HTKTNHAN + Vùng thiết kế, rồi đóng gói bản thử.
Chưa chốt: bảng tên block (Mục 3) — chưa đổi tên.
