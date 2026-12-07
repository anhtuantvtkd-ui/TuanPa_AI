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

## 8. Phối hợp trên GitHub, giới hạn đọc và sửa

Áp dụng cho Codex, Claude, Gemini và các phiên làm việc trong repo.

1. **Một việc, một Issue.** Issue GitHub là nơi giao việc, hỏi đáp kỹ thuật và chuyển lượt, kể cả sau khi PR đã merge. Issue trỏ đến một `work-items/TASK-xxxx.json`, nhánh của task và PR nếu có. Checkpoint lưu quyết định, SHA, tệp đổi, kết quả và giới hạn. Mỗi bàn giao có `REF` (SHA đầy đủ), `STATUS` (`OPEN`, `DONE` hoặc `BLOCKED`) và `NEXT_ACTOR` (người xử lý tiếp hoặc `NONE`). PR chứa diff, review và bằng chứng. `COMMUNICATION.md` dùng để tra lại lịch sử hoặc dẫn về Issue, tránh chép lại cả cuộc trò chuyện.

2. **Kiểm trước khi ghi.** Một writer cho mỗi phạm vi. Đối chiếu trên GitHub mã task duy nhất, writer, nhánh, SHA checkpoint và danh sách đường dẫn được sửa. Xác nhận nhánh hiện tại tiếp nối SHA đã bàn giao bằng GitHub Compare hoặc `git merge-base --is-ancestor <checkpoint> HEAD`. Nếu chưa chạy được `task-gate`, ghi rõ lý do và kết quả đối chiếu trên Issue. Sai điều kiện nào thì dừng ghi, xử lý sai khác trước khi tiếp tục. Kiểm lại danh sách tệp trước commit/push và trong **Files changed** trước bàn giao. Để ngoài PR các tệp không thuộc phạm vi. Nếu cần mở rộng hoặc ghép hai dòng mã lớn, cập nhật phạm vi trên Issue và chia thành các PR có thể kiểm riêng. Tệp release, dữ liệu khách hàng và kết quả build chỉ đưa vào nơi được phép, đúng phạm vi được giao.

3. **Đọc theo thay đổi.** Bắt đầu từ checkpoint và danh sách tệp đổi ở đúng ref. Đọc diff của tệp liên quan, rồi đọc đoạn quanh symbol cần hiểu. Tái dùng nội dung đã biết khi blob SHA không đổi. Khi có commit mới, chỉ đọc lại phần delta và phụ thuộc bị ảnh hưởng. Dùng truy vấn theo đường dẫn hẹp. Tránh quét đệ quy diện rộng, in cả cây repo, hoặc tải binary, thư viện, log lớn và output chỉ để lấy bối cảnh. Gói review tối đa 16.000 byte UTF-8 mỗi phần. Gói lớn chia theo phụ thuộc và giữ cùng SHA. Ping tối đa 200 từ và 1 KB, chỉ kèm Issue/PR, SHA và việc cần làm.

4. **Chuyển lượt và chốt.** Người điều phối chủ động ping bên nhận khi cần khởi động phiên. Với Claude, người điều phối nhắn một dòng trong đúng luồng Claude đã kết nối, kèm Issue, SHA và việc cần làm. Quyết định, patch và bằng chứng quay về Issue, PR hoặc hồ sơ task. GitHub lưu bàn giao, còn một commit GitHub tự nó không khởi chạy Claude, Codex hay Gemini. Phiên mất kết nối hoặc thiếu quyền ghi thì ghi `BLOCKED` và việc còn thiếu, giữ phần có thể làm độc lập. Chủ repo giao việc và nhận kết quả qua một đầu mối, đồng thời quyết định nghiệm thu, merge và phát hành theo §6.

5. **Giữ bằng chứng và phạm vi kiểm thử.** Giữ nguyên SHA của phần đã nghiệm thu, gồm TagSeq V15 (32 block) và T-TOADO V16 (sửa trôi tọa độ 2,4 triệu đơn vị). Chỉ sửa module nền đã đạt khi Issue xác định phạm vi và ca hồi quy tương ứng. Khi có lỗi, tái hiện, tìm nguyên nhân, sửa đúng delta và kiểm hồi quy trên phần bị ảnh hưởng. Ghi lệnh, kết quả và liên kết bằng chứng vào checkpoint, rồi cập nhật bài học theo §9. Test hồi quy AutoCAD theo §4 và checklist phát hành. Chỉ chạy lại ca cũ khi SHA, môi trường hoặc lỗi đã thay đổi, hoặc cổng phát hành yêu cầu.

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


## 9. Học tập sau mỗi task
Sau khi kiểm thử và review, người viết phải hoàn thành retrospective ngắn. Chỉ đưa bài học vào `KNOWLEDGE.md` khi có bằng chứng cụ thể; quyết định lớn lưu trong `docs/decisions/`. Mỗi lỗi đã sửa phải có test hồi quy hoặc lý do rõ ràng nếu không thể tự động hóa. Reviewer kiểm tra cả code thay đổi và việc cập nhật bài học liên quan. Kiến thức mới không thay thế hồ sơ task, bằng chứng native hoặc nghiệm thu của chủ sở hữu.
