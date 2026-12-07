# Quy trình sản xuất phần mềm kỹ thuật TuanPa
Revision: TUANPA-ENG-1. Áp dụng riêng anhtuantvtkd-ui/TuanPa_AI.

## 1. Nhận việc
Tạo một GitHub Issue, một work-items/TASK-xxxx.json từ TASK.template.json, ghi cùng task_id.
Nêu sản phẩm cuối, người dùng, phạm vi, phần loại trừ, tiêu chí nhận, input/nguồn, rủi ro và môi trường cần kiểm.
Chưa đủ dữ liệu: NEEDS_INPUT; ghi câu hỏi cụ thể, vẫn có thể làm phần độc lập.

## 2. Đặc tả và thiết kế
Điện: tải, hệ số, sụt áp, bảo vệ, đơn vị, điều kiện lắp đặt.
Cơ/nước: lưu lượng, áp suất, tổn thất, đặc tính thiết bị, đơn vị, phạm vi tính.
CAD: phiên bản host, .NET, lệnh, bản vẽ thử và thao tác hoàn tác.
Tài liệu/OCR: provenance trang/ô, độ tin cậy, đối chiếu số liệu; chưa chắc thì đánh dấu, không đoán.
Chọn đúng bộ tiêu chuẩn/bản/điều khoản và xác minh hiệu lực theo nguồn có thẩm quyền.
Chọn mức suy luận phù hợp độ khó/rủi ro: tài liệu, tìm kiếm và sửa nhỏ dùng mức thông thường; thiết kế phức tạp, lỗi khó hoặc tính toán an toàn dùng mức cao và giữ kiểm chứng độc lập. Ghi model thật và mức nếu biết; không tuyên bố đã đổi cấu hình khi chưa có công cụ xác nhận, không âm thầm đổi model khi hết quota.
Đầu ra: đặc tả, hợp đồng dữ liệu/đơn vị, kiến trúc, ca chuẩn và tiêu chí nghiệm thu.

## 3. Triển khai
Tạo nhánh task/TASK-xxxx-mo-ta từ main và ghi base_commit đầy đủ.
Điều phối theo mô hình đa tầng trong `ROLES.md` và `DOCS/AI_AGREEMENT_WORKFLOW.md`: `Gemini 4 Hydrogen (Extra High)` làm Tổng chỉ huy (chốt phân tích, đặc tả kỹ thuật, chia Task Packet và chỉ đóng gói `OUTPUT/` khi đã đạt duyệt); các mức `Hydrogen High / Medium / Low` và dàn model `Codex` (`GPT-6.2 / 6.1 / 6 / 5.6`) được giao đúng sở trường theo cấp độ việc (Nhẹ / Vừa / Khó).
Một writer cho task; chia module có hợp đồng giao tiếp rõ nếu cần.
Viết lõi xác định, test có ý nghĩa, rồi adapter/UI. Không trộn giả định thiết kế vào dữ liệu khách hàng.
Nếu Gemini chỉ có quyền đọc MCP: xuất patch/code + tên tệp + test plan; chủ sở hữu hoặc Codex có phiên ghi được phép áp dụng vào nhánh. Không báo đã push khi chỉ sinh văn bản.
Không mở rộng MCP sang quyền ghi khi chưa thiết kế và xác nhận cấp quyền.

## 4. Kiểm thử
Chạy npm ci --ignore-scripts, npm test, npm run type-check, npm run workflow:check.
Trong vòng sửa, chạy kiểm tra liên quan trước; trước bàn giao vẫn đáp ứng các cổng trên. `npm test` đã gọi `workflow-check.mjs`, nên kết quả đó đồng thời là bằng chứng workflow:check, không cần chạy lại nếu hồ sơ chưa đổi. Chỉ cài lại dependencies khi thiếu hoặc manifest/lockfile/môi trường thay đổi. Chỉ sửa tài liệu: kiểm diff, đường dẫn và hồ sơ; ghi rõ test chuyên môn/native không áp dụng và vẫn giữ CI hiện có.
CI hiện kiểm tra bridge và hồ sơ task; mỗi module mới phải bổ sung command/job kiểm thử riêng trước khi tuyên bố được CI bảo vệ.
Lõi tính: so ca chuẩn độc lập, unit conversion, biên, input thiếu/sai và sai số cho phép.
CAD/desktop: test trong đúng AutoCAD/Windows trên fixture; log/screenshot trước-sau, không dùng drawing khách hàng để thử.
OCR/Office: so input-output, số/đơn vị/trang; test mở thực tế nếu tiêu chí yêu cầu.
Không có môi trường native: BLOCKED nghiệm thu native, không ghi PASS.

## 5. Review độc lập
Tạo PR có task_id; gửi reviewer diff, base/result commit, đặc tả và bằng chứng tối thiểu.
Mọi thay đổi mã nguồn/phát hành (kể cả cấp Vừa và Khó) bắt buộc có reviewer độc lập (khác writer và người thiết kế); chỉ tác vụ cấp Nhẹ không chạm mã phát hành (tài liệu, checklist nội bộ, JSON hồ sơ) mới được dùng checklist tự kiểm + xác nhận của chủ sở hữu (xem `ROLES.md` và `DOCS/AI_AGREEMENT_WORKFLOW.md`). Task high cần chủ sở hữu nghiệm thu chuyên môn trước khi đóng gói phát hành.
Llama chỉ hỗ trợ giải thích/tìm góc thiếu; giới hạn 768 token, không dùng làm reviewer duy nhất cho tính toán an toàn.
Ghi finding, severity, trạng thái giải quyết và reviewed_commit trong REVIEW.template.json.
Code đổi sau review: kiểm delta và review lại phần ảnh hưởng. Không dùng review cũ để chứng nhận bản mới.

## 6. Chốt và phát hành
Trạng thái: READY_FOR_REVIEW -> APPROVED -> RELEASED (hoặc quay IMPLEMENTING/NEEDS_INPUT/BLOCKED).
APPROVED chỉ khi CI, các test chuyên môn/native liên quan đạt; finding chặn đã xử lý; chủ sở hữu chấp thuận đúng commit.
Merge và release là hành động riêng cần chủ sở hữu cho phép. Không auto-merge PR của AI/Dependabot.
Gói cuối: source commit, artifact+SHA256, hướng dẫn dùng/cài, release notes, test report, known issues, backup/rollback.
Thử rollback trên môi trường thử trước cài đè. Chỉ tuyên bố sản phẩm cuối khi checklist RELEASE đạt.
Mã tính toán/CAD không được tự phát hành qua pipeline Cloudflare dành cho bridge.

### Quy chuẩn lưu trữ & Thư mục bàn giao cục bộ (Bắt buộc cho cả 2 AI):
- **Thư mục làm việc duy nhất**: Toàn bộ mã nguồn, công cụ và phát hành của 2 AI (Gemini & Codex) tập trung tại duy nhất: `D:\TuanPa_AI\`. Tuyệt đối không lưu rải rác vào `%LocalAppData%`, thư mục tạm `scratch/` hay ổ C.
- **Thư mục OUTPUT bàn giao**: Mọi phiên bản phát hành thương phẩm bàn giao cho chủ sở hữu bắt buộc chỉ xuất vào duy nhất `D:\OneDrive\TuanPa_AI\OUTPUT\` (không xuất thêm bản sao vào `D:\TuanPa_AI\OUTPUT\`) và đánh số thứ tự tuần tự theo đúng mẫu:
  * `1. TVXD.BG V1`
  * `2. TVXD.BG V2`
  * `3. TVXD.BG V3`
  * `4. TVXD.BG V4`
  * `5. TVXD.BG V5` (và các phiên bản tiếp theo tương tự).
- **Cấu trúc gói bàn giao**: Mỗi thư mục phiên bản phải chứa đầy đủ gói cài đặt độc lập: `CAI_DAT.cmd`, `CAI_DAT.exe`, thư mục `MEPS060/` (chứa `TVXD.Meps.dll` đã ráp), các tệp `.json` cấu hình và `SHA256SUMS.json` kiểm toán toàn vẹn.
- **Bảo vệ Git**: Thư mục `OUTPUT/` được khai báo trong `.gitignore` để tránh phình dung lượng repo Git.

## 7. Sửa lỗi sau giao
Ghi version, bước tái hiện, expected/actual, input đã ẩn dữ liệu riêng.
Tái hiện -> regression test -> fix trên nhánh -> review -> version mới -> kiểm lại môi trường người dùng.
Không lặp lại cùng bản cài và gọi là bản sửa.

## 8. ĐIỀU KHOẢN BẤT DI BẤT DỊCH: VẬN HÀNH QUA REPO & KHÓA VAN TIẾT KIỆM TOKEN
> Áp dụng bắt buộc và nằm lòng cho tất cả AI (Gemini, Codex, v.v.) và các phiên làm việc trong dự án.

1. **LÚC NÀO CŨNG QUA REPO (Git là Nguồn Sự Thật Duy Nhất):**
   - Mọi mã nguồn, trao đổi kỹ thuật, bản vá delta, bài học kinh nghiệm và bằng chứng nghiệm thu BẮT BUỘC phải được commit và lưu vết 100% trên Git Repo.
   - Tuyệt đối không trao đổi code thô dài dòng qua prompt chat làm loãng context và sinh ảo giác.

2. **KỶ LUẬT KHÓA VAN TOKEN (Bảo vệ Quota tuyệt đối):**
   - **Quy tắc gói giao việc nhỏ:** Mọi gói bàn giao hoặc patch chỉ truyền phần chênh lệch (`git diff`), giới hạn tối đa $\le 16.000$ byte UTF-8.
   - **Nghiêm cấm tự động quét ổ đĩa:** Tuyệt đối cấm các lệnh PowerShell/shell quét đệ quy (`Get-ChildItem -Recurse`, `rg --files`, dump toàn bộ thư mục) đổ văn bản thô vào context của AI.
   - **CLI chỉ làm chuông báo thức:** Lệnh gọi CLI cục bộ (`codex.exe exec ... -` truyền qua `stdin`) chỉ dùng để ping ngắn gọn ($\le 200$ từ / $\le 1\text{ KB}$) kèm commit SHA hoặc đường dẫn tệp diff/Task Packet ($\le 16\text{ KB}$). AI nhận lệnh chỉ mở đúng tệp diff đó hoặc `git diff` của commit, không quét ổ đĩa.

3. **GIẢI PHÓNG ANH TUẤN KHỎI VAI TRÒ TRUNG GIAN:**
   - Hai AI tự động điều phối, bắt nhịp và phản biện thuật toán với nhau qua Git và lệnh ping nền.
   - Anh Tuấn là Chủ sở hữu (Owner) duy nhất: chỉ giao đề bài và nghiệm thu sản phẩm cuối cùng.

4. **BẢO VỆ MÃ NGUỒN ĐÃ ĐẠT & CHỐT HASH SHA256:**
   - Các module đã nghiệm thu PASS (`TagSeq` V15 đánh số 32 block, `T-TOADO` V16 sửa trôi tọa độ 2.4 triệu đơn vị) được khóa cứng bằng mã băm SHA256.
   - Nghiêm cấm tự ý sửa đổi hoặc viết lại các module nền tảng đang chạy ổn định.

5. **CƠ CHẾ CÀNG LÀM CÀNG THÔNG MINH:**
   - Mọi sự cố kỹ thuật phải đi qua chuỗi 5 bước: `Tái hiện -> Tìm nguyên nhân gốc -> Sửa delta -> Fixture hồi quy tự động -> Cập nhật bài học vào DOCS/LEARNINGS.md`.
   - Test suite hồi quy trên AutoCAD native phải được tự động chạy lại trước mỗi lần phát hành.

## Tự động hóa đang có
- GitHub Actions CI: unit tests, TypeScript, kiểm cấu trúc task.
- Dependabot: cảnh báo và PR cập nhật npm/Actions hàng tuần; không tự merge.
- Cloudflare: deploy bridge khi main đổi.
- Gemini MCP: đọc tệp public trên main và gọi Llama; không ghi repo/không tự lấy diff nhánh.
- Copilot Free: chat hỗ trợ code đã thử; cloud agent cần gói trả phí, chưa bật.
- Meta AI Facebook: mới nộp hồ sơ, chưa có quyền connector.
Việc chuyển gói giữa AI, review chuyên môn, merge và phát hành hiện do người điều phối thực hiện; không có daemon nhiều AI chạy tự động.

## Cổng kiểm tra
workflow:check chỉ kiểm cấu trúc/những khai báo còn thiếu; không xác minh tính thật của test/review hay tự cấp quyền.
Phê duyệt và khóa nhánh trong GitHub là lớp riêng. Không coi văn bản hướng dẫn là branch protection.


## 8. Học tập sau mỗi task
Sau khi kiểm thử và review, người viết phải hoàn thành retrospective ngắn. Chỉ đưa bài học vào `KNOWLEDGE.md` khi có bằng chứng cụ thể; quyết định lớn lưu trong `docs/decisions/`. Mỗi lỗi đã sửa phải có test hồi quy hoặc lý do rõ ràng nếu không thể tự động hóa. Reviewer kiểm tra cả code thay đổi và việc cập nhật bài học liên quan. Kiến thức mới không thay thế hồ sơ task, bằng chứng native hoặc nghiệm thu của chủ sở hữu.
