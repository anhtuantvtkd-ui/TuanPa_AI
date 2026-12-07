# Dựng TVXD.Meps.dll từ nhánh nguồn V38

## Môi trường

- Windows 64-bit và AutoCAD 2021. Script dùng các DLL managed của AutoCAD trong `C:\Program Files\Autodesk\AutoCAD 2021` và dùng `accoreconsole.exe` để chạy fixture.
- .NET Framework 4.8. Script gọi `csc.exe` và `ilasm.exe` trong `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319`.
- Microsoft Windows SDK .NET Framework 4.8 Tools. Đường dẫn `ildasm.exe` mặc định là `C:\Program Files (x86)\Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.8 Tools\ildasm.exe`. Kiểm tra bốn biến công cụ ở đầu `build_v4.cmd` nếu máy cài ở đường dẫn khác.

## Dựng và đối chiếu

Chạy trong checkout riêng vì lệnh cập nhật DLL, metadata và manifest trong thư mục release của checkout.

```powershell
cmd /d /c products\meps\tools\build_v4.cmd
Get-FileHash products\meps\release\TVXD.BG_V4\MEPS060\TVXD.Meps.dll -Algorithm SHA256
```

Nguồn ứng dụng `f73dbdf6c78692be9d891c0944f7c2f97a9b6164` và commit thư viện `31748183c2c3334e34a7984d76f6c69aac66167c` nằm trên hai nhánh lịch sử riêng. Bản đóng gói cần đối chiếu cả hai.

| Bằng chứng | SHA-256 |
|---|---|
| DLL trích từ ZIP V38 sửa thư viện ngày 07/12 | `d8021aaaeef3f2c1369ca1d61e9a9a505bf908b375fead8ca58560d9c4129326` |
| Một lần dựng sạch từ `f73dbdf` | `bd20b2043e3a49089a87c314a685ae26a413f14083935deef38a9545518edeb3` |
| CAI_DAT.exe trong ZIP 07/12 | `aced5b734ab51869b089ece676a2506f77b3100edeec9688551bb30d8628f4fb` |

Ngoài MVID khác nhau, đối chiếu bằng ildasm cho thấy ZIP có các phương thức `RunR5Setup`, `RunR5`, `AcceptR5` và `RenameSavedZone` mà bản dựng từ commit ghi trên ZIP còn thiếu. Cần lấy mã nguồn bổ sung của bản Vùng thiết kế trước khi chọn commit tái dựng ZIP. `build_v4.cmd` dựng DLL plugin. `INSTALLER_BUILD.json` của ZIP có hash bộ cài và các tệp đầu vào nhưng trường commit nguồn bộ cài để trống.

## Kiểm thử thay đổi HTKT

Biên dịch fixture `products/meps/test/CheckSymbol0043.cs` tham chiếu DLL vừa dựng cùng `Acdbmgd.dll`, `Acmgd.dll` và `Accoremgd.dll`. Đặt `TVXD_LIB0043` trỏ tới thư mục LIBRARY đã giải nén từ ZIP 07/12. Chạy các lệnh fixture trong AutoCAD 2021 Core Console trên DWG mẫu mm. Xem kết quả từng ca và marker tổng.

```text
VERIFY_SYMBOL_0043
SYMBOL0043_INSERT_UNDO
_U
SYMBOL0043_CHECK_UNDO
```
