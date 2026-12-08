# TASK-0050 — Số liệu quét toàn bộ 2 file mẫu A1 (`01. THKL CAP DIEN_A1 .xlsx` & `CAP DIEN DL QUE VO.dwg`)

Tài liệu này cung cấp số liệu thật từ 2 file mẫu cục bộ (không commit file `.xlsx`/`.dwg` gốc vào repo) để **Claude, Codex và Gemini** cùng dùng chung một nền dữ liệu khi chốt phương án `TASK-0050`.

## 1. Kết quả quét toàn bộ 5 sheet trong `01. THKL CAP DIEN_A1 .xlsx`

1. **`BDGKL` (1.144 dòng — điện trong phòng/tầng)**:
   - **208 dòng tuyến có hướng đi**: `TRẦN` = 121, `SÀN` = 47, `TƯỜNG` = 40.
   - **`AK > 1`** (tuyến gộp chuỗi nhiều điểm): **13 dòng** (vd `R24` `OCTH1 -> OCTH1-8`, `SÀN`, `AK=8`, `K24 = 0.2*6 = 1.2`, `J = 7.6`).
   - **`K` khác rỗng**: **82 dòng** (vd `R26` `TĐP 1.2 -> ĐH1 3.0`, `TRẦN`, `AK=1`, `K26 = 0.6`, không có ghi chú, `J = 3.4`).
   - **Công thức cột `J` (đoạn đứng)**:
     `IF(OR(F="",NOT(ISNUMBER(H)),NOT(ISNUMBER(I))),0,IF(E="TRẦN",G-H,IF(E="SÀN",H+I,IF(E="TƯỜNG",ABS(H-I),0)))+IF(N(AK)>1,(AK-1)*IF(E="SÀN",2*I,IF(E="TRẦN",2*(G-I),0)),0)+IF(K="",0,K))`
   - **Trừ trùng ống (`V`, `W`, `X`, `Y`)**: `X = F - V`, `Y = J - W` (vd `R277`: `V277 = F277`, `W277 = J277`).
   - **Tách ống chìm / nổi (`Z..AD`)**: `Z..AC` (ống chìm) = `Y + IF(E="TƯỜNG", X, 0)`; `AD..` (ống nổi) = `IF(E<>"TƯỜNG", X, 0)`.
   - **Cỡ ống (`U`)**: `INDEX($R$5:$V$5, MATCH(O, $R$4:$V$4, 0))`.
   - **Trạng thái (`AH`)**: `CHECK` nếu `H/I="SAI MÃ"` hoặc `X<0`/`Y<0`; `MISSING DATA` nếu thiếu `C,D,E,F,O,H,I`; ngược lại `PASS`.

2. **`ĐN.TX` (810 dòng — điện nhẹ LAN/CAM/WIFI)**:
   - **`G > 1` (số cáp song song)**: `0` dòng (toàn bộ `G=1` trong mẫu này).
   - **Liên tầng (`H != I`, tầng đầu khác tầng dòng)**: **55 dòng**.
   - **Lưu ý tương thích OpenXML**: `R389..R391` dùng hàm Excel 365 `_xlfn.UNIQUE(_xlfn._xlws.FILTER(...))` để đếm đầu ra `IN`/`CAM`/`WIFI`. Khi xuất bằng OpenXML cho Excel 2016/2019/2021 cần tránh hàm `_xlfn.*` (tính sẵn từ C# hoặc dùng `COUNTIFS`/`SUMIFS`).

3. **`NĐP.TX` (269 dòng — cấp nguồn tủ nhánh `TDT -> T1.1/T2.1`)**:
   - Công thức: `I = ABS(F-G)`, `J = ABS(F-H)`, `K = IF(E=0,0,I+J)`, `N = L*M`, `O = E+K+N`; có dòng tổng nhân hệ số dự phòng `1.05` (`R25`) và `1.01` (`R232`).

4. **`DM.DIEM` (46 dòng)** & **`THKL` (65 dòng)**:
   - `DM.DIEM`: danh mục mã điểm `A6:A45` (`CỐ ĐỊNH` / `THEO TRẦN`) và bảng tầng `J6:M13` (`Sử dụng = CÓ/KHÔNG`, `H sàn→trần`, `Cao độ sàn HT`).
   - `THKL`: bảng tổng hợp thiết bị đóng cắt, tủ, dây, ống (giá trị tĩnh ở mẫu này).

## 2. Kết quả quét `CAP DIEN DL QUE VO.dwg` qua RTK (AutoCAD 2021)
- `INSUNITS = Millimeters`, `2.610` entity có XData, NOD có `TVXD_LIGHTING_120`, `TVXD_MEPS_IDENTITY_015`, `TVXD_SDNL_SETS153` (chưa có `Floors054` và `TVXD_BKL_ZONE_042`).
- Tổng hợp curve theo layer dây:
  - `E-DAY-PVC-1P5`: `176` đoạn (`607.82 m`)
  - `E-DAY-PVC-4`: `78` đoạn (`226.45 m`)
  - `E-DAY-PVC-2P5`: `53` đoạn (`238.12 m`)
  - `E-DAY-PVC-6`: `7` đoạn (`26.59 m`)
  - `E-DAY-XLPE-4X6`: `2` đoạn (`1.96 m`)
  - Layer cũ chưa chuẩn hóa: `Day cset` (`10` đoạn, `3.21 m`), `1-Day nguon CCTV` (`2` đoạn, `14.37 m`).
- Kiểm tra lân cận nhãn `T1.1` (`MText` tại `126604.77, -372660.26, 0`): có `20` đoạn `E-DAY-PVC-2P5` (`68.53 m`) và `4` đoạn `E-DAY-PVC-4` (`11.97 m`) trong bán kính `12 m` — khẳng định cần ranh vùng `TVXD_BKL_ZONE_042` để cắt/gán chính xác tuyến theo từng phòng.
