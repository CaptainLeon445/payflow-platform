
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using Wallet.Api.Common.Model.Entities;
using Wallet.Api.Common.Model.Enums;
using Wallet.Api.Common.Exceptions;


namespace Wallet.Api.Common.Persistence;
public class WalletDbContext(DbContextOptions<WalletDbContext> options) : DbContext(options)
{
public DbSet<WalletEntity> Wallet {get; set;}
public DbSet<JournalEntriesEntity> JournalEntry {get; set;}
public DbSet<LedgerLinesEntity> LedgerLines {get; set;}


public static readonly Guid SystemFundingAccountIdInNGN=
    Guid.Parse("11111111-1111-1111-1111-111111111111");

public static readonly Guid SystemFundingAccountIdInUSD=
    Guid.Parse("22222222-2222-2222-2222-222222222222");

protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WalletEntity>(entity =>
        {
         entity.ToTable("wallets", t=>t.HasCheckConstraint("CK_wallets_balance_non_negative", "\"AccountType\" = 'System' OR \"Balance\" >= 0"));
         entity.HasKey(w=>w.Id);
         entity.Property(w=>w.OwnerId).HasMaxLength(100); // null for system accounts 
         entity.Property(w=>w.Currency).HasConversion<string>().HasMaxLength(3).IsRequired();
         entity.Property(w=>w.Holds).HasColumnType("bigint").IsRequired();   
         entity.Property(w=>w.AccountType).HasConversion<string>().IsRequired();  
         entity.Property(w=>w.SystemName).HasConversion<string>();   

         entity.HasIndex(w=>new {w.OwnerId, w.Currency}).IsUnique();   
         entity.Property(w=>w.Version).IsRowVersion(); 
         entity.Property(w => w.CreatedAt)
            .HasDefaultValueSql("now()")
            .ValueGeneratedOnAdd()
            .IsRequired();

        entity.Property(w => w.ModifiedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();  
    

        entity.HasData(
            new WalletEntity
            {
                Id=SystemFundingAccountIdInNGN,
                OwnerId = null,
                AccountType = WalletAccountType.System,
                SystemName = nameof(SystemWalletAccountName.Funding),
                Currency= CurrencyISOCode.NGN,
                // Balance =900000000,
                Balance =0,
                CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                ModifiedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            },
            new WalletEntity
            {
                Id=SystemFundingAccountIdInUSD,
                OwnerId = null,
                AccountType = WalletAccountType.System,
                SystemName = nameof(SystemWalletAccountName.Funding),
                Currency= CurrencyISOCode.USD,
                // Balance =900000000,
                Balance =0,
                CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                ModifiedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            }
        );

        });

        modelBuilder.Entity<JournalEntriesEntity>(entity =>
        {
         entity.ToTable("JournalEntries");
         entity.HasKey(w=>w.Id);
         entity.Property(w=>w.Reference).HasMaxLength(100).IsRequired();
         entity.HasIndex(j => j.Reference).IsUnique();  

         entity.Property(w=>w.Type).HasConversion<string>().IsRequired();   
        
         entity.Property(w => w.CreatedAt)
            .HasDefaultValueSql("now()")
            .ValueGeneratedOnAdd()
            .IsRequired();

        entity.Property(w => w.ModifiedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();  
        });

        modelBuilder.Entity<LedgerLinesEntity>(entity =>
        {
         entity.ToTable("LedgerLines",t=>t.HasCheckConstraint("CK_ledger_amount_non_negative", "\"Amount\" > 0"));
         entity.HasKey(w=>w.Id);
         entity.Property(w=>w.WalletAccountId).IsRequired();
         entity.Property(w=>w.JournalEntryId).IsRequired();   
         entity.Property(w=>w.EntryDirection).HasConversion<string>().IsRequired();
         entity.Property(w=>w.Amount)
              .HasColumnType("bigint").IsRequired();   

        
         entity.Property(w => w.CreatedAt)
            .HasDefaultValueSql("now()")
            .ValueGeneratedOnAdd()
            .IsRequired();

        entity.Property(w => w.ModifiedAt)
            .HasDefaultValueSql("now()")
            .IsRequired();  


    entity.HasOne<JournalEntriesEntity>()
        .WithMany()
        .HasForeignKey(l => l.JournalEntryId)
        .OnDelete(DeleteBehavior.Restrict);

    entity.HasOne<WalletEntity>() 
        .WithMany()
        .HasForeignKey(l => l.WalletAccountId)
        .OnDelete(DeleteBehavior.Restrict);

    entity.HasIndex(l => new { l.WalletAccountId, l.CreatedAt });

    entity.HasIndex(l => new { l.WalletAccountId, l.CreatedAt });

        });

        
    }

      public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        EnforceJournalZeroSumInvariant();
        ApplyAuditTimestamps();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        EnforceJournalZeroSumInvariant();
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

private void EnforceJournalZeroSumInvariant()
{
    var addedJournals = ChangeTracker.Entries<JournalEntriesEntity>()
        .Where(e => e.State == EntityState.Added)
        .Select(e => e.Entity)
        .ToList();

    var addedLinesByJournalId = ChangeTracker.Entries<LedgerLinesEntity>()
        .Where(e => e.State == EntityState.Added)
        .Select(e => e.Entity)
        .GroupBy(l => l.JournalEntryId)
        .ToDictionary(g => g.Key, g => g.ToList());

    foreach (var journal in addedJournals)
    {
        if (!addedLinesByJournalId.TryGetValue(journal.Id, out List<LedgerLinesEntity>? lines) || lines.Count < 2)
        {
            throw new UnbalancedJournalLedgerLinesEntryException();
        }

        long totalDebits = 0;
        long totalCredits = 0;

        checked
        {
            foreach (var line in lines)
            {
                if (line.Amount <= 0)
                    throw new UnbalancedJournalLedgerLinesEntryException();

                if (line.EntryDirection == JournalEntryDirection.Debit)
                    totalDebits += line.Amount;
                else if (line.EntryDirection == JournalEntryDirection.Credit)
                    totalCredits += line.Amount;
                else
                    throw new UnbalancedJournalLedgerLinesEntryException();
            }
        }

        if (totalDebits != totalCredits)
        {
            throw new UnbalancedJournalLedgerLinesEntryException();
        }
    }

    var journalIdsOfAddedJournals = addedJournals.Select(j => j.Id).ToHashSet();
    foreach (var kvp in addedLinesByJournalId)
    {
        if (!journalIdsOfAddedJournals.Contains(kvp.Key))
        {
            throw new UnbalancedJournalLedgerLinesEntryException();
        }
    }
}

}