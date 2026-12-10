# Đề 08 — Hệ thống theo dõi bưu gửi: chapter 01–05

**Sinh viên:** Nguyễn Văn Mạnh — **MSSV:** DTC245200147.

Phiên bản thực hành đến hết **Chapter 05**, học phần Phát triển ứng dụng phân tán.
C# / .NET 10 / ASP.NET Core Minimal API / SQLite / SignalR / GraphQL / gRPC; hai client Console.

## Phạm vi đã triển khai

| Chapter | Kiến thức | Áp dụng |
| --- | --- | --- |
| 01 | Client/server, HTTP/JSON, HttpClient | API và hai Console chạy độc lập |
| 02 | REST, DTO, HTTP status và xử lý lỗi | Tạo mã, cập nhật trạng thái/vị trí, tra cứu và lịch sử |
| 03 | SignalR, groups, reconnect | Theo dõi nhiều mã, hủy theo dõi, nhận thông báo, đồng bộ lịch sử |
| 04 | GraphQL: schema, query, resolver, variables, chọn field | Tra cứu linh hoạt, bưu gửi và history lồng trong một HTTP request |
| 05 | gRPC: protobuf, stub, unary, server streaming, deadline/cancellation | API gọi dịch vụ dữ liệu độc lập qua HTTP/2 |

Đây là mốc trung gian của đề 08. RabbitMQ, Notification Service độc lập và Docker/Compose còn ở giai đoạn sau. GraphQL và việc tách dịch vụ dữ liệu là lựa chọn triển khai để áp dụng chapter 4–5; DataService không thay cho Notification Service của đề cuối kì.

## Kiến trúc

```mermaid
flowchart LR
    O[Operator Console] -->|REST HTTP/JSON| A[Tracking.Api]
    C[Customer Console] -->|REST hoặc GraphQL| A
    A -->|gRPC / protobuf / HTTP2| S[Tracking.DataService]
    S -->|Transaction| D[(SQLite)]
    C -->|Watch / Unwatch| H[SignalR Hub trong API]
    A -->|Sau khi lưu: ShipmentUpdated| H
    H -->|Push theo mã| C
```

```text
src/
  Tracking.Contracts/   DTO, enum, quy tắc chuyển trạng thái
  Tracking.Grpc/        .proto, client/server stub sinh tự động, ánh xạ DTO
  Tracking.DataService/ Nghiệp vụ, SQLite, gRPC server và live streaming
  Tracking.Api/         REST, GraphQL, gRPC client, SignalR hub
  Operator.Client/      Menu nhân viên và lệnh CLI
  Customer.Client/      Tra cứu REST/GraphQL, theo dõi SignalR
tests/Tracking.Checks/  Kiểm thử các tiến trình thật, HTTP/2, HTTP và SignalR
tools/Tracking.PracticeClient/ Benchmark và theo dõi gRPC trực tiếp để thực hành
requests/              HTTP mẫu
scripts/               Kịch bản demo
docs/chapters/         Giải thích từng chương
```

## Build và chạy

Cần .NET SDK 10.x; restore lần đầu cần Internet. Chưa cần RabbitMQ hoặc Docker.
Mở PowerShell tại thư mục chứa `ParcelTracking.sln`:

```powershell
dotnet restore ParcelTracking.sln
dotnet build ParcelTracking.sln -c Release --no-restore
```

Mở **bốn terminal**, mỗi terminal chạy một lệnh:

```powershell
# 1 — Dịch vụ dữ liệu nội bộ, HTTP/2
dotnet run --project src/Tracking.DataService -c Release --no-build --urls http://localhost:5101
# 2 — REST, GraphQL, SignalR
dotnet run --project src/Tracking.Api -c Release --no-build --urls http://localhost:5080
# 3 — Nhân viên
dotnet run --project src/Operator.Client -c Release --no-build
# 4 — Khách hàng
dotnet run --project src/Customer.Client -c Release --no-build
```

Operator có menu tạo, tra cứu, cập nhật trạng thái/vị trí và xem lịch sử.
Customer có mục `1` tra cứu REST, `2` lịch sử, `3` đăng ký theo dõi, `4` hủy, `5` danh sách theo dõi, `6` tra cứu tổng hợp bằng GraphQL. Chọn `0` để thoát. Nhập sai sẽ báo lỗi rồi quay lại menu.

Tạo bưu gửi tại Operator, sao chép mã sang mục `3` của Customer. Khi cập nhật tại Operator, Customer nhận thông báo ngay cả khi đang đợi nhập ở menu. Mục `6` lấy trạng thái và lịch sử trong một GraphQL request.

Có thể chạy `powershell -ExecutionPolicy Bypass -File scripts/demo.ps1` sau khi hai dịch vụ đã chạy để tạo dữ liệu và trình diễn từng bước.

## Chạy bằng dòng lệnh

Giữ hai dịch vụ chạy. Thay `MA_BUU_GUI` bằng mã thật trả về từ lệnh create:

```powershell
dotnet run --project src/Operator.Client -c Release --no-build -- create "Nguyễn Văn Mạnh" "Trần An" "Thái Nguyên"
dotnet run --project src/Customer.Client -c Release --no-build -- MA_BUU_GUI
dotnet run --project src/Operator.Client -c Release --no-build -- update MA_BUU_GUI InTransit "Hà Nội" "Đã xuất kho"
dotnet run --project src/Operator.Client -c Release --no-build -- update MA_BUU_GUI AtHub "Bưu cục nhận" "Đến điểm xử lý"
dotnet run --project src/Operator.Client -c Release --no-build -- update MA_BUU_GUI Delivered "Địa chỉ người nhận" "Giao thành công"
dotnet run --project src/Operator.Client -c Release --no-build -- get MA_BUU_GUI
dotnet run --project src/Operator.Client -c Release --no-build -- history MA_BUU_GUI
dotnet run --project src/Customer.Client -c Release --no-build -- --graphql MA_BUU_GUI
```

Lệnh Customer theo dõi chạy liên tục; dùng terminal khác để cập nhật. Có thể truyền nhiều mã để theo dõi đồng thời. Ctrl+C dừng client.

Kết nối SignalR ban đầu thử tối đa 3 lần, timeout 5 giây/lần, chờ 1/2 giây giữa các lần. Sau khi đã kết nối, automatic reconnect dùng 4 lượt (0/2/5/10 giây), vào lại group rồi đọc lịch sử REST. Hết lượt thì chọn đăng ký lại trong menu hoặc chạy lại client. EventId giúp loại trùng giữa live push và dữ liệu khôi phục.

## API và nghiệp vụ

| Method | Endpoint | Kết quả |
| --- | --- | --- |
| POST | `/shipments` | 201 + Location; sinh mã và sự kiện Created |
| GET | `/shipments/{trackingCode}` | 200 hoặc 404 |
| POST | `/shipments/{trackingCode}/events` | 201 + DTO trạng thái mới; phát SignalR sau khi lưu |
| GET | `/shipments/{trackingCode}/history` | 200 + lịch sử theo version hoặc 404 |
| POST | `/graphql` | `shipment`, `history`, quan hệ `shipment.history` |
| GET | `/health/live`, `/health/ready` | Tiến trình API; khả năng gọi gRPC và SQLite |
| SignalR | `/hubs/tracking` | `Watch(code)`, `Unwatch(code)`, nhận `ShipmentUpdated` |

Body tạo: `{"sender":"Mạnh","recipient":"An","location":"Thái Nguyên"}`.
Body cập nhật: `{"status":"InTransit","location":"Hà Nội","note":"Đã xuất kho"}`.

Trạng thái: Created, InTransit, AtHub, Delivered, Failed.
Created → InTransit/AtHub/Failed; InTransit → AtHub/Delivered/Failed; AtHub → InTransit/Delivered/Failed; Failed → InTransit/AtHub. Delivered là kết thúc.

Khi chưa Delivered, giữ trạng thái nhưng đổi vị trí vẫn tạo sự kiện và thông báo. Cả trạng thái/vị trí không đổi (vị trí được trim và so sánh không phân biệt hoa/thường) trả 409, kể cả ghi chú khác. Người gửi/nhận/vị trí dài 1–200 ký tự; ghi chú tối đa 1000. Lỗi dữ liệu trả 400, không tồn tại trả 404, xung đột trả 409.

`Idempotency-Key` giúp gửi lại POST cùng nội dung mà không tạo trùng. `X-Correlation-ID` liên kết log API với lệnh ghi tại DataService. Trạng thái và sự kiện lưu cùng transaction; thời gian UTC, Console hiển thị giờ địa phương.

## GraphQL — chapter 4

Gửi `POST /graphql`, hoặc dùng [requests/graphql.http](requests/graphql.http):

```json
{
  "query": "query($code: String!) { shipment(trackingCode: $code) { trackingCode status location history { version status location occurredAt } } }",
  "variables": { "code": "MA_BUU_GUI" }
}
```

Chỉ cần trạng thái thì bỏ location/history; server không trả những field đó. Hot Chocolate xử lý schema, cú pháp, chọn field, variables, aliases, fragments và introspection. REST vẫn dùng `InTransit`/`AtHub`, enum GraphQL dùng `IN_TRANSIT`/`AT_HUB`.

Mã không tồn tại trả `data.shipment: null`. Query sai hoặc lỗi backend trả `errors`; client phải kiểm tra body kể cả HTTP thành công. Thao tác ghi giữ qua REST; chưa có mutation. Giới hạn độ sâu query là 8, không tắt cost analysis mặc định của thư viện.

## gRPC — chapter 5

[tracking.proto](src/Tracking.Grpc/Protos/tracking.proto) khai báo unary `Ready`, `CreateShipment`, `GetShipment`, `AddEvent`, `GetHistory` và server streaming `StreamHistory`. Streaming trả snapshot lịch sử theo version rồi kết thúc; thông báo trực tiếp tiếp tục dùng SignalR.

RPC `WatchShipment` đọc lịch sử sau `after_version`, sau đó đẩy các cập nhật mới đến khi Delivered, client hủy hoặc hết deadline. Backend đọc SQLite theo version mỗi 250 ms, không thêm broker ở mốc này. Hai Console nghiệp vụ vẫn dùng SignalR; client thực hành bên dưới minh họa server streaming gRPC riêng.

Tracking.Grpc dùng `GrpcServices="Both"` để sinh hai stub dùng chung. Không sửa mã sinh trong obj hoặc đổi số field đã sử dụng. API dùng lại channel và đặt deadline cho từng RPC; truyền CancellationToken từ HTTP tới gRPC. Dịch vụ kiểm tra enum/đầu vào cả khi được gọi trực tiếp.

Luồng ghi: Console → REST → gRPC → transaction SQLite → protobuf phản hồi → SignalR đúng group → JSON 201. Lưu và push chưa phải giao dịch phân tán: nếu API dừng sau commit, khách có thể lỡ push và cần đọc history. Timeout lệnh ghi không chứng minh thao tác đã bị rollback; khi thử lại, giữ cùng Idempotency-Key và nội dung. API không tự gửi lại lệnh ghi.

## Thực hành và đo lường Chapter 04–05

Mỗi tuần tương ứng một chapter, áp dụng vào cùng dự án bưu gửi. Xem [bảng đối chiếu từng tuần và từng bài thực hành](docs/doi-chieu-chapter01-05.md).

Giữ DataService/API chạy cùng bản Release vừa build. Tạo mã tại Operator rồi dùng mã thật:

```powershell
# Theo dõi qua gRPC; cập nhật bưu gửi tại Operator ở terminal khác
dotnet run --project tools/Tracking.PracticeClient -c Release --no-build -- watch --code MA_BUU_GUI --after-version 0
# Chỉ đọc dữ liệu: 10 lượt REST/GraphQL và 100 lượt REST/gRPC
dotnet run --project tools/Tracking.PracticeClient -c Release --no-build -- benchmark --code MA_BUU_GUI
```

Watch in từng cập nhật và dừng khi Delivered, Ctrl+C hoặc sau 5 phút. Cursor 0 đọc từ đầu; cursor âm hoặc vượt version hiện tại trả lỗi. Benchmark có một lượt làm nóng cho mỗi đường gọi, không tính vào 10/100 lượt; xuất số đo thật tại `artifacts/benchmarks.json`. Không cập nhật mã trong lúc đo. Đổi địa chỉ bằng `--api`/`--grpc`, đổi file bằng `--output`; `--help` xem cú pháp.

Xem [phương pháp và kết quả đo](docs/benchmark-chuong04-05.md). REST có thêm hop nội bộ so với gọi gRPC trực tiếp, nên không coi số đo là so sánh riêng giao thức. Payload chỉ tính body JSON hoặc message protobuf, không tính header/frame.

Bài thiết kế SDL bảng tổng hợp và hợp đồng `notification.proto` ở [docs/designs](docs/designs/README.md). Theo yêu cầu bài tập, đây là thiết kế, chưa phải endpoint thống kê hoặc Notification Service đã chạy. Mutation, client/bidirectional streaming và giao diện web không phải chức năng bắt buộc phải thêm cho mốc hiện tại.

## Cấu hình và dữ liệu cũ

| Nơi đặt biến môi trường | Biến | Mặc định |
| --- | --- | --- |
| Hai client | `TRACKING_API_URL` | `http://localhost:5080` |
| API | `DataService__Address` | `http://localhost:5101` |
| API | `DataService__TimeoutSeconds` | 3 giây, giới hạn 0,1–30 |
| DataService | `Storage__Path` | `../Tracking.Api/data/tracking.db` |

Ví dụ trong terminal API: `$env:DataService__Address = "http://localhost:5101"`.
Địa chỉ lắng nghe dùng `--urls` như hướng dẫn chạy.

DataService sở hữu SQLite; API không truy cập file database. Với `dotnet run --project src/Tracking.DataService -c Release`, mặc định vẫn dùng `src/Tracking.Api/data/tracking.db` để giữ dữ liệu chapter 1–3, không cần đổi lược đồ. Đường dẫn tương đối tính theo working directory của DataService; nên đặt Storage__Path tuyệt đối khi chạy từ nơi khác. Chỉ chạy một DataService ghi vào database này.

Backend dừng: API vẫn sống nhưng readiness trả 503, REST trả 503. RPC quá deadline: REST trả 504. GraphQL báo lỗi có code `UNAVAILABLE` hoặc `DEADLINEEXCEEDED`. Khi backend chạy lại, channel phục hồi sau thời gian backoff; đợi `/health/ready` trả 200 rồi thao tác tiếp.

## Kiểm thử

```powershell
dotnet run --project tests/Tracking.Checks -c Release
# Chỉ kiểm tra phần mới:
dotnet run --project tests/Tracking.Checks -c Release --no-build -- --chapter45
```

Bộ kiểm thử tự chạy DataService và API ở hai cổng trống, database riêng trong artifacts và dừng đúng tiến trình nó tạo. Kiểm tra cả Console thật qua stdin/stdout, REST, SignalR WebSocket, GraphQL và gRPC HTTP/2. Server chậm trong bộ kiểm thử giúp xác nhận deadline/cancellation và HTTP 504; dịch vụ thật không có chế độ giả lập.

Build Release thành công với **0 warning/0 error**, kiểm thử toàn bộ **128/128 đạt** (10/12/2026). Xem [kết quả nghiệm thu chapter 1–5](docs/kiem-thu-chuong01-05.md).

## Tài liệu và giới hạn

- [Chapter 01](docs/chapters/chapter01.md), [Chapter 02](docs/chapters/chapter02.md), [Chapter 03](docs/chapters/chapter03.md).
- [Chapter 04: GraphQL](docs/chapters/chapter04.md), [Chapter 05: gRPC](docs/chapters/chapter05.md).
- [Báo cáo bổ sung chapter 4–5](docs/bao-cao-chuong04-05.md).
- [Đối chiếu mỗi tuần một chapter](docs/doi-chieu-chapter01-05.md), [kết quả benchmark](docs/benchmark-chuong04-05.md), [các bản thiết kế](docs/designs/README.md).
- [Báo cáo mốc cũ chapter 1–3](docs/bao-cao-chuong01-03.md), [kiểm thử mốc cũ](docs/kiem-thu-chuong01-03.md).
- [Yêu cầu giai đoạn 1, lưu để đối chiếu](docs/de-bai-giai-doan1-chapter01-03.md).

Mốc này chạy một API và một DataService, chưa xác thực/phân quyền. SignalR groups chỉ phân luồng, không bảo vệ dữ liệu. gRPC HTTP/2 không TLS phục vụ học tập trên máy. Chưa có RabbitMQ, Notification Service độc lập, Dockerfile/Compose và báo cáo cuối kì đầy đủ. Hoàn thành năm chương chưa đồng nghĩa hoàn thành toàn bộ đề 08.

Lịch sử Git ghi nhận thay đổi thực tế, không giả ngày commit; database, bin/obj, log và artifacts không đưa vào Git.
