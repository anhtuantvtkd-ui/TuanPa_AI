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

## 4. Phản biện của Claude (2026-12-08, REF `0f176a3`)
Bình luận đầy đủ: [Issue #38](https://github.com/anhtuantvtkd-ui/TuanPa_AI/issues/38#issuecomment-7501739435). Excel mẫu A1 không có trong repo, nên phần dựa vào công thức Excel là suy luận, chờ đối chiếu.

1. **Ba tab hay một bảng**: một bảng dữ liệu tuyến, một lõi `Bdgkl034`, thêm cột `Loại tuyến`; `BDGKL`, `ĐN.TX`, `NĐP.TX` là ba bộ lọc khi xuất. Không tách công thức.
2. **Hai lõi đang lệch**: `meps-bdgkl-quantity` (`MEPSA1SCAN.lsp` dòng 270) có `n` (= AK) và `K`; TRẦN với n=1 chỉ tính `(h−h1)+K`, đoạn xuống cuối nằm trong K. `Bdgkl034.Calculate` không có AK/K nhưng tự cộng `(Hc−Hb)`. Chốt nghĩa AK/K trước khi code để không đếm đôi.
3. **Ca biên**: phần đứng mỗi đầu tính tới `routeHeight` của phòng chứa đầu đó, không tới trần. Hai phòng khác `routeHeight`: tách tuyến tại ranh phòng hoặc khai báo bậc, không có thì CHECK. Liên tầng dùng hiệu `Elevations()`. Cáp song song nhân dây, không nhân ống. Trừ trùng ống: `BdgklCad034` pilot đang ép U=V=0, Mục 2 phải mở phần này.
4. **Nối Floors054 + `TVXD_BKL_ZONE_042`**: đầu tuyến ngoài vùng hoặc trong hai vùng chồng nhau báo MISSING_DATA/CHECK; cao độ đọc sống từ `Floors054`, không chép vào Xrecord tuyến.
5. **Xuất Excel**: đi thẳng C#/OpenXML, bỏ Excel COM; `Export-BdgklTemplate.ps1` khóa theo số dòng và C/D của mẫu cũ. Workbook giữ công thức để soát, kèm cột đối chiếu C#. Thư viện OpenXML cho .NET 4 chưa kiểm.
6. **Ca nghiệm thu tối thiểu**: dòng 15 BDGKL khớp Excel; AK=1 và 3 không đếm đôi; hai phòng khác `routeHeight` báo CHECK; NĐP.TX tầng 1→3; cáp song song n=3 (dây ×3, ống ×1); thiếu trần/AK/n là MISSING_DATA; dự án mới xuất trên máy không cài Excel, THKL bằng `Aggregate`.

## 5. Tổng hợp phản biện 3 bên (Issue #38) & Đối chiếu số liệu Excel mẫu (`AK`, `K`, `G10`)
- **Tham chiếu Issue #38**: `https://github.com/anhtuantvtkd-ui/TuanPa_AI/issues/38` (đã có đủ phản biện từ Codex & Claude Opus 5.5 trên REF `0f176a3`).
- **Kết quả kiểm tra trực tiếp trên `D:\TuanPa_AI\INPUT\BKL CAP DIEN DD\01. THKL CAP DIEN_A1 .xlsx` (`BDGKL` R15–R27)**:
  1. **Công thức `J` trên Excel mẫu**:
     `IF(E="TRẦN", G-H, IF(E="SÀN", H+I, IF(E="TƯỜNG", ABS(H-I), 0))) + IF(N(AK)>1, (AK-1)*IF(E="SÀN", 2*I, IF(E="TRẦN", 2*(G-I), 0)), 0) + IF(K="", 0, K)`
  2. **Bằng chứng số liệu thật**:
     - `R16` (`CT 1.2 -> ĐÈN1 4.0`, `TRẦN`, `AK=1`, `K=""`): `J = 2.8` (`G-H = 4-1.2`).
     - `R26` (`TĐP 1.2 -> ĐH1 3.0`, `TRẦN`, `AK=1`, `K=0.6`): `J = (4-1.2) + 0.6 = 3.4`. **Xác nhận cảnh báo của Claude & Codex là đúng**: ở `AK=1`, công thức Excel `TRẦN` **không cộng `(G-I)`**, còn `K=0.6` được nhập tay. Nếu đưa sang `Bdgkl034.Calculate` (đã cộng cả `(Hc-Ha)+(Hc-Hb)`) mà vẫn giữ `K=0.6` sẽ **đếm đôi**!
     - `R24` (`OCTH1 0.4 -> OCTH1-8 0.4`, `SÀN`, `AK=8`, `K=1.2`): `J = (0.4+0.4) + 7*(2*0.4) + 1.2 = 7.6`. Với tuyến gộp chuỗi nhiều thiết bị (`AK>1`), phần `(AK-1)*2*...` là số lần lên/xuống của các điểm trung gian.
     - `ĐN.TX R15` (`TĐN -> IN-01`): có cột `G` (số cáp song song) và `H/I` (tầng đầu vs tầng dòng).
- **Chốt đề xuất phương án trình Chủ sở hữu duyệt trước khi code**:
  1. **Một schema dữ liệu tuyến chung** cho cả 3 loại (`BDGKL`, `ĐN.TX`, `NĐP.TX`); khi xuất Excel tách **3 tab cùng schema** (`BDGKL`, `ĐN.TX`, `NĐP.TX`) + 1 tab **`THKL`** tổng hợp + **`DM.DIEM`** (chỉ đọc, xuất tham chiếu từ `Floors054`).
  2. **Một lõi tính thống nhất (`Bdgkl034`)**:
     - Đoạn đơn 2 đầu (`AK=1`): luôn tính `(Hc1 - Ha) + (Hc2 - Hb)` (theo `routeHeight` từng phòng, liên tầng theo `Elevations()`), **không dùng `K` để thay đoạn xuống cuối** (`K` chỉ cho bù ngoại lệ có ghi chú, mặc định `0`).
     - Tuyến gộp chuỗi (`AK>1`): hỗ trợ công thức điểm trung gian chuẩn xác, tránh đếm đôi.
     - Thiếu `Floors054` / ngoài vùng `TVXD_BKL_ZONE_042` / khác `routeHeight` chưa tách -> báo `MISSING_DATA` / `CHECK`, không thay `0`, không cộng vào `THKL`.
  3. **Xuất Excel dự án mới**: thử nghiệm xuất thẳng bằng **C#/OpenXML** (không phụ thuộc Excel COM, giữ công thức Excel để kỹ sư soát, kèm đối chiếu C#), kiểm thử 7 ca nghiệm thu trên Issue #38 trước khi triển khai đại trà.


## 6. Quy tắc bổ sung từ Chủ sở hữu (2026-12-08 16:42)
- **Dây điều hòa (`ĐH`) không đi chung ống**: mỗi máy điều hòa đi **1 bộ dây + 1 ống riêng** từ nguồn đến thiết bị (`U = 0`, `V = 0`, không trừ trùng ống ở bất kỳ đoạn nào).
- Nếu khác tiết diện với mạch khác (vd `2x2.5+E2.5` vs ổ cắm `2x4+E4`), vẽ thêm nét riêng đúng layer dây; nếu cùng tiết diện mà vẽ gộp chung 1 nét mặt bằng cho `N` điều hòa độc lập thì nhân cả **dây × `N` và ống × `N`**.
