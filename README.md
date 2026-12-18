# Hệ thống đấu giá trực tuyến

Solution khởi tạo theo kiến trúc microservices trên .NET 10. Mỗi service có project và Dockerfile riêng; `Auction.Contracts` giữ hợp đồng gRPC và event dùng chung.

## Cấu trúc

```text
OnlineAuction.slnx
src/
  Auction.API/
    Controllers/
    Data/
    Dtos/
    Exceptions/
    Messaging/
    Middleware/
    Repositories/
    Services/
    Dockerfile
  Auction.Contracts/
    Events/
    Protos/
  Auction.Infrastructure/
    Entities/
    Persistence/
  Auction.Hub/
    Hubs/
    Dockerfile
  Audit.Worker/
    Dockerfile
  Auction.Web/
    src/
    Dockerfile
  BidValidation.Service/
    Services/
    Dockerfile
docker-compose.yml
```

## Thành phần và ranh giới

- **Auction.API**: ASP.NET Core Web API, nơi đặt REST API cho phiên đấu giá và lượt đặt giá. Project đã khai báo client gRPC đến BidValidation, EF Core/Npgsql và RabbitMQ.
- **BidValidation.Service**: ASP.NET Core gRPC server độc lập, nghe HTTP/2 theo `Grpc:Port` (mặc định 8080). RPC `ValidateBid` kiểm tra auction/bidder IDs, existence, status, time window, current/starting price, bid amount và minimum increment; trả `IsValid`, `Message`, `MinimumAllowedBidMinorUnits` cùng `ErrorCode`.
- **Auction.Hub**: SignalR Hub tại `/hubs/auctions`; mỗi auction có group riêng. Consumer RabbitMQ riêng nhận `BidPlacedEvent` và broadcast giá/người đặt/thời gian đến group; event `AuctionEndedEvent` được chuyển thành `AuctionEnded`.
- **Auction.Web**: giao diện React/TypeScript/Vite tiếng Việt, responsive; gọi REST API cho danh sách/chi tiết/bid/tạo phiên và kết nối SignalR cho giá realtime.
- **Audit.Worker**: worker độc lập consume `BidPlaced` từ RabbitMQ, ghi `AuditLogs` qua EF Core/PostgreSQL và khử trùng lặp theo `EventId`. Consumer ACK sau khi lưu thành công; lỗi tạm thời được chuyển qua retry queue TTL, lỗi quá số lần retry được chuyển vào dead-letter queue.
- **Auction.Contracts**: protobuf `BidValidation` và event `BidPlacedEvent`, được tham chiếu bởi API, validation service và worker. Giá gRPC truyền dưới dạng integer minor units (1/100 đơn vị tiền) để tránh lỗi làm tròn số thực; thời gian phiên dùng protobuf Timestamp.
- **Auction.Infrastructure**: chứa sáu entity, quan hệ EF Core, `AuctionDbContext`, design-time factory và migration PostgreSQL. Giá được lưu dạng `numeric(18,2)`; khóa chính là UUID. Các FK dùng `RESTRICT` để bảo vệ lịch sử; WinnerId cho phép null. DB có unique index email, index cho FK và các check constraint về giá/thời gian.
- **PostgreSQL / RabbitMQ**: được khởi chạy bằng Compose. Schema DB có các bảng `Users`, `Products`, `Auctions`, `Bids`, `AuditLogs` và `OutboxMessages`. API ghi bid và outbox trong cùng transaction; publisher gửi event persistent với publisher confirms. Worker ghi audit idempotent theo EventId.

Trong môi trường Development, API tự áp dụng migration và tạo dữ liệu mẫu nếu chưa có seller mẫu. Seed gồm hai user, một product, auction, bid, audit log và outbox message; mật khẩu seed là placeholder không dùng để đăng nhập. API có endpoint `GET /health/database` trả về khả năng kết nối và số dòng của từng bảng.

## Yêu cầu môi trường

- .NET SDK 10
- Node.js 22 trở lên (chỉ cần nếu chạy frontend ngoài Docker)
- Docker Desktop với Docker Compose v2 (chỉ cần nếu chạy toàn bộ stack)

## Build solution

```powershell
dotnet restore .\OnlineAuction.slnx
dotnet build .\OnlineAuction.slnx --no-restore
```

## Tạo/cập nhật PostgreSQL schema

Khởi động PostgreSQL:

```powershell
docker compose up -d postgres
```

Khôi phục local EF CLI tool và áp dụng migration vào database:

```powershell
dotnet tool restore
dotnet tool run dotnet-ef migrations list --project .\src\Auction.Infrastructure\Auction.Infrastructure.csproj --startup-project .\src\Auction.API\Auction.API.csproj
dotnet tool run dotnet-ef database update --project .\src\Auction.Infrastructure\Auction.Infrastructure.csproj --startup-project .\src\Auction.API\Auction.API.csproj
```

Để tạo migration mới sau khi đổi model:

```powershell
dotnet tool run dotnet-ef migrations add <MigrationName> --project .\src\Auction.Infrastructure\Auction.Infrastructure.csproj --startup-project .\src\Auction.API\Auction.API.csproj --output-dir Persistence\Migrations
```

Factory dùng `ConnectionStrings__AuctionDatabase` nếu biến này được đặt; nếu không, dùng connection string local mặc định giống Compose. Thay password mặc định bằng secret riêng khi chạy ngoài môi trường phát triển.

Khởi động API trong Development để tự chạy idempotent seed, sau đó xem health và dữ liệu:

```powershell
dotnet run --project .\src\Auction.API\Auction.API.csproj
Invoke-RestMethod http://localhost:5180/health/database | ConvertTo-Json -Depth 5
@'
SELECT table_name
FROM information_schema.tables
WHERE table_schema = 'public'
ORDER BY table_name;
SELECT "Email", "Role" FROM "Users";
SELECT "Amount", "Status" FROM "Bids";
'@ | docker compose exec -T postgres psql -U auction -d auction
```

## Khởi chạy bằng Docker Compose

```powershell
docker compose up --build
```

Endpoints:

| Thành phần | Endpoint |
|---|---|
| Auction.API | `http://localhost:5100` |
| BidValidation.Service (gRPC/HTTP2, không phải REST) | `http://localhost:5101` |
| Auction.Hub | `http://localhost:5102/hubs/auctions` |
| Auction.Web | `http://localhost:5173` |
| PostgreSQL | `localhost:5432` |
| RabbitMQ AMQP | `localhost:5672` |
| RabbitMQ Management UI | `http://localhost:15672` |

API và Hub có endpoint kiểm tra tình trạng tại `/health`. RabbitMQ UI dùng thông tin mặc định `auction` / `auction_dev_password`.

Auction.API dùng allowlist CORS tại `Cors:AllowedOrigins` (Compose khai báo `localhost:5173`, `5100` và `3000`). Thêm origin frontend bằng biến môi trường `Cors__AllowedOrigins__N`; không dùng wildcard cho API triển khai.

Các thông tin đăng nhập mặc định trong Compose chỉ dành cho phát triển cục bộ. Ghi đè chúng bằng `POSTGRES_PASSWORD`, `RABBITMQ_USER` và `RABBITMQ_PASSWORD` trong môi trường trước khi chạy; không dùng các giá trị mặc định ở môi trường triển khai.

## EduSubmit GraphQL tối giản

Auction.API cung cấp endpoint `POST /graphql` cho màn hình chi tiết bài nộp trong mini system EduSubmit. Dữ liệu demo in-memory thuộc submission `sub-001`; GraphQL Playground/BananaCakePop chạy tại `http://localhost:5100/graphql` khi dùng Compose hoặc `http://localhost:5180/graphql` khi chạy API local.

Lược đồ màn hình gồm `Submission`, `Student`, `Assignment`, `Course` và `Attachment`:

```graphql
type Query {
  submission(id: ID!): Submission
}

type Submission {
  id: ID!
  title: String!
  status: String!
  score: Decimal
  feedback: String
  submittedAt: DateTime!
  student: Student!
  assignment: Assignment!
  attachments: [Attachment!]!
}
```

Truy vấn đầy đủ:

```graphql
query SubmissionDetail($id: ID!) {
  submission(id: $id) {
    id
    title
    status
    score
    feedback
    submittedAt
    student { name email }
    assignment {
      title
      dueAt
      course { code name }
    }
    attachments { fileName mimeType sizeBytes }
  }
}
```

Truy vấn chỉ lấy các trường cần cho tiêu đề màn hình:

```graphql
query SubmissionHeader($id: ID!) {
  submission(id: $id) {
    title
    status
    score
  }
}
```

Gửi biến `"id": "sub-001"` cùng truy vấn bằng JSON. Hai truy vấn cho thấy GraphQL chỉ trả các trường được yêu cầu; truy vấn header không trả sinh viên, bài tập, phản hồi hoặc tệp đính kèm.

## EduSubmit REST -> gRPC

`Auction.API` cung cấp REST bên ngoài để quan sát luồng dữ liệu mini system EduSubmit đi qua gRPC nội bộ:

```text
REST /api/submissions/{id}
  -> EduSubmit.EduSubmitClient trong Auction.API
  -> RPC GetSubmission
  -> EduSubmitGrpcService trong BidValidation.Service
  -> SubmissionReply
  -> JSON REST response
```

Contract gRPC được khai báo tại `src/Auction.Contracts/Protos/edu_submit.proto`. Trong Docker Compose, REST API chạy trong container `auction-api`, còn gRPC EduSubmit và BidValidation chạy trong container `bidvalidation`; API gọi gRPC qua `Services__EduSubmit__Address=http://bidvalidation:8080`.

Ví dụ:

```powershell
Invoke-RestMethod http://localhost:5100/api/submissions/sub-001 | ConvertTo-Json -Depth 8
Invoke-RestMethod http://localhost:5100/api/submissions/not-found
```

`sub-001` trả dữ liệu submission, sinh viên, bài tập, khóa học và tệp đính kèm. ID không tồn tại trả `404`; khi BidValidation container dừng hoặc gRPC timeout, REST API trả `503` sau timeout cấu hình.

## Auction REST API

Swagger UI: `http://localhost:5100/swagger` khi chạy bằng Compose, hoặc `http://localhost:5180/swagger` khi chạy API cục bộ. JSON OpenAPI cũng được cung cấp tại `/swagger/v1/swagger.json`.

Client gRPC của API dùng `Services:BidValidation:Address` và timeout `Services:BidValidation:TimeoutSeconds` (mặc định 5 giây); có thể ghi đè bằng biến môi trường `Services__BidValidation__Address` và `Services__BidValidation__TimeoutSeconds`. Trong Compose, client gọi `http://bidvalidation:8080`, server lắng nghe HTTP/2 ở cổng 8080. Server port cấu hình qua `Grpc:Port` / `Grpc__Port`.

Protobuf contract ở `src/Auction.Contracts/Protos/bid_validation.proto`. Giá được truyền theo minor units, ví dụ 101.00 → `bid_amount_minor_units: 10100`. Request còn chứa `auction_exists` (kết quả lookup của API) và `minimum_increment_minor_units`. Response trả `is_valid`, `message`, `minimum_allowed_bid_minor_units` và `error_code`. Server kiểm tra auction tồn tại/Active, thời gian bắt đầu-kết thúc, bid dương, bid lớn hơn current price, không thấp hơn starting price và đủ bước giá.

`POST /api/auctions` nhận thông tin sản phẩm và phiên đấu giá cùng lúc. `SellerId` phải là user đã tồn tại; Development seed tạo seller `11111111-1111-1111-1111-111111111111` và bidder `22222222-2222-2222-2222-222222222222`. Thời gian phải ở tương lai hoặc hiện tại, `EndTime` sau `StartTime`. Tiền có tối đa 2 chữ số thập phân; bước giá mặc định là `1.00` (cấu hình `Auctions:MinimumBidIncrement`).

Ví dụ request tạo phiên (điều chỉnh thời gian để `EndTime` còn ở tương lai):

```json
{
  "productName": "Máy ảnh cổ",
  "productDescription": "Tình trạng tốt",
  "imageUrl": "https://example.com/camera.jpg",
  "startingPrice": 150000,
  "sellerId": "11111111-1111-1111-1111-111111111111",
  "startTime": "2026-11-19T18:00:00Z",
  "endTime": "2026-11-19T21:00:00Z"
}
```

Tạo thành công trả `201 Created` và Location đến phiên vừa tạo:

```json
{
  "id": "8163d645-d8bd-4b22-b485-35f0d8461cca",
  "product": {
    "id": "7ebf5872-8412-444d-9faa-9fb5a610f839",
    "name": "Máy ảnh cổ",
    "description": "Tình trạng tốt",
    "imageUrl": "https://example.com/camera.jpg",
    "startingPrice": 150000,
    "sellerId": "11111111-1111-1111-1111-111111111111"
  },
  "startTime": "2026-11-20T00:00:00+00:00",
  "endTime": "2026-11-20T03:00:00+00:00",
  "currentPrice": 150000,
  "status": "Active",
  "winnerId": null
}
```

Các endpoint còn lại:

| Method / path | Mô tả | Kết quả chính |
|---|---|---|
| `GET /api/auctions?status=Active` | Danh sách, có thể lọc `Scheduled`, `Active`, `Closed` | `200 OK` |
| `GET /api/auctions/{id}` | Chi tiết cùng sản phẩm và giá hiện tại | `200 OK`, `404 Not Found` |
| `POST /api/auctions/{id}/bids` | Đặt giá; gọi Bid Validation qua gRPC | `201 Created`, `400`, `404`, `409`, `503` |
| `GET /api/auctions/{id}/bids` | Lịch sử giá đã chấp nhận | `200 OK`, `404 Not Found` |

Request đặt giá:

```json
{
  "bidderId": "22222222-2222-2222-2222-222222222222",
  "amount": 151000
}
```

Response `201 Created`:

```json
{
  "id": "93169cbf-060c-44c0-b16b-038027d2e296",
  "auctionId": "8163d645-d8bd-4b22-b485-35f0d8461cca",
  "bidderId": "22222222-2222-2222-2222-222222222222",
  "bidderName": "Demo Bidder",
  "amount": 151000,
  "createdAt": "2026-11-19T18:06:00+00:00",
  "status": "Accepted"
}
```

Bid không hợp lệ trả `400` và có thể kèm giá tối thiểu:

```json
{
  "status": 400,
  "error": "Bid is below the minimum allowed bid of 151001.00.",
  "minimumAllowedBid": 151001
}
```

Bid được xác nhận sẽ cập nhật giá, lưu bid và `BidPlacedEvent` vào outbox trong cùng transaction. Outbox publisher gửi event JSON persistent, có publisher confirms, đến topic exchange bền vững `auction.events`, routing key `auction.bid.placed`, queue bền vững `audit.bid-placed`. Outbox chỉ đánh dấu đã gửi sau broker confirm; nếu RabbitMQ tạm thời không sẵn sàng, message vẫn nằm trong outbox để gửi lại. Worker lưu audit với `EventId` unique, nên giao lại message không tạo audit trùng.

Khi lỗi xử lý, worker phát message persistent sang exchange `auction.audit.retry`; queue `audit.bid-placed.retry` giữ message theo TTL 10 giây rồi dead-letter lại exchange chính để thử lại (tối đa 5 lần). Khi vượt số lần retry, message được chuyển vào `audit.bid-placed.dead`. Consumer dùng manual ACK; nếu publish bản retry/dead-letter thất bại, worker NACK và requeue message gốc.

Khởi chạy toàn bộ stack và build image mới:

```powershell
docker compose up --build -d
docker compose ps
docker compose logs -f auction-api audit-worker
```

Tạo một bid hợp lệ qua Swagger tại `http://localhost:5100/swagger`, sau đó kiểm tra outbox/audit trong PostgreSQL:

```powershell
@'
SELECT "Id", "EventType", "CreatedAt", "ProcessedAt"
FROM "OutboxMessages"
ORDER BY "CreatedAt" DESC
LIMIT 10;
SELECT "Id", "EventId", "AuctionId", "UserId", "Action", "Details", "CreatedAt"
FROM "AuditLogs"
ORDER BY "CreatedAt" DESC
LIMIT 10;
'@ | docker compose exec -T postgres psql -U auction -d auction
```

RabbitMQ Management UI: `http://localhost:15672` (thông tin đăng nhập Compose mặc định `auction` / `auction_dev_password`). Chọn **Queues and Streams** để quan sát `audit.bid-placed`, `audit.bid-placed.retry` và `audit.bid-placed.dead`; consumer ACK nhanh nên message hợp lệ thường chỉ xuất hiện thoáng qua ở queue chính.

## Cập nhật giá theo thời gian thực (SignalR)

`AuctionHub` được map tại `http://localhost:5102/hubs/auctions`. Client gọi `JoinAuction(auctionId)` và `LeaveAuction(auctionId)` với UUID phiên đấu giá; server chuẩn hóa UUID và chỉ gửi đến group `auction:{auctionId}` tương ứng. Consumer SignalR dùng queue bền vững riêng `hub.auction-events`, bind vào `auction.events` với routing key `auction.bid.placed` và `auction.ended`; queue này tách khỏi queue của Audit.Worker để cả hai service đều nhận mỗi event.

Khi bid hợp lệ được xử lý, client trong group nhận:

- `ReceiveNewBid`: `auctionId`, `bidId`, `bidderId`, `bidderName`, `amount`, `currentPrice`, `createdAt`.
- `AuctionUpdated`: `auctionId`, `currentPrice`, `updatedAt`.
- `AuctionEnded`: handler được nối với event RabbitMQ `AuctionEndedEvent` (routing key `auction.ended`), gồm `auctionId`, `winnerId`, `endedAt`. `AuctionCloserService` quét các phiên hết hạn, đóng phiên, xác định người dẫn đầu và ghi event qua transactional outbox để Hub phát realtime.

### Kiểm thử bằng hai cửa sổ trình duyệt

1. Khởi chạy stack và mở hai cửa sổ/cửa sổ ẩn danh độc lập tới `http://localhost:5100/swagger`. Mở Developer Tools → Console ở cả hai.
2. Trong mỗi console, nạp SignalR JavaScript client:

   ```javascript
   const signalRScript = document.createElement("script");
   signalRScript.src = "https://cdn.jsdelivr.net/npm/@microsoft/signalr@10.0.0/dist/browser/signalr.min.js";
   document.head.appendChild(signalRScript);
   ```

3. Sau khi script tải xong, chạy trong từng cửa sổ (dùng cùng UUID phiên đang `Active`):

   ```javascript
   const auctionId = "935de05f-0ed9-4e92-b351-dea77a3dfc2b";
   const connection = new signalR.HubConnectionBuilder()
     .withUrl("http://localhost:5102/hubs/auctions")
     .withAutomaticReconnect()
     .build();

   connection.on("ReceiveNewBid", bid => console.log("New bid:", bid));
   connection.on("AuctionUpdated", update => console.log("Auction updated:", update));
   connection.on("AuctionEnded", ended => console.log("Auction ended:", ended));
   connection.onreconnecting(error => console.warn("Reconnecting:", error));
   connection.onreconnected(async () => {
     console.info("Reconnected; joining auction again.");
     await connection.invoke("JoinAuction", auctionId);
   });

   await connection.start();
   await connection.invoke("JoinAuction", auctionId);
   ```

   `withAutomaticReconnect()` không thử lại lần kết nối đầu tiên nếu Hub chưa sẵn sàng; chỉ chạy `start()` sau khi `http://localhost:5102/health` trả trạng thái `ok`. Sau khi reconnect, SignalR tạo connection mới nên handler `onreconnected` phải join lại group như ví dụ.

4. Từ Swagger ở cửa sổ thứ nhất, gọi `POST /api/auctions/{id}/bids` với bidder hợp lệ và mức giá cao hơn giá hiện tại (ít nhất bước giá cấu hình). Response phải là `201`.
5. Cả hai console phải in `ReceiveNewBid` và `AuctionUpdated` với giá, `bidderName`, `createdAt` giống response của bid; cửa sổ không join phiên đó không nhận các event. Không cần reload.
6. Để kiểm tra reconnect, tạm dừng rồi khởi động lại container Hub: `docker compose restart auction-hub`. Console sẽ báo reconnect; sau đó client tự join group lại và tiếp tục nhận bid tiếp theo.

Hub CORS chỉ cho phép các origin cấu hình trong `Cors:AllowedOrigins` (Compose khai báo `localhost:5100`, `5102`, `5173`, `3000`). Thêm origin của frontend tại `src/Auction.Hub/appsettings.json` hoặc biến môi trường `Cors__AllowedOrigins__N`; không dùng wildcard cùng credentials trong triển khai.

## Giao diện website

Frontend là React + TypeScript + Vite trong `src/Auction.Web`; khi chạy Compose, Vite phục vụ ở `http://localhost:5173`. Vite proxy `/api` đến Auction.API và `/hubs` qua WebSocket đến Auction.Hub, vì vậy trình duyệt không cần gọi RabbitMQ hoặc PostgreSQL trực tiếp.

Chạy backend và frontend:

```powershell
docker compose up --build -d
docker compose ps
Invoke-RestMethod http://localhost:5173
```

Mở `http://localhost:5173`; frontend tải danh sách phiên thật từ `GET /api/auctions`. Chọn phiên để xem chi tiết, lịch sử bid và cập nhật trực tiếp từ SignalR. Màn hình đang dùng user Development được seed bởi backend (`Demo Bidder`/`Demo Seller`) để gửi bid và tạo phiên; có thể thay bằng `VITE_DEMO_BIDDER_ID` và `VITE_DEMO_SELLER_ID`. Không dùng định danh Development này làm cơ chế đăng nhập hoặc phân quyền trong triển khai thật.

Nếu chạy Vite trực tiếp trên máy thay vì Compose:

```powershell
Set-Location .\src\Auction.Web
Copy-Item .env.example .env.local
npm ci
npm run dev
```

Frontend tự proxy API đến `localhost:5100` và Hub đến `localhost:5102`. Có thể cấu hình các biến `VITE_API_PROXY_TARGET`, `VITE_HUB_PROXY_TARGET`, `VITE_DEMO_BIDDER_ID`, `VITE_DEMO_SELLER_ID` trong `.env.local`.

Các trang đã có: thị trường đấu giá với tìm kiếm/lọc/sắp xếp, chi tiết sản phẩm với countdown/lịch sử/bid realtime, kênh người bán để tạo và xem phiên theo SellerId, cùng dashboard quản trị chỉ đọc dữ liệu phiên và lịch sử đang có. Trang đăng ký/đăng nhập được trình bày nhưng vô hiệu hóa submit vì backend hiện chưa có API tài khoản. Quản lý Users/Products và thao tác quản trị cũng được ghi chú rõ là chưa hỗ trợ; giao diện không sinh dữ liệu giả hoặc giả lập đăng nhập.

Build frontend độc lập trong container:

```powershell
docker compose build auction-web
```

Đã kiểm tra qua các container riêng của API và gRPC server: bid hợp lệ `201`; bid bằng 0/âm, bằng current price hoặc dưới bước giá `400`; phiên chưa bắt đầu/kết thúc/chưa Active `409`; auction không tồn tại `404`; khi gRPC server dừng, API trả `503` sau timeout cấu hình.

## Phạm vi hiện tại

Database schema, migration, dữ liệu phát triển, REST endpoint phiên đấu giá/đặt giá, gRPC validation, transactional outbox, RabbitMQ audit consumer, worker đóng phiên và phát `AuctionEnded`, SignalR broadcast giá/phiên kết thúc và frontend web đã được thiết lập. API đăng nhập/đăng ký, quản lý Users/Products và phân quyền admin chưa được triển khai.
