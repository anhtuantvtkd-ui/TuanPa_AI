# TASK-0052 — Bài thử xuất bóc khối lượng A1

Phạm vi phản biện theo Issue #38. Mã C# độc lập ở `products/meps/test/OpenXmlA1/Program.cs`, trên nền A1 `a31083f82716fadfefb6c7935646f001e505ecc6`. Windows .NET Framework với Open XML SDK 3.3.0 (hai DLL net46, tham chiếu WindowsBase), không gọi Excel COM. Chạy `OpenXmlA1.exe "new-output.xlsx" "source.xlsx"`. Chương trình mở mẫu ở chế độ chỉ đọc, từ chối ghi đè đầu ra, sinh 5 sheet BDGKL, ĐN.TX, NĐP.TX, THKL và DM.DIEM. Không đưa dữ liệu CAD, mẫu Excel nguồn hay DLL vào repo. Cột thử và bố cục chưa phải mẫu phát hành.

| Ca | Dữ kiện và kết quả, m |
| --- | --- |
| BDGKL R16 | Ngang 5, đứng 2.8, đầu dây 1.0, dây 8.8, ống 7.8. |
| BDGKL R24 | Ngang 20.5, đứng 7.6, đầu dây 3.5, dây 31.6, ống 28.1. Công thức cũ 0.2 × 6 là số đối chiếu, chưa dùng làm quy tắc chung. |
| BDGKL R26 | Ngang 7, J đối chiếu 3.4. Cao độ thử 4.0, 1.2, 3.0 cho J=(4.0−1.2)+(4.0−3.0)=3.8, chênh +0.4. K26 gốc 0.6 thiếu căn cứ (so sánh G−I là 1.0). Trạng thái CHECK với F/G đầu ra để trống. |
| Thiếu dữ liệu | Vẫn giữ K đã biết, thiếu ngang và đứng thì MISSING_DATA. F/G để trống. |
| ĐN.TX tăng tầng | Tuyến giả lập T1→T2, hai cao độ tuyệt đối 1.2/4.8 tham chiếu R114, đứng 3.6, ngang thử 2.0, dây/ống thử 5.6. Không có đối chiếu chiều dài toàn tuyến R114. |

THKL lấy PASS, tổng bộ ca thử 46.0 m dây và 41.5 m ống, loại hai ca CHECK/MISSING_DATA. NĐP.TX có tiêu đề, chưa có ca chi tiết. ĐN.TX đếm cặp phân biệt (tầng I, mã điểm D) trong từng nhóm AH, chỉ lấy tầng có K=CÓ tại DM.DIEM. Kết quả IN/CAM/WIFI = 21/9/3, khớp giá trị cache D389:D391 của Excel mẫu. Bài thử điền giá trị cache khi xuất, dùng SUM/SUMIF đơn giản và yêu cầu Excel tính lại khi mở. Excel chưa được mở để nghiệm thu tính lại hay bố cục.

Build và chạy C# exit 0, cảnh báo compiler CS1685 về kiểu ObsoleteAttribute bị định nghĩa trùng, OpenXmlValidator Office 2016 trả 0 lỗi. Python/openpyxl độc lập đã kiểm năm tab, kết quả từng ca, các ô trống, tổng PASS, số đếm, biểu thức công thức, cờ fullCalcOnLoad và XML không chứa _xlfn.

Phản biện theo thứ tự Gemini → Codex → Claude. Kiểm quy tắc loại ca chưa xác nhận, ý nghĩa cột đứng và K26, khóa đếm và giới hạn của kiểm tra cache. Cho biết phát hiện nào cần sửa ngay trong bài thử, phát hiện nào thuộc bước tích hợp và đối chiếu Excel thực tế. Dùng số liệu trong hồ sơ này, đánh dấu điều chưa đủ dữ kiện.
