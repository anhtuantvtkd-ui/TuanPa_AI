# Kho kiến thức đã kiểm chứng

Đây là bộ nhớ kỹ thuật dùng chung cho Gemini, Codex và người điều phối. Chỉ ghi bài học có bằng chứng từ test, review, log native hoặc quyết định của chủ sở hữu.

## Cách sử dụng

1. Đọc mục liên quan trước khi sửa.
2. Khi phát hiện lỗi lặp lại, thêm một mục theo mẫu.
3. Mỗi mục phải có bằng chứng và test ngăn tái diễn.
4. Không ghi transcript, phỏng đoán chưa kiểm chứng hoặc secrets.

## Quy tắc đã xác nhận

### MEPS / T-TOADO: giữ landing point qua refresh

- **Phát hiện**: MLeader đứng bị drift khi chạy `T-TOADOREFRESH` nhiều lần.
- **Nguyên nhân**: `GetLastVertex(0)` là `endPt` của leader đứng, không phải landing point ban đầu.
- **Quy tắc**: Không dùng vertex cuối làm landing nếu hình học tạo thêm đoạn trung gian. Lưu landing gốc trong XData hoặc khôi phục bằng phép biến đổi xác định.
- **Bằng chứng**: TASK-0016, test DWG thật và log native do Gemini cung cấp.
- **Regression**: Refresh lặp ở 90° và 270° phải có drift bằng 0.
- **Trạng thái**: Đã áp dụng bản sửa; cần native re-test sau mỗi thay đổi liên quan.

### MEPS / T-TOADO: review hình học phải kiểm tra hành vi, không chỉ tọa độ tĩnh

- **Quy tắc**: Test phải bao phủ Explode, vị trí X/Y, vị trí stem, refresh lặp và các góc thuận/ngược.
- **Bằng chứng**: TASK-0016 đã phát hiện test rotation-only không đủ.
- **Regression**: Không gọi PASS nếu chỉ kiểm tra Rotation 90°.

### MEPS / Palette: kiểm cả callback và dispatch

- **Bằng chứng** TASK-0025, commit `4864292eb24a69bcf0b2e6763a9c1762db71a263`. WinForms gọi đúng callback cho 10/10 mục, trong khi IL của cả hai DLL cho thấy `T-KLHD` bị bộ lọc dispatch từ chối. [Báo cáo](DOCS/tasks/TASK-0025-codex-verification-report.md)
- **Test hồi quy cần có** Dùng fixture AutoCAD để bấm từng mục và xác nhận lệnh chạy đúng một lần. Đo cả nhãn và vùng vẽ của nút sau khi hook layout chạy.

- **Kiểm chứng bổ sung TASK-0025** Bản vá `5bdd390eb926dfe39b591bdfdf9168da9cc35e16` cho thấy có thể kiểm `Allowed` trên DLL release trong AutoCAD Core Console và bắt `LispWillStart` sau `Dispatch` với request sẵn sàng. Ca hồi quy ở ranh giới này kiểm mã mới, mã cũ, mã bị từ chối và LISP thực sự được kích hoạt. Lượt bấm Palette từ trạng thái chưa nạp LISP cần thử trong host desktop. [Bằng chứng](DOCS/tasks/TASK-0025-codex-verification-report.md#verification-status-resolved)

### MEPS / INPUT BKL: kiểm điểm gắn tab trong DLL đã ráp

- **Bằng chứng** TASK-0030, nền triển khai `fbd20b2b243350f6fc9ae736f021cb617ad3538f`. ILDasm xác nhận `BdgklReport034::.ctor` gọi `AttachToTabControl(Tabs)` đúng một lần ngay sau khi thêm `PipeTab` trong DLL SHA256 `9dc946c24db60631b9151da0f404c5ff8b65a05b41375c4c63432c6008176816`.
- **Kiểm tra hồi quy** Build phải dừng khi số hook khác một. Khi kiểm bản DLL, đối chiếu vị trí gọi trong constructor. Kiểm giao diện và lưu DWG trong AutoCAD vẫn đang chờ.
- **TASK-0030 (HEAD 1dc89ed0e85e8fe2610bc3e2c298cddacfd2b410)** Scope return buffering to the target IL class. Global buffering leaked returns from replaced classes into the merged IL and broke ILAsm. V4 rebuilt successfully after scoping to FloorsUi054. ILDasm confirms one call at IL_0717 before ret and one retained call in BdgklReport034. See work-items/TASK-0030.json for the DLL hash.

### MEPS / WinForms DeviceHeightsDialog033: giữ nguyên độ chính xác ô chưa sửa và chắn chuyển tab khi nhập lỗi (`TASK-0033`)

- **Phát hiện (Codex `gpt-6.2-sol`)**: Nút `Lưu` hoặc `Enter` trên các `TextBox` hiển thị 3 chữ số thập phân sẽ làm tròn số gốc >3 chữ số và biến giá trị dùng chung thành `RIÊNG PHÒNG` nếu parse lại toàn bộ ô chưa sửa; đồng thời double-click trên bảng ma trận vẫn đổi view nếu không kiểm tra kết quả bool của hàm commit.
- **Quy tắc**: Chỉ commit các ô có trong `dirtyEditors` (kể cả khi bấm `Enter`), parse qua `Floors054.Number` (không tự `Replace("+","")`), và mọi thao tác chuyển chế độ/tầng/phòng/view (`SelectMatrixCell`) phải trả về `bool` để chặn chuyển view khi dữ liệu đang lỗi.
- **Bằng chứng**: `TestDeviceHeights033.exe` (1.2345 preserved, Enter untouched inherited, `'1+2'` blocks Matrix double-click + valid double-click switches back) và Codex `01a23c2c` **VERDICT: PASS** trên DLL `02d4d66d53e741f37d88bf67a34b32ef5da4a7af9715b9339695ed84813dcf0e`.


### MEPS / Đóng gói OUTPUT: đối chiếu `MEPS060/*` với `SHA256SUMS.json` (`Unlisted=0, Mismatch=0`)

- **Phát hiện**: Khi đóng gói `27. TVXD.BG V27`, bộ cài `CAI_DAT.exe` báo `CHUA CAI XONG: Unlisted payload file: MEPS060/LIBRARY_0_6/catalog.json.bak` do thư mục `products/meps/release/TVXD.BG_V4/MEPS060/LIBRARY_0_6/` còn sót 24 file `.bak` không có trong `SHA256SUMS.json`.
- **Quy tắc**: Trước khi bàn giao bất kỳ bản mới nào vào `D:\OneDrive\TuanPa_AI\OUTPUT\`, **bắt buộc** kiểm tra đối chiếu toàn bộ file thực tế trong `MEPS060\` với `SHA256SUMS.json` (`Unlisted=0` và `Mismatch=0`), không để sót file `.bak` hoặc file lạ ngoài manifest.
- **Bằng chứng**: Kiểm toán `27. TVXD.BG V27` tìm ra đúng 24 file `.bak` unlisted (`0` mismatch trên 356 mục); sau khi xóa ở cả `TVXD.BG_V4\MEPS060` và `27. TVXD.BG V27\MEPS060`, chạy lại kiểm tra đạt `Unlisted=0 Mismatch=0`.

### MEPS / Vùng bóc A1: dò lớp theo block nguồn đã chọn

Layer của bản điện đã bind có tiền tố nguồn, còn layer 0 trong block kế thừa layer của block chèn. Dò theo block nguồn và giữ tên layer đầy đủ để tránh lấy nhầm lớp đồng tên ở Xref khác. Kiểm hồi quy với `products/meps/test/TestZoneRepair042.cs` trên AutoCAD 2021. TASK-0042, commit `6295032fc0e739662a1731b02e3f82c98069a2b0`.

### MEPS / Thư viện chuẩn V34+: dùng thư viện đơn `MEPS060/LIBRARY/` (295 mục)
- **Quyết định (Chủ sở hữu Phùng Anh Tuấn, V34)**: Dùng cấu trúc thư viện đơn `MEPS060/LIBRARY/` (264 file, `MEPS_LIBRARY_PATH.txt = LIBRARY`) thay cho cấu trúc tách `LIBRARY_0_6` + `HTKT_LIBRARY` (325 file).
- **Bằng chứng**: Đối chiếu V34 vs V33 cho thấy toàn bộ 30 block trong `HTKT_LIBRARY` đều đã có trong `LIBRARY/blocks` (123 blocks, `MISSING=0`), bản V34 mở trong AutoCAD đủ block và gọn hơn; `build_v4.cmd` cập nhật `SHA256SUMS.json` với `295` mục (`Missing=0 Mismatch=0 Unlisted=0`).
- **Quy tắc cho cả Gemini & Codex**: Khi build/đóng gói bản mới từ V34 trở đi, giữ nguyên cấu trúc `MEPS060/LIBRARY/` và `MEPS_LIBRARY_PATH.txt = LIBRARY` trong `products/meps/release/TVXD.BG_V4/`.
