# BACKEND CODE AUDIT REPORT — TECHORA (.NET 10)

> **Phạm vi:** Rà soát toàn diện mã nguồn Backend tại `d:\TECHORA\TECHORA` (chỉ đọc và lập kế hoạch, **chưa** chỉnh sửa code).
> **Thời điểm kiểm tra:** 2026-12-22
> **Kết quả build & test hiện tại:** `dotnet test Techora.slnx --no-restore` → **41/41 Passed** (0 Failed, 0 Skipped, 30s, chạy trên `InMemoryDatabase`), kèm cảnh báo bảo mật NuGet (`NU1902`/`NU1903`).

---

## 1. Tổng quan kiến trúc Backend

TECHORA Backend được xây dựng theo mô hình **Modular Monolith** trên **.NET 10 (`net10.0`)** với kiến trúc phân tách module theo domain:

| Project | Vai trò chính | Phụ thuộc Project |
| :--- | :--- | :--- |
| `Techora.Shared` | Contracts (`ApiResponse`, `PageResponse`), `AppException`, `Options`, `ICacheStore`, `IOtpSender`, `SecurityConstants` | *(Không có)* |
| `Techora.Identity` | Auth (JWT/OTP/Google), Users, Addresses, Search History, Audit Logs | `Techora.Shared` |
| `Techora.Catalog` | Categories, Brands, Products, Variants, Reviews, Storage interface (`IStorageService`) | `Techora.Shared`, `Techora.Identity` |
| `Techora.Commerce` | Cart, Wishlist, Inventory, Stock Reservations, Promotions, Vouchers, Resilience Guard | `Techora.Shared`, `Techora.Identity`, `Techora.Catalog` |
| `Techora.Ordering` | Orders, State Machine, Payments/QR, Shipments, Returns, Workers (`OrderExpirationProcessor`, `OutboxProcessor`) | `Techora.Shared`, `Techora.Identity`, `Techora.Catalog`, `Techora.Commerce` |
| `Techora.Portal` | FAQs, Notifications, Support Tickets, Live Chat (`ChatHub`), Admin Reports, Admin SSE | `Techora.Shared`, `Techora.Identity`, `Techora.Catalog`, `Techora.Ordering` |
| `Techora.Api` | Host ASP.NET Core, `Program.cs`, `TechoraDbContext`, `DatabaseInitializer`, Infrastructure (`Redis`, `MinIO`, `SMTP/eSMS`), Controllers | Tất cả 6 project trên |
| `tests/Techora.Tests` | Integration tests (`WebApplicationFactory` + EF InMemory) và Unit tests | `Techora.Api` |

**Luồng xử lý chuẩn:** `Controller (Techora.Api/Modules/*)` → `FluentValidationFilter` / Model Binding → `Service (Techora.<Module>/Services)` → `I<Module>DbContext` (`TechoraDbContext`) → `MySQL` / `Redis` / `MinIO`.

---

## 2. Kết quả kiểm tra từng Phase (Phase 0 → Phase 9)

### Phase 0 — Project Structure & Inventory
- **Đạt:** Cấu trúc 7 project + 1 project test rõ ràng, **không có circular `<ProjectReference>`** (tạo thành DAG chuẩn).
- **Cần lưu ý:**
  - Tất cả 5 module library (`Identity`, `Catalog`, `Commerce`, `Ordering`, `Portal`) đều khai báo `<FrameworkReference Include="Microsoft.AspNetCore.App" />` dù phần lớn không cần API của ASP.NET Core (chỉ `Techora.Portal` cần SignalR `Hub`, `Techora.Catalog` dùng `IFormFile`).
  - `Techora.Api.csproj` khai báo thừa `BCrypt.Net-Next` (đã có ở `Techora.Identity`) và `FluentValidation.DependencyInjectionExtensions` (trong khi `FluentValidation` nằm ở `Techora.Shared`), chưa dùng `Directory.Packages.props`.
  - Một số file lớn/nhiều trách nhiệm: `OrdersService.cs` (958 dòng), `ProductService.cs` (667 dòng), `AuthenticationService.cs` (589 dòng), `ChatService.cs` (558 dòng), `PortalContentAndSupportServices.cs` (467 dòng, gộp 4 service vào 1 file).

### Phase 1 — Architecture & Design
- **Đạt:** Controller mỏng, không nhét business logic nặng vào Controller; sử dụng `I<Module>DbContext` interface giúp các module không phụ thuộc trực tiếp vào `TechoraDbContext` của `Techora.Api`.
- **Cần cải thiện:**
  - `TechoraDbContext` có method `AddOrderNotification(...)` mang tính business helper đặt trong DbContext.
  - `UsersController` và `AdminUsersController` gọi trực tiếp static helper `AuthenticationController.GetRequiredUserId(User)` thay vì dùng helper chung ở `Techora.Shared` hoặc `ClaimsPrincipal` extension.
  - Lặp code ở nhiều nơi: logic xác thực/cooldown OTP lặp 4 lần (`AuthenticationService` và `UsersService`); `ParseIsoDateTime` / `FormatIsoUtc` lặp ở `PromotionService` và `VoucherService`; `OrdersService`, `PaymentService`, `ShipmentService` có nhiều luồng hủy đơn không đồng bộ side-effect.

### Phase 2 — API Design & Validation
- **Đạt:** Chuẩn hóa response qua `ApiResponse<T>` và `PageResponse<T>`; có `FluentValidationFilter` và `InvalidModelStateResponseFactory` trả về cùng format `400 VALIDATION_ERROR`. Có hỗ trợ route parity `/api/v1` và `/nextgen/api/v1`.
- **Cần cải thiện:**
  - Thiếu `[ProducesResponseType]` / `ProducesProblem` trên gần như toàn bộ Controller (OpenAPI/Scalar chưa mô tả đủ schema lỗi).
  - Thiếu đồng bộ route/query naming: `AdminOrdersController` dư `[Route("admin/orders")]`, `AdminReturnsController` dùng cả `limit` và `size`.
  - Nhiều DTO thiếu validation giới hạn độ dài (`MaxLength`), khoảng giá trị (`[Range]`) hoặc kiểm tra enum/scheme URL: `RegisterInitiateRequest`, `ResetPasswordRequest`, `ChangePasswordRequest`, `UserAddressRequest`, `UpdateUserStatusRequest.LockReason`, `FaqRequest`, `SupportTicketCreateRequest`, giá sản phẩm, URL ảnh.
  - Một số API trả danh sách không phân trang: `GetMyTicketsAsync`, `GetAdminFaqsAsync`, `GetSlowMovingAsync`.

### Phase 3 — Security
- **Đạt:**
  - JWT ký `HmacSha256`, `ClockSkew = TimeSpan.Zero`, kiểm tra `TokenType` (`ACCESS` vs `REFRESH`), `Jti` blacklist trên Redis khi logout, và `TokenVersion` khi đổi mật khẩu/khóa user.
  - OTP dùng `RandomNumberGenerator.GetInt32`; mật khẩu hash bằng `BCrypt`.
  - Đã kiểm tra ownership (`UserId`) trên Orders, Cart, Wishlist, Addresses, Notifications, Chat client, Payment intent.
- **Vấn đề nghiêm trọng phát hiện:**
  - **Payment simulation công khai (`[AllowAnonymous]` `simulate-callback`, `simulate-success`)** cho phép tự đánh dấu đơn hàng đã thanh toán mà không cần chữ ký webhook hay gate môi trường.
  - **Stored XSS & Upload Security (`StorageController` + `MinioStorageService`):** cho phép `image/svg+xml`, chỉ check `Content-Type` header (không check magic bytes/extension, không gọi `StatObjectAsync` khi confirm), và `StorageController` chỉ gắn `[Authorize]` (customer thường có thể upload vào bucket admin `PRODUCTS`/`BRANDS`/`BANNERS`).
  - **RateLimiter IP Spoofing (`Program.cs`):** đọc thẳng header `X-Forwarded-For` mà không cấu hình `UseForwardedHeaders` / `KnownProxies`, cho phép client giả mạo IP để bypass `auth-strict` và `GlobalLimiter`.
  - **Rate limiting thiếu trên nhiều endpoint Auth nhạy cảm** (`GoogleLogin`, `Register*`, `ForgotPassword`, `ResetPassword`, `RefreshToken`) + Account Enumeration trên `ForgotPasswordAsync` (404 vs 200).
  - **Secrets trong `appsettings.json` & `docker-compose.dotnet.yml`:** mật khẩu DB/Redis/MinIO và `Jwt:SecretKey` dev nằm sẵn trong file config gốc; `AuthOptions.CookieSecure` mặc định `false`.
  - **Role mismatch LiveChat:** `AdminChatController`, `ChatHub`, `ChatService` chỉ cho `STAFF`, khóa mất quyền của `ADMIN`.
  - **Public API lộ dữ liệu ẩn:** `BrandsController`/`CategoriesController` nhận `?includeHidden=true` không cần auth; `ShipmentsController.Track` cho phép bỏ qua `?phone=` khi tra cứu ẩn danh; `ReviewService` tin tưởng `OrderItemId` từ client để gắn `IsVerifiedPurchase = true`.

### Phase 4 — Business Logic & Data Flow
- **Đạt:** `StockReservationService` khóa `VariantId` theo thứ tự tăng dần để tránh deadlock, dùng atomic SQL `UPDATE` trên MySQL, có `InventoryResilienceGuard` (bulkhead + circuit breaker), và checkout có `Idempotency-Key` lock + unique index.
- **Vấn đề nghiêm trọng phát hiện:**
  - **Voucher race condition:** `VoucherEntity.UsedCount++` cập nhật trên memory EF không có `ConcurrencyToken` hay atomic SQL `UPDATE ... WHERE used_count < usage_limit`.
  - **Race condition Hủy/Hết hạn đơn vs Thanh toán:** `CancelOrderAsync` và `OrderExpirationProcessor` release stock (commit transaction riêng) **trước** khi kiểm tra `order.Version` và chuyển trạng thái `CANCELLED`, có thể tạo ra đơn `PAID` + `WAITING_CONFIRMATION` nhưng `StockReservation` đã bị `RELEASED`.
  - **Lỗi trạng thái Payment:** `MarkPaymentSuccessAsync` vẫn set `PAID` cho đơn đã `CANCELLED`; `PaymentEntity` thiếu `Version` concurrency token; `MarkPaymentFailureAsync` không chặn ghi đè khi payment đã `PAID` và quên hoàn `voucher.UsedCount` + event `ORDER_CANCELLED`.
  - **Trust client `ShippingFee`:** `CreateOrderCoreAsync` nhận `request.ShippingFee` từ client thay vì luôn tính phía server.
  - **Non-transactional `CreateOrderCoreAsync`:** lưu `Order` trước, rồi mở transaction riêng ở `StockReservationService`, rồi mới lưu `OrderItems`/xóa `CartItems` → có thể tạo đơn rỗng không có item nếu bước sau lỗi.
  - **Email update OTP gửi nhầm về email cũ** thay vì xác minh email mới (`UsersService.RequestProfileUpdateAsync`).
  - **OTP brute-force race & TTL reset:** đếm `Attempts` không atomic và reset lại full `120s` TTL mỗi lần nhập sai.
  - **Refresh token rotation race:** `RefreshTokenAsync` check-then-revoke không atomic, dễ gây false-positive reuse detection làm văng session hợp lệ khi tab gọi song song.

### Phase 5 — Database & Entity Framework Core
- **Đạt:** Đã tách toàn bộ Fluent API configuration sang các class `IEntityTypeConfiguration<TEntity>` theo từng module; đọc dữ liệu dùng `.AsNoTracking()` rất đều; `ProductService.BaseProductQuery()` có `.AsSplitQuery()`.
- **Vấn đề nghiêm trọng:**
  - **Chưa có EF Core Migrations:** dùng `EnsureCreatedAsync` + raw SQL DDL (`CREATE TABLE IF NOT EXISTS`, `CREATE UNIQUE INDEX`) trong `DatabaseInitializer.cs` — rủi ro cao khi nâng cấp schema production.
  - **Thiếu nhiều Index quan trọng** trên `audit_logs`, `inventory_transactions`, `products`, `reviews`, `notifications`, `support_tickets`, `faqs`.
  - **Cascade Delete quá tay:** xóa `User` sẽ cascade xóa `Reviews`, `SupportTickets`, `ChatConversations`.
  - **Nhiều query tải nguyên bảng vào RAM** (chi tiết ở Mục 6 & Mục 8).

### Phase 6 — Performance & Scalability
- **Nút thắt lớn:**
  - `ProductService.GetProductsAsync` / `GetFeaturedAsync` tải toàn bộ sản phẩm + `Reviews` vào RAM trước khi filter/sort/paginate.
  - `AdminReportsService.GetRevenueAnalyticsAsync` & `GetTopSellingAsync` tải toàn bộ `Orders` và `OrderItems` vào RAM để `Sum`/`GroupBy`.
  - `AdminUsersService.GetSummaryAsync`, `PromotionService.GetAdminPromotionsAsync`, `AdminInventoryService.GetInventoriesAsync`, `PaymentService.GetLedgerSummaryAsync` đều gọi `ToListAsync()` trước khi tổng hợp/lọc.
  - `GetAdminOrdersAsync` và `TrackShipmentAsync` dính nguy cơ Cartesian Explosion do `.Include()` nhiều collection không dùng `.AsSplitQuery()`.
  - N+1 query ở `CategoryService.GetVariantSchemaAsync`, `OrdersService.ReceiveReturnOrderAsync`, `ReturnService.InspectReturnAsync`.
  - `Program.cs` `OnTokenValidated` query DB `Users` trên mọi HTTP request đã xác thực (chưa cache ngắn trên Redis).
  - `ICacheStore` chưa được dùng cho dữ liệu nóng ít đổi (Category tree, Brands, Featured Products, FAQs).
  - `RedisCacheStore` in-memory fallback (`_fallback`, `_fallbackLocks`) không có cơ chế dọn key hết hạn định kỳ.

### Phase 7 — Error Handling & Logging
- **Đạt:** Có `GlobalExceptionMiddleware` bắt `AppException` và `Exception` chưa xử lý, không lộ stack trace của lỗi 500 ra client.
- **Cần cải thiện:**
  - `MinioStorageService.UploadDirectAsync` trả `ex.Message` của MinIO ra ngoài qua `AppException.BadRequest(...)`.
  - `ProductService.cs:520` và `CategoryService.cs:188` dùng `catch { }` nuốt mọi exception khi parse JSON.
  - Thiếu `TraceId`/`CorrelationId` trong `ApiResponse` khi trả lỗi 500 để đối chiếu log nhanh; `JwtBearerEvents.OnForbidden` chưa kiểm tra `ctx.Response.HasStarted`.

### Phase 8 — Code Quality & Maintainability
- **Đạt:** Bật `Nullable=enable` và `ImplicitUsings=enable` đồng bộ ở tất cả `.csproj`; đặt tên rõ ràng, dễ hiểu; comment tiếng Việt tự nhiên.
- **Cần cải thiện:**
  - Một số file/method quá dài (`OrdersService.cs` 958 dòng, `ProductService.cs` 667 dòng, `PortalContentAndSupportServices.cs` 467 dòng).
  - Unused `using` ở 11 file thuộc module `Portal`.
  - Hardcoded/stubbed field: `TotalOrders = 0`, `TotalSpent = 0m` trong `AdminUsersService`; `UserAddressDto.District = string.Empty`; `CreateOrderRequest.ExpectedTotalAmount` khai báo nhưng không dùng.
  - `DateTime.UtcNow` gọi trực tiếp khắp nơi thay vì `TimeProvider` (làm test phụ thuộc thời gian phải sửa trực tiếp DB).

### Phase 9 — Testing & Configuration
- **Đạt:** Có 41 test cases (Unit + Integration) đều **pass 100%**.
- **Lỗ hổng lớn:**
  - Toàn bộ Integration Tests chạy trên `EF Core InMemoryDatabase`, bỏ qua hoàn toàn luồng SQL thực tế của `StockReservationService` (`ExecuteSqlInterpolatedAsync`), transaction rollback, unique constraint và `IsConcurrencyToken()`.
  - Chưa có test cho Register/OTP/Google/ForgotPassword/ResetPassword, Payment `simulate-callback` & `cancel`/`failure`, `OrderStateMachine.CanTransitionShipment`, và ma trận IDOR chéo user cho Orders/Payments/Cart/Returns/Notifications/Tickets.
  - Chưa có CI/CD pipeline (`.github/workflows`).
  - Cảnh báo bảo mật NuGet (`NU1902`/`NU1903`) trên `MailKit 4.11.0`, `MimeKit 4.11.0`, `System.Security.Cryptography.Pkcs 8.0.1`, `Microsoft.Bcl.Cryptography 10.0.2`.

---

## 3. Danh sách lỗi và vấn đề phát hiện

### Mức độ CRITICAL (6 vấn đề)

#### [CRIT-01] Endpoint giả lập thanh toán (`simulate-callback` / `simulate-success`) không được bảo vệ
- **File & Vị trí:** `Techora.Api/Modules/Ordering/Controllers/Client/PaymentController.cs` (L77–97); `Techora.Ordering/Services/PaymentService.cs` (L129, L220–265).
- **Mô tả hiện trạng:** `POST /api/v1/payments/simulate-callback` gắn `[AllowAnonymous]` không xác minh chữ ký webhook/API key/môi trường; `simulate-success` cho phép user tự xác nhận thanh toán đơn của mình.
- **Nguyên nhân:** Để endpoint demo/test trên controller production mà không gắn feature flag hoặc giới hạn môi trường.
- **Tác động thực tế:** Bất kỳ ai (ẩn danh qua `simulate-callback` nếu biết/đoán `TransactionRef`, hoặc user đã đăng nhập qua `simulate-success`) có thể tự chuyển đơn hàng sang `PAID` miễn phí.
- **Mức độ nghiêm trọng:** `CRITICAL`
- **Phương án cải thiện:** Chỉ cho phép `simulate-*` khi cấu hình bật rõ ràng ở môi trường non-production (hoặc yêu cầu `ADMIN` + config flag); bổ sung xác thực HMAC/signature cho webhook thật.
- **Thành phần bị ảnh hưởng:** `PaymentController`, `PaymentService`, Integration Tests.

#### [CRIT-02] Race Condition khi trừ lượt sử dụng Voucher (`UsedCount`)
- **File & Vị trí:** `Techora.Ordering/Services/OrdersService.cs` (L209–216, L271–275); `Techora.Commerce/Services/VoucherService.cs` (L68–144); `Techora.Commerce/Configurations/CommerceConfigurations.cs` (L137–159).
- **Mô tả hiện trạng:** Kiểm tra `UsedCount < UsageLimit` bằng `.AsNoTracking()`, sau đó tăng `voucherEntity.UsedCount++` trong EF Core mà không có concurrency token hay atomic SQL update.
- **Nguyên nhân:** Check-then-act không nguyên tử.
- **Tác động thực tế:** Nhiều request đặt hàng đồng thời có thể vượt quá `UsageLimit` của voucher và gây mất cập nhật (`lost update`).
- **Mức độ nghiêm trọng:** `CRITICAL`
- **Phương án cải thiện:** Dùng atomic SQL `UPDATE vouchers SET used_count = used_count + 1 WHERE voucher_id = @id AND is_active = 1 AND (usage_limit IS NULL OR used_count < usage_limit)` trong transaction checkout, kiểm tra affected rows = 1.
- **Thành phần bị ảnh hưởng:** `OrdersService`, `VoucherService`, `VoucherConfiguration`.

#### [CRIT-03] Race Condition giữa Hủy/Hết hạn đơn và Thanh toán thành công làm mất giữ kho
- **File & Vị trí:** `Techora.Ordering/Services/OrdersService.cs` (L394–442); `Techora.Ordering/Workers/OrderExpirationWorker.cs` (L58–91); `Techora.Ordering/Services/PaymentService.cs` (L372–394).
- **Mô tả hiện trạng:** `CancelOrderAsync` và `OrderExpirationProcessor` gọi `_stockReservation.ReleaseStockForOrderAsync` (tự commit transaction riêng) *trước* khi lưu `order.Status = CANCELLED` (nơi check `order.Version`).
- **Nguyên nhân:** Nhả kho và cập nhật trạng thái đơn nằm ở 2 transaction tách rời.
- **Tác động thực tế:** Nếu `MarkPaymentSuccessAsync` chạy xen vào đúng lúc đó, kho đã bị `RELEASED` nhưng đơn vẫn chuyển thành `WAITING_CONFIRMATION` + `PAID`; sau này xuất kho sẽ bỏ qua hoặc bán âm kho.
- **Mức độ nghiêm trọng:** `CRITICAL`
- **Phương án cải thiện:** Chạy chuyển trạng thái đơn (`Version` concurrency check) và `ReleaseStockForOrderAsync` trong **cùng một transaction**.
- **Thành phần bị ảnh hưởng:** `OrdersService`, `OrderExpirationProcessor`, `StockReservationService`, `PaymentService`.

#### [CRIT-04] Lỗi toàn vẹn trạng thái Payment (`PAID` trên đơn `CANCELLED`, ghi đè `PAID` thành `FAILED`, quên hoàn voucher)
- **File & Vị trí:** `Techora.Ordering/Services/PaymentService.cs` (L372–461).
- **Mô tả hiện trạng:**
  1. `MarkPaymentSuccessAsync` vẫn set `PaymentStatus = "PAID"` dù `order.Status == "CANCELLED"` mà không đưa vào `REFUND_PENDING`.
  2. `PaymentEntity` không có `Version` (`IsConcurrencyToken()`), nên callback đồng thời có thể phát trùng `PAYMENT_SUCCEEDED`.
  3. `MarkPaymentFailureAsync` không chặn khi `payment.Status == "PAID"`, và khi hủy đơn do lỗi thanh toán thì quên hoàn `voucher.UsedCount` và quên tạo outbox event `ORDER_CANCELLED`.
- **Nguyên nhân:** Thiếu state guard, thiếu concurrency token trên `PaymentEntity` và logic hủy đơn bị phân mảnh.
- **Tác động thực tế:** Sai lệch đối soát tiền, mất trạng thái cần hoàn tiền, và rò rỉ lượt dùng voucher.
- **Mức độ nghiêm trọng:** `CRITICAL`
- **Phương án cải thiện:** Thêm `Version` concurrency token cho `PaymentEntity`; xử lý/từ chối thanh toán nếu đơn đã `CANCELLED` (hoặc chuyển `REFUND_PENDING`); chặn `MarkPaymentFailureAsync` ghi đè `PAID`; dùng chung logic hủy đơn.
- **Thành phần bị ảnh hưởng:** `PaymentService`, `PaymentEntity`, `OrderingConfigurations`.

#### [CRIT-05] Tải toàn bộ bảng vào RAM trong `ProductService` và `AdminReportsService`
- **File & Vị trí:** `Techora.Catalog/Services/ProductService.cs` (L88, L140–152); `Techora.Portal/Services/Admin/AdminReportsService.cs` (L60, L186–195, L259–262, L294–303).
- **Mô tả hiện trạng:** `ProductService.GetProductsAsync` gọi `ToListAsync()` (kèm tất cả `Reviews`, `Variants`, `Images`, `Specs`) trước khi tìm kiếm/sắp xếp/phân trang. `AdminReportsService` tải toàn bộ `Orders` và `OrderItems` vào RAM để tính doanh thu và top-selling.
- **Nguyên nhân:** Thực hiện lọc, `GroupBy`, `Sum`, `OrderBy`, `Skip/Take` trên `IEnumerable` trong C# thay vì SQL.
- **Tác động thực tế:** API chậm nghiêm trọng và nguy cơ `OutOfMemoryException` khi số lượng đơn hàng/sản phẩm tăng.
- **Mức độ nghiêm trọng:** `CRITICAL`
- **Phương án cải thiện:** Đẩy toàn bộ lọc, `GroupBy`, `Sum`, `Count`, `OrderBy`, `Skip/Take` xuống EF Core SQL; tách đường tìm kiếm khỏi đường phân trang chuẩn và tính rating trung bình bằng projection/aggregation thay vì kéo hết `Reviews`.
- **Thành phần bị ảnh hưởng:** `ProductService`, `AdminReportsService`, `ProductsController`, `AdminReportsController`.

#### [CRIT-06] Lỗ hổng Stored XSS (`image/svg+xml`) & Phân quyền Upload theo Bucket
- **File & Vị trí:** `Techora.Api/Modules/Catalog/Controllers/Admin/StorageController.cs` (L11, L36–45); `Techora.Api/Infrastructure/MinioStorageService.cs` (L16–19, L72–93, L121–148, L150–197).
- **Mô tả hiện trạng:** `AllowedMimeTypes` cho phép `image/svg+xml`; chỉ tin `ContentType` header (không check magic bytes/extension, không gọi `StatObjectAsync` ở `ConfirmUploadAsync`); `StorageController` chỉ yêu cầu `[Authorize]` nên mọi `CUSTOMER` đều upload được vào bucket `PRODUCTS`, `BRANDS`, `BANNERS`; `storageType` đưa thẳng vào `objectKey` mà không whitelist.
- **Nguyên nhân:** Thiếu kiểm tra nội dung file thực tế, cho phép định dạng chứa script (`SVG`) và thiếu RBAC theo `storageType`.
- **Tác động thực tế:** User thường có thể upload file SVG chứa `<script>` (Stored XSS) hoặc ghi/làm rác bucket tài nguyên của Admin.
- **Mức độ nghiêm trọng:** `CRITICAL`
- **Phương án cải thiện:** Loại bỏ `image/svg+xml`; kiểm tra extension + magic bytes khi upload trực tiếp và `StatObjectAsync` khi confirm presigned URL; giới hạn `PRODUCTS`/`BRANDS`/`BANNERS` chỉ cho `ADMIN`/`STAFF`; sanitize `storageType` theo enum/whitelist.
- **Thành phần bị ảnh hưởng:** `StorageController`, `MinioStorageService`.

*(Lưu ý thêm ở cấp hạ tầng/DB: việc **không có EF Core Migrations** trong `DatabaseInitializer.cs` và **toàn bộ Integration Tests chỉ chạy InMemory** là 2 rủi ro vận hành mức `CRITICAL` được trình bày chi tiết ở Phase 5, Phase 9 và Mục 8.)*

---

### Mức độ HIGH (11 vấn đề)

| Mã | Tên vấn đề | File & Vị trí | Hiện trạng & Nguyên nhân | Tác động thực tế | Phương án cải thiện | Thành phần ảnh hưởng |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **HIGH-01** | Tin tưởng `ShippingFee` từ client | `OrdersService.cs:218-221`; `OrderDtos.cs:23-24` | Nếu client truyền `ShippingFee >= 0` thì dùng luôn thay vì tính theo `ShippingMethod`. | User chọn `express` nhưng gửi `shippingFee: 0` để miễn phí ship. | Luôn tính `shippingFee` phía server từ `ShippingMethod`/quy tắc vận chuyển; validate hoặc bỏ `ShippingFee` từ client. | `OrdersService`, `OrderDtos` |
| **HIGH-02** | `CreateOrderCoreAsync` không bọc chung 1 Transaction | `OrdersService.cs:250-316` | Lưu `Order` → mở tx riêng ở `StockReservationService` → lưu `OrderItems` & xóa `Cart`. | Lỗi ở bước sau để lại `Order` rỗng không có item nhưng kho đã bị giữ. | Mở 1 transaction ở `OrdersService` và cho `StockReservationService` dùng chung `CurrentTransaction`. | `OrdersService`, `StockReservationService` |
| **HIGH-03** | Cập nhật `OnHandQty` không atomic ngoài `StockReservationService` | `AdminInventoryService.cs:194-250`; `OrdersService.cs:793-818`; `ReturnService.cs:200-224` | Đọc `InventoryEntity` rồi gán trực tiếp `OnHandQty` bằng EF Core. | Lost update hoặc `OnHandQty < ReservedQty` khi chạy song song với checkout/export. | Gom toàn bộ mutation `OnHandQty` về SQL atomic update trong `Techora.Commerce`. | `AdminInventoryService`, `OrdersService`, `ReturnService` |
| **HIGH-04** | Refresh Token Rotation không atomic | `AuthenticationService.cs:405-415` | `IsRefreshTokenActiveAsync` tách rời `RevokeRefreshTokenAsync`. | 2 tab gọi refresh song song gây cấp trùng token hoặc kích hoạt nhầm reuse detection làm văng phiên hợp lệ. | Dùng `_cache.TryAcquireLockAsync` theo `(userId, jti)` khi rotate refresh token. | `AuthenticationService`, `ICacheStore` |
| **HIGH-05** | Đổi Email gửi OTP về email cũ, không xác minh email mới | `UsersService.cs:62-100, 125-148` | `RequestProfileUpdateAsync` gửi OTP tới `user.Email` cũ; `ConfirmProfileUpdateAsync` không check lại unique email/phone. | Có thể đổi sang email sai/của người khác hoặc gây lỗi 500 `DbUpdateException` nếu trùng email. | Gửi OTP xác thực tới email mới; kiểm tra lại unique email/phone khi confirm. | `UsersService` |
| **HIGH-06** | Race condition đếm sai OTP & reset TTL 120s mỗi lần đoán sai | `AuthenticationService.cs:129-144, 229-242, 334-347`; `UsersService.cs:105-123` | Đọc-sửa-ghi `Attempts` không atomic và set lại full `OtpTtlSeconds`; xóa key sau `SaveChangesAsync`. | Có thể kéo dài phiên OTP vô hạn hoặc đua tạo trùng khi nhập đúng OTP song song. | Lưu `ExpiresAt` cố định để giữ nguyên TTL còn lại; khóa lock theo session và xóa OTP trước khi ghi DB. | `AuthenticationService`, `UsersService` |
| **HIGH-07** | Thiếu Rate Limiting trên các endpoint Auth còn lại & Account Enumeration | `AuthenticationController.cs:57-179`; `AuthenticationService.cs:291-297`; `Program.cs:309-312` | Thiếu `[EnableRateLimiting("auth-strict")]` trên `GoogleLogin`, `Register*`, `Forgot*`, `ResetPassword`, `RefreshToken`; `X-Forwarded-For` tin mù quáng mọi client; `ForgotPassword` trả 404 khi không có user. | Dễ bị bypass rate limit bằng header `X-Forwarded-For`, spam email/SMS OTP, dò tài khoản tồn tại. | Gắn `auth-strict` đầy đủ; cấu hình `UseForwardedHeaders` chuẩn thay vì đọc raw `X-Forwarded-For`; trả thông báo chung cho `ForgotPassword`. | `Program.cs`, `AuthenticationController`, `AuthenticationService` |
| **HIGH-08** | Secrets & JWT Key dev nằm trong `appsettings.json` và Compose fallback | `appsettings.json:10,13,16,45-46`; `docker-compose.dotnet.yml:81,85`; `TechoraOptions.cs:17,51-52`; `DatabaseInitializer.cs:58` | Credentials & `Jwt:SecretKey` nằm trong config gốc; `CookieSecure` mặc định `false`; seed pass `Techora@123` cả ở Production nếu bảng trống. | Lộ secret qua repo; nếu quên override env ở Production có thể bị giả mạo Admin JWT hoặc gửi cookie qua HTTP. | Đưa secrets sang `appsettings.Development.json`/UserSecrets; bắt buộc `JWT_SECRET_KEY` ở Production; mặc định `CookieSecure = true`; chỉ seed dev account ở Development. | `Program.cs`, `appsettings.json`, `TechoraOptions.cs`, `DatabaseInitializer.cs` |
| **HIGH-09** | `ReviewService` gắn `IsVerifiedPurchase = true` không kiểm tra `OrderItemId` | `ReviewService.cs:55-97`; `CatalogDtos.cs:240-246` | Nhận `OrderItemId` từ client và mặc định tin là đã mua hàng. | User có thể tự tạo review "Đã mua hàng" giả hoặc trỏ `OrderItemId` của người khác (IDOR). | Kiểm tra `OrderItemId` thuộc `userId`, đúng `ProductId` và đơn ở trạng thái `DELIVERED`/`COMPLETED`. | `ReviewService`, `ReviewsController` |
| **HIGH-10** | Role `ADMIN` bị chặn khỏi Live Chat | `AdminChatController.cs:13`; `ChatHub.cs:94-95`; `ChatService.cs:489-507` | Chỉ check `RoleStaff` (`"STAFF"`), bỏ sót `RoleAdmin` (`"ADMIN"`). | Admin bị `403 Forbidden` khi vào quản lý chat và không nhận được sự kiện SignalR. | Cho phép cả `RoleStaff` và `RoleAdmin` thống nhất với các Admin controller khác. | `AdminChatController`, `ChatHub`, `ChatService` |
| **HIGH-11** | Lộ danh mục/thương hiệu ẩn & Vòng lặp vô hạn cây Category | `BrandsController.cs:20-29`; `CategoriesController.cs:20-29`; `CategoryService.cs:100-106, 138-164`; `ProductService.cs:282-333`; `BrandService.cs:96-133` | Public API nhận `?includeHidden=true` không auth; `CategoryService.UpdateAsync` không check vòng lặp cha-con nhiều cấp (`A -> B -> A`); `UpdateAsync` thiếu check tồn tại `CategoryId`/`BrandId`. | User ẩn danh xem được dữ liệu ẩn; tạo vòng lặp gây infinite loop ở `GetVariantSchemaAsync` / StackOverflow ở `GetTreeAsync`. | Ép `includeHidden = false` ở client controller; kiểm tra ancestor chain chống cycle và kiểm tra FK tồn tại trước khi lưu. | `BrandsController`, `CategoriesController`, `CategoryService`, `ProductService`, `BrandService` |

*(Bổ sung thêm 1 vấn đề concurrency ở Portal: `ChatService.GetOrCreateMyConversationAsync` (`ChatService.cs:53-91`, `PortalConfigurations.cs:82`) thiếu transaction & unique index cho `CustomerId`, có thể tạo 2 conversation song song cho cùng 1 khách hàng — xếp mức **HIGH**.)*

---

### Mức độ MEDIUM (12 vấn đề)

1. **`ShipmentsController.Track` bỏ qua xác minh SĐT khi thiếu `?phone=`** (`ShipmentsController.cs:21-27`, `ShipmentService.cs:36-52`) → cho phép người lạ dò `trackingCode` xem tên người nhận và danh sách sản phẩm.
2. **Tải bảng vào RAM để tính tổng/lọc** ở `PromotionService.GetAdminPromotionsAsync` (L66–82), `AdminInventoryService.GetInventoriesAsync` (L89–97), `PaymentService.GetLedgerSummaryAsync` (L360–369), `AdminUsersService.GetSummaryAsync` (L266–278).
3. **Cartesian Explosion & N+1 Queries:** `OrdersService.GetAdminOrdersAsync` (L493–497) & `ShipmentService.TrackShipmentAsync` (L41–44) `.Include()` nhiều collection không `.AsSplitQuery()`; `CategoryService.GetVariantSchemaAsync` (L95–108), `OrdersService.ReceiveReturnOrderAsync` (L793–796), `ReturnService.InspectReturnAsync` (L200–203) query trong vòng lặp; `ChatService.MarkAsReadAsync` & `NotificationService.MarkAllReadAsync` load toàn bộ row thay vì `ExecuteUpdateAsync`.
4. **`OutboxProcessor` thiếu cơ chế claim nhiều instance** (`OutboxPublisherWorker.cs:55-107`, `OrderingModuleExtensions.cs:22`): đọc `PENDING` không khóa dòng và chỉ lưu DB cuối batch; hiện mới chỉ có `InProcessOutboxEventDispatcher` log ra console.
5. **Thiếu đồng bộ side-effect hủy đơn & validate hoàn trả:** `ShipmentService.UpdateShipmentStatusAsync` (L204–207) hủy giao hàng quên `REFUND_PENDING` và hoàn voucher; `ReturnService.InspectReturnAsync` (L192–228) không chặn `RefundAmount > Order.FinalAmount`, `RestockItems.Quantity <= 0` hoặc `VariantId` không thuộc đơn hàng.
6. **Thiếu Validation DTO / Độ dài chuỗi / Khoảng giá trị:** `AuthValidators.cs` chỉ cover 2 DTO; `RegisterInitiateRequest`, `ResetPasswordRequest`, `ChangePasswordRequest`, `UserAddressRequest`, `LockReason`, `FaqRequest`, `SupportTicketCreateRequest`, giá sản phẩm (`ListPrice`/`SalePrice`), scheme URL ảnh (`http`/`https`), trạng thái ticket/review thiếu ràng buộc khớp DB → dễ gây `DbUpdateException` 500 hoặc dữ liệu rác.
7. **Biến thể ngừng bán (`IsActive = false`) vẫn tính vào giá & tồn kho hiển thị** (`ProductService.cs:124, 468-471, 497`) và `price_desc` sort theo `MinPrice`.
8. **Thiếu Caching (`ICacheStore`) cho dữ liệu Catalog/Portal ít đổi** (`CategoryService`, `BrandService`, `ProductService.GetFeaturedAsync`, `FaqService`) và thiếu cache ngắn cho `OnTokenValidated` (`Program.cs:257-267`) đang query DB mọi request.
9. **Thiếu Index DB & Cascade Delete trên User FK:** thiếu index trên `audit_logs(entity_name, entity_id, created_at)`, `inventory_transactions(variant_id, order_id, created_at)`, `products(status, category_id, brand_id)`, `reviews`, `notifications`, `support_tickets`, `faqs`; `Reviews`, `SupportTickets`, `ChatConversations` đang `Cascade` delete theo `User`.
10. **Truy vấn `Email.ToLower()` làm vô hiệu index thường** (`AuthenticationService`, `UsersService`, `AdminUsersService`) dù dữ liệu ghi đã chuẩn hóa lowercase.
11. **In-memory fallback của `RedisCacheStore` không tự dọn key hết hạn** (`RedisCacheStore.cs:14-15, 44-45`) — nếu Redis mất kết nối lâu sẽ tăng RAM dần.
12. **Thiếu Transaction cho multi-step writes ở Identity** (`UsersService.CreateAddressAsync`/`DeleteAddressAsync`/`SaveSearchHistoryAsync`, `AdminUsersService.CreateInternalUserAsync`) và **chưa có CI/CD workflow** (`.github/workflows`).

---

### Mức độ LOW (6 vấn đề)

1. **`PortalContentAndSupportServices.cs` (467 dòng)** gộp 4 service; **`OrdersService.cs` (958 dòng)** và **`ProductService.cs` (667 dòng)** trộn nhiều trách nhiệm; **`using` dư thừa** ở 11 file module `Portal`.
2. **Nuốt exception chung (`catch { }`)** khi parse JSON ở `ProductService.cs:520` và `CategoryService.cs:188`; `MinioStorageService.cs:196` trả `ex.Message` nội bộ ra client.
3. **Thiếu `[ProducesResponseType]`**, một số route/query không đồng nhất (`AdminOrdersController` dư `[Route("admin/orders")]`, `AdminReturnsController` dùng cả `limit` và `size`), và `JwtBearerEvents.OnForbidden` chưa check `Response.HasStarted`.
4. **Trường stub/dư thừa trong DTO:** `TotalOrders`/`TotalSpent` hardcoded `0` trong `AdminUsersService`; `UserAddressDto.District` luôn rỗng; `CreateOrderRequest.ExpectedTotalAmount` không được dùng; các field alias trùng lặp (`Items`/`Content`, `Reply`/`StoreReply`...).
5. **Lặp helper & phụ thuộc trực tiếp `DateTime.UtcNow`:** lặp `ParseIsoDateTime`/`FormatIsoUtc` giữa `PromotionService` và `VoucherService`; `Program.cs` couple trực tiếp `IsEnvironment("Testing")` thay vì `TechoraApiFactory` tự gỡ `DbContextOptions`.
6. **Cảnh báo bảo mật NuGet (`NU1902`/`NU1903`)** ở `MailKit 4.11.0`, `MimeKit 4.11.0`, `System.Security.Cryptography.Pkcs 8.0.1`, `Microsoft.Bcl.Cryptography 10.0.2`.

---

## 4. Những phần đang hoạt động tốt và nên giữ nguyên

1. **Cấu trúc Modular Monolith & Project DAG:** Phân tách 6 module nghiệp vụ + `Techora.Shared` rõ ràng, không phụ thuộc vòng, dễ hiểu và phù hợp quy mô dự án.
2. **Cơ chế giữ kho nguyên tử của `StockReservationService` + `InventoryResilienceGuard`:** Sắp xếp `VariantId` chống deadlock, dùng atomic SQL `UPDATE` trên MySQL, tách biệt lỗi nghiệp vụ (`AppException`) với lỗi hạ tầng trong circuit breaker.
3. **Checkout Idempotency:** Kết hợp distributed lock Redis + unique index `(user_id, idempotency_key)` rất chắc chắn.
4. **Kiến trúc JWT & Thu hồi phiên:** Validate chặt `alg`, `TokenType`, `Jti` blacklist trên Redis và `TokenVersion` trong DB; OTP sinh bằng `RandomNumberGenerator`.
5. **SSE Backpressure (`PortalSseBroadcaster`):** Dùng bounded `Channel<string>(64)` với `DropOldest` và giới hạn kết nối per-user / global, tránh tràn RAM.
6. **Multi-stage `Dockerfile` & `.AsNoTracking()`:** Dockerfile build gọn nhẹ; đa số truy vấn đọc đều đã gắn `.AsNoTracking()`.

---

## 5. Những phần cần tái cấu trúc

1. **Hợp nhất luồng Transaction & Hủy đơn trong `Techora.Ordering`:**
   - Gộp transaction giữa `OrdersService.CreateOrderCoreAsync` và `StockReservationService.ReserveStockForOrderAsync`.
   - Gom chung logic hủy đơn (chuyển trạng thái + release stock + `REFUND_PENDING` + hoàn `voucher.UsedCount` + outbox `ORDER_CANCELLED`) để `CancelOrderAsync`, `OrderExpirationProcessor`, `PaymentService`, và `ShipmentService` dùng chung một đường an toàn.
2. **Chuyển tính toán báo cáo & tìm kiếm sản phẩm từ RAM xuống SQL:**
   - Tái cấu trúc `AdminReportsService` và `ProductService.GetProductsAsync` / `GetFeaturedAsync` để không kéo toàn bộ bảng vào bộ nhớ.
3. **Tách các file quá lớn (làm dần, không đổi contract):**
   - Tách `PortalContentAndSupportServices.cs` thành các file riêng theo từng service.
   - Tách `OrdersService.cs` (958 dòng) thành `ClientOrdersService` và `AdminOrdersService` (giữ nguyên interface hoặc tách rõ khi cần).
   - Trích logic OTP session/cooldown dùng chung giữa `AuthenticationService` và `UsersService`.

---

## 6. Đánh giá riêng DbContext

*(Lưu ý đối chiếu thực tế: Prompt đề cập `CodeLearnDbContext.cs` ~1.231 dòng với các phần Analytics/Badge/Leaderboard — đây là tên mẫu tham chiếu; trong mã nguồn TECHORA thực tế, DbContext là **`Techora.Api/Data/TechoraDbContext.cs`** chỉ dài **114 dòng**.)*

### Đánh giá hiện trạng `TechoraDbContext.cs` & Tầng dữ liệu
- **Điểm tốt:**
  - `TechoraDbContext` đã rất gọn (114 dòng), triển khai 5 interface module (`IIdentityDbContext`, `ICatalogDbContext`, `ICommerceDbContext`, `IOrderingDbContext`, `IPortalDbContext`).
  - `OnModelCreating` **không bị phình to**: chỉ gọi `ApplyConfigurationsFromAssembly(...)` cho 5 assembly, toàn bộ cấu hình bảng/index/FK đã tách gọn vào 5 file `*Configurations.cs`.
  - **Không chứa** query analytics/leaderboard/badge nặng bên trong DbContext (các query nặng hiện nằm ở `AdminReportsService` và `ProductService`, không nằm trong `TechoraDbContext`).
- **Điểm cần chỉnh sửa trên `TechoraDbContext` & `DatabaseInitializer`:**
  1. `TechoraDbContext.AddOrderNotification(...)` (L67–78): là helper tạo `NotificationEntity`, nên để ở `OrdersService` / `NotificationService` thay vì đặt trên `DbContext`.
  2. `TechoraDbContext.SaveChangesAsync` (L91–113): hiện chỉ cập nhật `CreatedAt`/`UpdatedAt` cho 3 entity Identity (`UserEntity`, `UserAddressEntity`, `AuditLogEntity`), trong khi các entity module khác tự gán thủ công dễ sót. Có thể dùng chung một base interface nhỏ (ví dụ `IAuditableTimestamp`) nếu muốn đồng bộ, nhưng không bắt buộc tạo thêm DbContext mới.
  3. **`DatabaseInitializer.cs` (170 dòng):** Đang dùng `EnsureCreatedAsync` kèm các câu lệnh raw SQL `CREATE TABLE IF NOT EXISTS` (`chat_conversations`, `chat_messages`, `user_search_histories`) và `CREATE UNIQUE INDEX uk_orders_user_idempotency`. Đây là điểm yếu lớn nhất ở tầng dữ liệu: **cần chuyển sang EF Core Migrations** (`MigrateAsync`) để kiểm soát schema an toàn, giữ nguyên toàn bộ bảng/index/constraint hiện có mà không làm mất dữ liệu.

### Kế hoạch chuẩn hóa tầng DbContext & Migration an toàn
1. Chụp schema hiện tại của MySQL production/staging và tạo baseline migration (`InitialCreate`).
2. Bổ sung các index còn thiếu (`audit_logs`, `inventory_transactions`, `products`, `reviews`, `notifications`, `support_tickets`, `faqs`), `Version` cho `PaymentEntity` và `VoucherEntity` (hoặc atomic SQL cho voucher), và điều chỉnh `DeleteBehavior` trên User FKs sang `Restrict`/`SetNull` qua migration mới.
3. Thay `EnsureCreatedAsync` + raw SQL DDL trong `DatabaseInitializer.cs` bằng `MigrateAsync` (hoặc chạy migration trong bước deploy CI/CD).

---

## 7. Kế hoạch cải thiện theo thứ tự ưu tiên

### Đợt 1 — Vá ngay rủi ro Bảo mật & Toàn vẹn dữ liệu (CRITICAL)
1. Khóa/gate các endpoint `simulate-callback`, `simulate-success`, `simulate-failure` theo môi trường/feature flag; bổ sung xác thực chữ ký cho callback thật.
2. Vá `StorageController` & `MinioStorageService`: bỏ `image/svg+xml`, check magic bytes + extension + `StatObjectAsync`, phân quyền bucket theo role `ADMIN`/`STAFF`.
3. Sửa race condition Voucher (`UsedCount` bằng atomic SQL update), Payment (`Version` concurrency token + state guard), và gộp transaction giữa `OrdersService` (`CreateOrder` / `CancelOrder` / `OrderExpirationProcessor`) với `StockReservationService`.
4. Sửa `Program.cs` RateLimiter (bỏ đọc raw `X-Forwarded-For`, cấu hình `ForwardedHeaders`), bỏ secrets hardcoded khỏi `appsettings.json` và ép `JWT_SECRET_KEY` ở Production.

### Đợt 2 — Sửa các lỗ hổng High về Auth, Nghiệp vụ & Hiệu năng lõi
5. Đẩy query của `ProductService.GetProductsAsync` và `AdminReportsService` từ RAM xuống SQL (kèm lọc `v.IsActive`).
6. Sửa `UsersService` (gửi OTP xác thực tới email mới), `AuthenticationService` (lock atomic khi refresh token, giữ nguyên TTL khi đếm sai OTP, thêm `auth-strict` rate limit cho các route còn lại).
7. Sửa `ReviewService` (xác thực `OrderItemId` thuộc user & đã giao hàng), `AdminChatController`/`ChatHub`/`ChatService` (mở quyền cho `ADMIN`), `BrandsController`/`CategoriesController` (chặn `includeHidden` ở public), `CategoryService` (chống cycle cha-con), `OrdersService` (tính `ShippingFee` phía server).

### Đợt 3 — Tối ưu Database, Migration, Caching & Code Quality (MEDIUM/LOW)
8. Khởi tạo EF Core Migrations chuẩn, thêm các index còn thiếu, sửa `DeleteBehavior` và gom atomic update cho `OnHandQty`.
9. Sửa các query tải RAM còn lại (`PromotionService`, `AdminInventoryService`, `PaymentService`, `AdminUsersService`), thêm `.AsSplitQuery()` / batch query, và gắn `ICacheStore` cho danh mục/brand/FAQ/featured products.
10. Bổ sung validation DTO còn thiếu, fix `ShipmentsController.Track` yêu cầu `phone`, cập nhật các NuGet package có lỗ hổng (`MailKit`, `MimeKit`, `System.Security.Cryptography.Pkcs`, `Microsoft.Bcl.Cryptography`).

### Đợt 4 — Nâng cấp Kiểm thử & CI/CD
11. Thiết lập MySQL Integration Tests (Testcontainers `mysql:8.0`) test `StockReservationService`, Voucher concurrency, Order state conflict và Migration.
12. Bổ sung test cho Auth OTP/Reset/Google, Payment callback/cancel, IDOR matrix và `CanTransitionShipment`; thiết lập GitHub Actions CI.

---

## 8. Những rủi ro có thể xảy ra khi triển khai

- **Chuyển từ `EnsureCreatedAsync` sang EF Core Migrations:** Nếu áp dụng `MigrateAsync` trực tiếp lên DB đã tồn tại mà chưa mark `InitialCreate` vào bảng `__EFMigrationsHistory`, EF sẽ báo lỗi bảng đã tồn tại. Cần baseline/mark history cẩn thận theo môi trường.
- **Thay đổi `PaymentController` (`simulate-*`) & `BrandsController`/`CategoriesController` (`includeHidden`):** Có thể làm fail một số test tích hợp cũ hoặc luồng test của Frontend nếu Frontend đang gọi thẳng các endpoint/tham số này ở dev — cần kiểm tra lại `TECHORA_FE` và test suite trước khi khóa.
- **Đổi `DeleteBehavior.Cascade` sang `Restrict`:** Nếu hệ thống có luồng xóa cứng User, sẽ cần xử lý anonymize/soft-delete thay vì xóa vật lý.
- **Tăng tải SQL hoặc thay đổi hành vi phân trang ở `ProductService`:** Khi chuyển search/sort từ C# sang SQL MySQL, cần test kỹ bộ dấu tiếng Việt (`utf8mb4_unicode_ci`) để không làm giảm chất lượng tìm kiếm hiện tại.

---

## 9. Các kiểm thử cần thực hiện sau khi sửa

1. **Test đồng thời (Concurrency Tests trên MySQL thật):**
   - 10–20 request checkout cùng lúc cho sản phẩm tồn kho = 1 và voucher `UsageLimit = 1`.
   - Đua giữa `CancelOrder` / `OrderExpirationWorker` và `PaymentService.MarkPaymentSuccessAsync`.
   - Đua giữa 2 request `RefreshToken` dùng cùng 1 refresh token và 5+ request đoán sai OTP.
2. **Test Bảo mật & Phân quyền:**
   - Gọi `simulate-callback` / `simulate-success` ở cấu hình Production → phải bị từ chối (`403`/`404`).
   - Upload file `.svg` hoặc file `.exe` đổi đuôi `.png`, hoặc customer upload vào bucket `PRODUCTS` → phải bị chặn `400`/`403`.
   - Kiểm tra IDOR chéo customer trên Orders, Payments, Returns, Cart, Addresses, Notifications, Support Tickets, Reviews (`OrderItemId`), Shipments (`track` thiếu `phone`).
   - Kiểm tra `ADMIN` truy cập LiveChat (`AdminChatController`, `ChatHub`).
3. **Test Hiệu năng & Hồi quy:**
   - Chạy lại toàn bộ 41 tests hiện có + bộ test mới cho Auth OTP/Google/Reset, `CanTransitionShipment`, và `AdminReportsService` (so sánh số liệu trước/sau khi chuyển aggregation sang SQL).

---

## 10. Kết luận & Phạm vi chưa thể kiểm tra

### Kết luận chất lượng Backend hiện tại
Kiến trúc nền tảng của TECHORA Backend ở mức **khá tốt và thực dụng**: phân module rõ ràng, có cơ chế xử lý giữ kho chống deadlock/circuit breaker, idempotency checkout và cơ chế thu hồi JWT bài bản. Tuy nhiên, hệ thống hiện **chưa sẵn sàng đưa lên Production** nếu chưa xử lý nhóm lỗi `CRITICAL` và `HIGH`, nổi bật là: (1) endpoint giả lập thanh toán đang mở công khai, (2) lỗ hổng upload SVG/bucket ở MinIO, (3) race condition ở voucher và hủy đơn vs thanh toán, (4) các query tải toàn bộ bảng vào RAM ở `ProductService` / `AdminReportsService`, và (5) thiếu EF Core Migrations + thiếu test chạy trên MySQL thật.

### Phạm vi chưa thể kiểm tra & Lý do
- **Hành vi thực thi SQL trên MySQL thật trong bộ test:** Do máy hiện tại chỉ chạy bộ test cấu hình `EF Core InMemoryDatabase` (`Techora.Tests`), các câu lệnh SQL thuần (`ExecuteSqlInterpolatedAsync` trong `StockReservationService.cs`) và hành vi khóa dòng/unique constraint trên MySQL 8.0 chưa được chạy kiểm chứng qua test tự động.
- **Tích hợp Runtime bên thứ ba (SMTP thật, eSMS thật, Google OAuth token thật, MinIO presigned upload từ trình duyệt):** Mới chỉ rà soát ở mức mã nguồn cấu hình và logic service, chưa kiểm thử end-to-end với dịch vụ bên ngoài.
- **Tương thích Frontend (`TECHORA_FE`):** Chưa rà soát phía Frontend xem UI có đang phụ thuộc vào các endpoint `simulate-*` hay các field DTO trùng lặp/stubbed hay không trước khi đề xuất cắt bỏ.
