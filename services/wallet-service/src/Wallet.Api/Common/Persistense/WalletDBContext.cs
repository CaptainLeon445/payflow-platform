using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using Wallet.Api.Common.Model.Entities;

namespace Wallet.Api.Common.Persistence;
public class WalletDbContext(DbContextOptions<WalletDbContext> options) : DbContext(options)
{
public DbSet<WalletEntity> Wallet {get; set;}
protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WalletEntity>(entity =>
        {
         entity.ToTable("wallets", t=>t.HasCheckConstraint("CK_wallets_balance_non_negative", "\"Balance\" >= 0"));
         entity.HasKey(w=>w.Id);
         entity.Property(w=>w.OwnerId).HasMaxLength(100).IsRequired();   
         entity.Property(w=>w.Currency).HasConversion<string>().HasMaxLength(3).IsRequired();   
         entity.HasIndex(w=>new {w.OwnerId, w.Currency}).IsUnique();   
         entity.Property(w=>w.Version).IsRowVersion(); 
         entity.Property(w => w.CreatedAt)
            .HasDefaultValueSql("now()")
            .ValueGeneratedOnAdd()
            .IsRequired();

        entity.Property(w => w.ModifiedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();  
        });
    }

      public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplyAuditTimestamps();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        ApplyAuditTimestamps();
        return base.SaveChanges();
    }

    private void ApplyAuditTimestamps()
    {
        var now = DateTime.UtcNow;

        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.ModifiedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                // Protect CreatedAt from being overwritten on updates
                entry.Property(e => e.CreatedAt).IsModified = false;
                entry.Entity.ModifiedAt = now;
            }
        }
    }

}