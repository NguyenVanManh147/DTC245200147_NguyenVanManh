# Đo REST, GraphQL và gRPC — Chapter 04–05

Đây là bài thực hành đo trên hệ thống bưu gửi, chuyển từ thao tác đọc bài tập/chấm điểm của EduSubmit sang GetShipment. Không đổi nghiệp vụ hoặc thêm một endpoint chấm điểm không phục vụ đề 08.

## Cách đo

Chương trình: tools/Tracking.PracticeClient. Chạy hai dịch vụ cùng bản Release, tạo một bưu gửi rồi dùng mã thật:

```powershell
dotnet run --project tools/Tracking.PracticeClient -c Release -- benchmark --code MA_BUU_GUI
```

Tùy chọn --api, --grpc, --output đổi địa chỉ và tệp kết quả. Mặc định dùng cổng 5080/5101, ghi artifacts/benchmarks.json. Công cụ chỉ đọc; giữ nguyên mã khi đo, so sánh kết quả với cùng snapshot để tránh lấy dữ liệu đang thay đổi. Không tự tạo hoặc cập nhật dữ liệu trong benchmark.

- Làm nóng mỗi đường gọi một lần, không tính vào mẫu đo.
- Chapter 4: 10 lượt REST lấy Shipment đầy đủ, 10 lượt GraphQL chỉ lấy trackingCode/status, cùng nhu cầu màn hình gọn.
- Chapter 5: 100 lượt REST và 100 lượt gRPC trực tiếp cùng lấy đầy đủ Shipment.
- Thời gian tính cả HTTP/RPC và phân tích/kiểm tra dữ liệu phía client; gọi tuần tự bằng connection/channel dùng lại.
- Dung lượng là response body JSON hoặc message protobuf tính bằng CalculateSize. Không tính request, header, gRPC frame, kết nối hoặc TLS. GraphQL có tính cả envelope data/shipments trong body thực tế (`data.shipment`).

## Kết quả thực tế

Lần chạy nhóm chapter 4–5 độc lập ngày 10/12/2026, Windows, .NET 10.0.16, build Release, loopback. Mã thử có version 2 (InTransit). Số liệu lấy từ `artifacts/checks-a0a9e17b3295467daef6978b01d8a1e1/benchmarks.json`, không điền giá trị giả để minh họa:

| Phép đo | Số lượt | Tổng thời gian (ms) | Trung bình (ms/lượt) | Tổng payload (byte) | Byte/lượt |
| --- | ---: | ---: | ---: | ---: | ---: |
| Chapter 4 — REST | 10 | 19,53 | 1,95 | 2.620 | 262 |
| Chapter 4 — GraphQL | 10 | 31,97 | 3,20 | 970 | 97 |
| Chapter 5 — REST | 100 | 907,88 | 9,08 | 26.200 | 262 |
| Chapter 5 — gRPC | 100 | 148,22 | 1,48 | 11.300 | 113 |

GraphQL giảm khoảng 63% body do chỉ chọn hai field, nhưng chậm hơn REST trong mẫu nhỏ này; phân giải schema/query và envelope vẫn có chi phí. Vì vậy giảm dữ liệu không tự động đồng nghĩa giảm thời gian.

Protobuf giảm khoảng 57% payload so với JSON đầy đủ trong dữ liệu thử. gRPC trực tiếp nhanh hơn trong lần đo, nhưng REST phải đi client → API → gRPC → DataService, còn gRPC trực tiếp chỉ client → DataService. Có thêm hop, JSON và handler/logging phía API; không thể gán toàn bộ chênh lệch cho riêng giao thức.

Hai nhóm REST được đo độc lập nên trung bình 10 và 100 lượt có thể khác nhau do lịch CPU, JIT/GC, SQLite và tải trên máy. Một lượt đo cục bộ không đủ suy ra hiệu năng sản xuất. Không đặt test thời gian “gRPC luôn nhanh hơn”; kiểm thử chỉ xác nhận chương trình chạy, đúng số lượt, có dữ liệu đo và payload của fixture cụ thể.

## Tái lập và giới hạn

Bộ kiểm thử chạy benchmark client thật với các dịch vụ thật/database riêng và ghi JSON vào thư mục lần chạy. Mỗi lần số thời gian có thể thay đổi; báo cáo trên giữ nguyên kết quả lần đo được chỉ rõ. Các tệp artifacts có thể dọn và không đưa lên Git; bảng kết quả và phương pháp được giữ trong tài liệu.

Chưa đo tải đồng thời, mạng thật, nén, TLS, cache, client ở ngôn ngữ khác hoặc đối chiếu hai endpoint cùng số hop. Không dùng số đo này làm cam kết độ trễ. Hướng dẫn bài theo tuần và phần thiết kế tại [đối chiếu chapter 1–5](doi-chieu-chapter01-05.md).
