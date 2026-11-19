using Auction.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using AuctionEntity = Auction.Infrastructure.Entities.Auction;

namespace Auction.Infrastructure.Persistence;

public sealed class AuctionDbContext(DbContextOptions<AuctionDbContext> options)
    : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<AuctionEntity> Auctions => Set<AuctionEntity>();
    public DbSet<Bid> Bids => Set<Bid>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(user => user.Id);
            entity.Property(user => user.FullName).HasMaxLength(200).IsRequired();
            entity.Property(user => user.Email).HasMaxLength(320).IsRequired();
            entity.Property(user => user.PasswordHash).IsRequired();
            entity.Property(user => user.Role).HasMaxLength(50).IsRequired();
            entity.Property(user => user.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasIndex(user => user.Email).IsUnique();
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("Products", table =>
                table.HasCheckConstraint(
                    "CK_Products_StartingPrice_Positive",
                    "\"StartingPrice\" > 0"));
            entity.HasKey(product => product.Id);
            entity.Property(product => product.Name).HasMaxLength(200).IsRequired();
            entity.Property(product => product.Description);
            entity.Property(product => product.ImageUrl).HasMaxLength(2048);
            entity.Property(product => product.StartingPrice).HasPrecision(18, 2);
            entity.HasIndex(product => product.SellerId);
            entity.HasOne(product => product.Seller)
                .WithMany(user => user.Products)
                .HasForeignKey(product => product.SellerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AuctionEntity>(entity =>
        {
            entity.ToTable("Auctions", table =>
            {
                table.HasCheckConstraint(
                    "CK_Auctions_CurrentPrice_NonNegative",
                    "\"CurrentPrice\" >= 0");
                table.HasCheckConstraint(
                    "CK_Auctions_TimeRange",
                    "\"StartTime\" < \"EndTime\"");
            });
            entity.HasKey(auction => auction.Id);
            entity.Property(auction => auction.StartTime).IsRequired();
            entity.Property(auction => auction.EndTime).IsRequired();
            entity.Property(auction => auction.CurrentPrice).HasPrecision(18, 2);
            entity.Property(auction => auction.Status)
                .HasMaxLength(40)
                .HasDefaultValue("Scheduled")
                .IsRequired();
            entity.HasIndex(auction => auction.ProductId);
            entity.HasIndex(auction => auction.WinnerId);
            entity.HasOne(auction => auction.Product)
                .WithMany(product => product.Auctions)
                .HasForeignKey(auction => auction.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(auction => auction.Winner)
                .WithMany(user => user.WonAuctions)
                .HasForeignKey(auction => auction.WinnerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Bid>(entity =>
        {
            entity.ToTable("Bids", table =>
                table.HasCheckConstraint(
                    "CK_Bids_Amount_Positive",
                    "\"Amount\" > 0"));
            entity.HasKey(bid => bid.Id);
            entity.Property(bid => bid.Amount).HasPrecision(18, 2);
            entity.Property(bid => bid.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(bid => bid.Status)
                .HasMaxLength(40)
                .HasDefaultValue("Pending")
                .IsRequired();
            entity.HasIndex(bid => new { bid.AuctionId, bid.CreatedAt });
            entity.HasIndex(bid => bid.BidderId);
            entity.HasOne(bid => bid.Auction)
                .WithMany(auction => auction.Bids)
                .HasForeignKey(bid => bid.AuctionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(bid => bid.Bidder)
                .WithMany(user => user.Bids)
                .HasForeignKey(bid => bid.BidderId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("AuditLogs");
            entity.HasKey(log => log.Id);
            entity.Property(log => log.Action).HasMaxLength(100).IsRequired();
            entity.Property(log => log.Details);
            entity.Property(log => log.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasIndex(log => new { log.AuctionId, log.CreatedAt });
            entity.HasIndex(log => log.UserId);
            entity.HasIndex(log => log.EventId).IsUnique();
            entity.HasOne(log => log.Auction)
                .WithMany(auction => auction.AuditLogs)
                .HasForeignKey(log => log.AuctionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(log => log.User)
                .WithMany(user => user.AuditLogs)
                .HasForeignKey(log => log.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.ToTable("OutboxMessages");
            entity.HasKey(message => message.Id);
            entity.Property(message => message.EventType).HasMaxLength(200).IsRequired();
            entity.Property(message => message.Payload).HasColumnType("jsonb").IsRequired();
            entity.Property(message => message.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasIndex(message => message.ProcessedAt);
        });
    }
}
