using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Techora.Ordering.Entities;

namespace Techora.Ordering.Configurations;

public sealed class OrderConfiguration : IEntityTypeConfiguration<OrderEntity>
{
    public void Configure(EntityTypeBuilder<OrderEntity> e)
    {
        e.ToTable("orders");
        e.HasKey(x => x.OrderId);
        e.Property(x => x.OrderId).HasColumnName("order_id").ValueGeneratedOnAdd();
        e.Property(x => x.UserId).HasColumnName("user_id");
        e.Property(x => x.VoucherId).HasColumnName("voucher_id");
        e.Property(x => x.OrderCode).HasColumnName("order_code").HasMaxLength(64).IsRequired();
        e.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128);
        e.Property(x => x.TotalAmount).HasColumnName("total_amount").HasPrecision(18, 2);
        e.Property(x => x.DiscountAmount).HasColumnName("discount_amount").HasPrecision(18, 2);
        e.Property(x => x.ShippingFee).HasColumnName("shipping_fee").HasPrecision(18, 2);
        e.Property(x => x.FinalAmount).HasColumnName("final_amount").HasPrecision(18, 2);
        e.Property(x => x.Status).HasColumnName("status").HasMaxLength(40).IsRequired();
        e.Property(x => x.PaymentMethod).HasColumnName("payment_method").HasMaxLength(32).IsRequired();
        e.Property(x => x.PaymentStatus).HasColumnName("payment_status").HasMaxLength(32).IsRequired();
        e.Property(x => x.ShippingAddress).HasColumnName("shipping_address").IsRequired();
        e.Property(x => x.RecipientName).HasColumnName("recipient_name").HasMaxLength(150).IsRequired();
        e.Property(x => x.RecipientPhone).HasColumnName("recipient_phone").HasMaxLength(30).IsRequired();
        e.Property(x => x.Note).HasColumnName("note");
        e.Property(x => x.CancelReason).HasColumnName("cancel_reason");
        e.Property(x => x.RefundBankName).HasColumnName("refund_bank_name").HasMaxLength(100);
        e.Property(x => x.RefundAccountNumber).HasColumnName("refund_account_number").HasMaxLength(64);
        e.Property(x => x.RefundAccountHolder).HasColumnName("refund_account_holder").HasMaxLength(120);
        e.Property(x => x.RefundTransactionRef).HasColumnName("refund_transaction_ref").HasMaxLength(100);
        e.Property(x => x.RefundedAt).HasColumnName("refunded_at");
        e.Property(x => x.CompletedAt).HasColumnName("completed_at");
        e.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        e.HasIndex(x => x.OrderCode).IsUnique().HasDatabaseName("idx_orders_order_code");
        e.HasIndex(x => new { x.UserId, x.CreatedAt }).HasDatabaseName("idx_orders_user_created");
        e.HasIndex(x => new { x.UserId, x.IdempotencyKey }).IsUnique().HasDatabaseName("uk_orders_user_idempotency");
        e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne(x => x.Voucher).WithMany().HasForeignKey(x => x.VoucherId).OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItemEntity>
{
    public void Configure(EntityTypeBuilder<OrderItemEntity> e)
    {
        e.ToTable("order_items");
        e.HasKey(x => x.OrderItemId);
        e.Property(x => x.OrderItemId).HasColumnName("order_item_id").ValueGeneratedOnAdd();
        e.Property(x => x.OrderId).HasColumnName("order_id");
        e.Property(x => x.VariantId).HasColumnName("variant_id");
        e.Property(x => x.SkuSnapshot).HasColumnName("sku_snapshot").HasMaxLength(100).IsRequired();
        e.Property(x => x.ProductNameSnapshot).HasColumnName("product_name_snapshot").HasMaxLength(255).IsRequired();
        e.Property(x => x.ColorSnapshot).HasColumnName("color_snapshot").HasMaxLength(80);
        e.Property(x => x.RomSnapshot).HasColumnName("rom_snapshot").HasMaxLength(40);
        e.Property(x => x.ImageUrl).HasColumnName("image_url").HasMaxLength(500);
        e.Property(x => x.Price).HasColumnName("price").HasPrecision(18, 2);
        e.Property(x => x.Quantity).HasColumnName("quantity");
        e.Property(x => x.TotalPrice).HasColumnName("total_price").HasPrecision(18, 2);
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.HasOne(x => x.Order).WithMany(o => o.Items).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(x => x.Variant).WithMany().HasForeignKey(x => x.VariantId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class OrderStatusHistoryConfiguration : IEntityTypeConfiguration<OrderStatusHistoryEntity>
{
    public void Configure(EntityTypeBuilder<OrderStatusHistoryEntity> e)
    {
        e.ToTable("order_status_history");
        e.HasKey(x => x.HistoryId);
        e.Property(x => x.HistoryId).HasColumnName("history_id").ValueGeneratedOnAdd();
        e.Property(x => x.OrderId).HasColumnName("order_id");
        e.Property(x => x.ChangedByUserId).HasColumnName("changed_by_user_id");
        e.Property(x => x.PreviousStatus).HasColumnName("previous_status").HasMaxLength(40);
        e.Property(x => x.NewStatus).HasColumnName("new_status").HasMaxLength(40).IsRequired();
        e.Property(x => x.Note).HasColumnName("note").HasMaxLength(500);
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.HasOne(x => x.Order).WithMany(o => o.StatusHistory).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(x => x.ChangedBy).WithMany().HasForeignKey(x => x.ChangedByUserId).OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class PaymentConfiguration : IEntityTypeConfiguration<PaymentEntity>
{
    public void Configure(EntityTypeBuilder<PaymentEntity> e)
    {
        e.ToTable("payments");
        e.HasKey(x => x.PaymentId);
        e.Property(x => x.PaymentId).HasColumnName("payment_id").ValueGeneratedOnAdd();
        e.Property(x => x.OrderId).HasColumnName("order_id");
        e.Property(x => x.PaymentMethod).HasColumnName("payment_method").HasMaxLength(32).IsRequired();
        e.Property(x => x.PaymentProvider).HasColumnName("payment_provider").HasMaxLength(64);
        e.Property(x => x.Amount).HasColumnName("amount").HasPrecision(18, 2);
        e.Property(x => x.TransactionRef).HasColumnName("transaction_ref").HasMaxLength(100).IsRequired();
        e.Property(x => x.Status).HasColumnName("status").HasMaxLength(32).IsRequired();
        e.Property(x => x.PaidAt).HasColumnName("paid_at");
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        e.HasIndex(x => x.TransactionRef).IsUnique().HasDatabaseName("uk_payments_transaction_ref");
        e.HasOne(x => x.Order).WithMany(o => o.Payments).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ShipmentConfiguration : IEntityTypeConfiguration<ShipmentEntity>
{
    public void Configure(EntityTypeBuilder<ShipmentEntity> e)
    {
        e.ToTable("shipments");
        e.HasKey(x => x.ShipmentId);
        e.Property(x => x.ShipmentId).HasColumnName("shipment_id").ValueGeneratedOnAdd();
        e.Property(x => x.OrderId).HasColumnName("order_id");
        e.Property(x => x.UpdatedByUserId).HasColumnName("updated_by_user_id");
        e.Property(x => x.TrackingNumber).HasColumnName("tracking_number").HasMaxLength(100).IsRequired();
        e.Property(x => x.CarrierName).HasColumnName("carrier_name").HasMaxLength(80).IsRequired();
        e.Property(x => x.ShippingStatus).HasColumnName("shipping_status").HasMaxLength(32).IsRequired();
        e.Property(x => x.EstimatedDelivery).HasColumnName("estimated_delivery");
        e.Property(x => x.ShippedAt).HasColumnName("shipped_at");
        e.Property(x => x.DeliveredAt).HasColumnName("delivered_at");
        e.Property(x => x.FailReason).HasColumnName("fail_reason").HasMaxLength(500);
        e.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(500);
        e.Property(x => x.RecipientName).HasColumnName("recipient_name").HasMaxLength(150);
        e.Property(x => x.RecipientPhone).HasColumnName("recipient_phone").HasMaxLength(30);
        e.Property(x => x.ShippingAddress).HasColumnName("shipping_address");
        e.Property(x => x.CodAmount).HasColumnName("cod_amount").HasPrecision(18, 2);
        e.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        e.HasIndex(x => x.TrackingNumber).IsUnique();
        e.HasOne(x => x.Order).WithMany(o => o.Shipments).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(x => x.UpdatedBy).WithMany().HasForeignKey(x => x.UpdatedByUserId).OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class ReturnRequestConfiguration : IEntityTypeConfiguration<ReturnRequestEntity>
{
    public void Configure(EntityTypeBuilder<ReturnRequestEntity> e)
    {
        e.ToTable("return_requests");
        e.HasKey(x => x.ReturnId);
        e.Property(x => x.ReturnId).HasColumnName("return_id").ValueGeneratedOnAdd();
        e.Property(x => x.OrderId).HasColumnName("order_id");
        e.Property(x => x.RequestedByUserId).HasColumnName("requested_by_user_id");
        e.Property(x => x.InspectedByUserId).HasColumnName("inspected_by_user_id");
        e.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500).IsRequired();
        e.Property(x => x.Status).HasColumnName("status").HasMaxLength(32).IsRequired();
        e.Property(x => x.RefundAmount).HasColumnName("refund_amount").HasPrecision(18, 2);
        e.Property(x => x.EvidenceImagesJson).HasColumnName("evidence_images");
        e.Property(x => x.BankName).HasColumnName("bank_name").HasMaxLength(100);
        e.Property(x => x.BankAccountNumber).HasColumnName("bank_account_number").HasMaxLength(64);
        e.Property(x => x.BankAccountHolder).HasColumnName("bank_account_holder").HasMaxLength(120);
        e.Property(x => x.InspectionResult).HasColumnName("inspection_result").HasMaxLength(500);
        e.Property(x => x.RejectReason).HasColumnName("reject_reason").HasMaxLength(500);
        e.Property(x => x.RequestedItemsJson).HasColumnName("requested_items");
        e.Property(x => x.RestockedItemsJson).HasColumnName("restocked_items");
        e.Property(x => x.AdminNote).HasColumnName("admin_note").HasMaxLength(500);
        e.Property(x => x.InspectedAt).HasColumnName("inspected_at");
        e.Property(x => x.ApprovedAt).HasColumnName("approved_at");
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        e.HasOne(x => x.Order).WithMany(o => o.ReturnRequests).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(x => x.RequestedBy).WithMany().HasForeignKey(x => x.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne(x => x.InspectedBy).WithMany().HasForeignKey(x => x.InspectedByUserId).OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class OutboxEventConfiguration : IEntityTypeConfiguration<OutboxEventEntity>
{
    public void Configure(EntityTypeBuilder<OutboxEventEntity> e)
    {
        e.ToTable("outbox_events");
        e.HasKey(x => x.Id);
        e.Property(x => x.Id).HasColumnName("id").ValueGeneratedOnAdd();
        e.Property(x => x.AggregateType).HasColumnName("aggregate_type").HasMaxLength(100).IsRequired();
        e.Property(x => x.AggregateId).HasColumnName("aggregate_id").HasMaxLength(100).IsRequired();
        e.Property(x => x.EventType).HasColumnName("event_type").HasMaxLength(100).IsRequired();
        e.Property(x => x.Topic).HasColumnName("topic").HasMaxLength(150).IsRequired();
        e.Property(x => x.Payload).HasColumnName("payload").IsRequired();
        e.Property(x => x.Status).HasColumnName("status").HasMaxLength(32).IsRequired();
        e.Property(x => x.RetryCount).HasColumnName("retry_count").HasDefaultValue(0);
        e.Property(x => x.LastError).HasColumnName("last_error").HasMaxLength(500);
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.Property(x => x.ClaimedAt).HasColumnName("claimed_at");
        e.Property(x => x.ProcessedAt).HasColumnName("processed_at");
        e.HasIndex(x => new { x.Status, x.CreatedAt }).HasDatabaseName("idx_outbox_status_created");
    }
}
