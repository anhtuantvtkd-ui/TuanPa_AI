# TASK-0050 — Định hướng bóc khối lượng dây & ống dự án mới (mẫu A1)

- **Ngày lập**: 2026-12-08
- **Người lập**: Gemini (Coordinator) theo yêu cầu Chủ sở hữu Phùng Anh Tuấn
- **Người nhận**: Codex, Claude & Chủ sở hữu Phùng Anh Tuấn
- **Tham chiếu mẫu thực tế**: `D:\TuanPa_AI\INPUT\BKL CAP DIEN DD\`
  - `01. THKL CAP DIEN_A1 .xlsx` (6 sheets: `ĐN.TX`, `BDGKL`, `DM.DIEM`, `NĐP.TX`, `THKL`...)
  - `CAP DIEN DL QUE VO.dwg` (`INSUNITS=Millimeters`, block `TVXD_E_*`, layer `E-DAY-*`, `TVXD_MEPS_IDENTITY_015`, `TVXD_SDNL_SETS153`)
- **Mã nguồn V38 đã đối chiếu**:
  - `products/meps/src/Modules/Floors054.cs` (`Floor054`, `Room054`, `Elevations()`)
  - `products/meps/src/Modules/Route034.cs` (`RouteConfig034`, `RouteScan034`)
  - `products/meps/src/Modules/Bdgkl034.cs` (`BdgklInput034`, `Bdgkl034.Calculate`, `Bdgkl034.Aggregate`)
  - `products/meps/src/Modules/BdgklCad034.cs` (`BdgklCad034.ScanModel`)
  - `products/meps/src/Modules/BdgklZones042.cs` (`TVXD_BKL_ZONE_042`)
  - `products/meps/release/TVXD.BG_V4/MEPS060/MEPSA1SCAN.lsp` (`c:MEPSA1SCAN`, `c:MEPSBDGKL`, `c:MEPSBDGKLZONE`)
  - `products/meps/release/TVXD.BG_V4/MEPS060/Export-BdgklTemplate.ps1`

## 1. Kết quả đối chiếu giữa mẫu A1 và code V38
1. **Phần đã có trong V38**:
   - `INPUT BKL` (`Floors054` + `ElevationSection032` + `DeviceHeightsDialog033` + `PipeRulesPanel041`): đã lưu cao độ tầng, `H sàn→trần`, cao độ thiết bị theo phòng và 202 quy cách ống (`BDGKL_DANH_MUC_PVC.tsv`) vào DWG.
   - `BdgklZones042`: đã gắn ranh tầng/phòng `TVXD_BKL_ZONE_042`.
   - `Bdgkl034.Calculate`: đã tính `F` (ngang), `J` (đứng theo `TRẦN`/`SÀN`/`TƯỜNG`), `L` (dây chờ), `M = F + J + L`, trừ trùng ống `U`/`V`, tách ống chìm/nổi, nhân hệ số `k`.
2. **Khoảng hở còn thiếu để dùng cho dự án mới**:
   - `BdgklCad034.ScanModel` chưa đọc `Floors054` (vẫn lấy cao độ trần và đầu/cuối nhập tay theo từng tuyến).
   - `Bdgkl034.Calculate` chưa có 3 tham số có trong Excel mẫu A1:
     - Tuyến **liên tầng** (`Tầng đầu != Tầng cuối` như `ĐN.TX`, `NĐP.TX`).
     - **`Số lần lên/xuống` (`AK`)**: công thức `(AK-1)*2*...` trong `BDGKL`.
     - **`Số cáp song song` (`G10`)** trong `ĐN.TX`.
   - `Export-BdgklTemplate.ps1` đang khóa cứng đối chiếu theo dòng có sẵn (`C`, `D`, `TEMPLATE_F`) trong Excel mẫu, chưa tự sinh dòng mới cho dự án mới.

## 2. Đề xuất chỉnh bảng Excel & đầu mục triển khai
1. **Bớt nhập tay trong Excel**:
   - Bỏ nhập tay `DM.DIEM` và bảng tra đầu sheet `BDGKL` (chỉ xuất giá trị tham chiếu read-only từ `Floors054` & `PipeRulesPanel041`).
   - Thống nhất 1 schema cột chung cho `BDGKL`, `ĐN.TX`, `NĐP.TX` (có thêm `Tầng đầu/cuối`, `Số lần lên/xuống`, `Số cáp song song`, `Trừ trùng ống`).
2. **Đầu mục triển khai đề xuất**:
   - **Mục 1**: Chốt schema Excel mới (tự sinh dòng theo Tầng -> Phòng -> Lộ -> Tuyến, tổng hợp sang `THKL`).
   - **Mục 2**: Nâng `Bdgkl034.cs` + `BdgklCad034.cs` đọc tự động `Floors054` theo vùng `TVXD_BKL_ZONE_042`, bổ sung liên tầng + `AK` + số cáp song song (`MISSING_DATA` khi thiếu, không thay bằng `0`).
   - **Mục 3**: Nối lệnh quét `MEPSA1SCAN` / C# export trực tiếp ra workbook mới.

## 3. Câu hỏi mở gửi Codex & Claude trước khi viết code
1. Có đồng ý giữ 1 schema cột thống nhất cho cả 3 phần (`BDGKL` điện phòng, `ĐN.TX` điện nhẹ, `NĐP.TX` trục nguồn) hay tách công thức riêng cho `ĐN.TX` / `NĐP.TX`?
2. Khi một tuyến đi qua 2 phòng có `ceilingHeight` / `routeHeight` khác nhau trong `Floors054`, điểm đầu và điểm cuối dùng trần riêng từng phòng hay chọn 1 trần tham chiếu?
3. Lộ trình xuất Excel mới: dùng `Export-BdgklTemplate.ps1` mở rộng hay xuất trực tiếp từ C# (hoặc Python/OpenXML) không phụ thuộc Excel COM?
