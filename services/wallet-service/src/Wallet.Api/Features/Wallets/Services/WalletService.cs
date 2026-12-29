using Microsoft.EntityFrameworkCore;
using Wallet.Api.Features.Wallets.Interfaces;
using Wallet.Api.Common.Model.Dtos;
using Wallet.Api.Common.Persistence;
using Wallet.Api.Common.Exceptions;
using Wallet.Api.Common.Model.Entities;
using Wallet.Api.Common.Model.Enums;


namespace Wallet.Api.Features.Wallets.Services;

public class WalletService: IWalletService
{
    private readonly WalletDbContext _walletDbContext;
    private readonly ILogger _logger;

    public WalletService(WalletDbContext walletDbContext, ILogger<WalletService> logger)
    {
        _walletDbContext= walletDbContext;
        _logger=logger;
    }
    public async Task<WalletDto> CreateWalletAsync(CreateWalletRequest request, CancellationToken ct)
    {
        var normalizedOwnerId= request.OwnerId.Trim();
        var exists= await _walletDbContext.Wallet.AnyAsync(e=>e.OwnerId==normalizedOwnerId && e.Currency == request.Currency);

        if(exists) throw new DuplicateWalletException();

        var wallet=new WalletEntity
        {
            OwnerId= normalizedOwnerId,
            Currency= request.Currency,
            Balance= 0
        };

        _walletDbContext.Wallet.Add(wallet);
        await _walletDbContext.SaveChangesAsync(ct);


        _logger.LogInformation(
            "Created {Currency} wallet {WalletId} for user {OwnerId}",
            wallet.Currency, wallet.Id, wallet.OwnerId);

        return MapToDto(wallet);
        
    }  

      public async Task<WalletDto> GetWalletAsync(Guid Id, CancellationToken ct)
    {

        var wallet = await _walletDbContext.Wallet
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.Id == Id, ct)
            ?? throw new WalletNotFoundException();
        return MapToDto(wallet);

    }  

    public async Task<WalletDto> DepositToWalletAsync(Guid WalletId,DepositRequest request, CancellationToken ct)
    {
        var (Reference, Amount)= request;
        if(Amount<=0) throw new InvalidAmountException();
        var trxReference = string.IsNullOrWhiteSpace(Reference)?$"DEP-{Guid.NewGuid():N}":Reference;
 
        var existingEntry = await _walletDbContext.JournalEntry
            .AsNoTracking()
            .FirstOrDefaultAsync(j => j.Reference == trxReference, ct);

        if(existingEntry is not null)
        {
            var wallet= await _walletDbContext.Wallet.
                       FirstOrDefaultAsync(w => w.Id == WalletId && w.AccountType==WalletAccountType.UserWallet, ct)
            ??throw new WalletNotFoundException();

            // Only an exact repeat of the original deposit is a safe retry
            var isSameDeposit = existingEntry.Type == JournalEntryType.Deposit
                && await _walletDbContext.LedgerLines.AnyAsync(l =>
                    l.JournalEntryId == existingEntry.Id
                    && l.WalletAccountId == WalletId
                    && l.EntryDirection == JournalEntryDirection.Credit
                    && l.Amount == Amount, ct);
            if(!isSameDeposit) throw new DuplicateReferenceException();

            return MapToDto(wallet);
        }

        await using var dbTransaction = await _walletDbContext.Database.BeginTransactionAsync(ct);
      
            var userWallet= await _walletDbContext.Wallet.FirstOrDefaultAsync(w => w.Id == WalletId && w.AccountType==WalletAccountType.UserWallet, ct)
            ??throw new WalletNotFoundException();
            Guid fundingWalletId=userWallet.Currency==CurrencyISOCode.USD
            ? WalletDbContext.SystemFundingAccountIdInUSD
            :WalletDbContext.SystemFundingAccountIdInNGN;
            var fundingWallet= await _walletDbContext.Wallet.FirstOrDefaultAsync(w => w.Id == fundingWalletId, ct)
            ??throw new WalletNotFoundException();

            fundingWallet.Balance =checked(fundingWallet.Balance - Amount);
            userWallet.Balance =checked(userWallet.Balance + Amount);

            var journalEntry=new JournalEntriesEntity{Type=JournalEntryType.Deposit, Reference=trxReference};
            var ledgerEntryLines=new [] {
                new LedgerLinesEntity{WalletAccountId= userWallet.Id, JournalEntryId= journalEntry.Id, 
                EntryDirection=JournalEntryDirection.Credit, Amount=Amount},

                new LedgerLinesEntity{WalletAccountId= fundingWallet.Id, JournalEntryId= journalEntry.Id, 
                EntryDirection=JournalEntryDirection.Debit, Amount=Amount}
                };

             _walletDbContext.JournalEntry.Add(journalEntry);
             _walletDbContext.LedgerLines.AddRange(ledgerEntryLines);

            await _walletDbContext.SaveChangesAsync(ct);
            await dbTransaction.CommitAsync(ct);
            
            return MapToDto(userWallet);

        
    }

     private WalletDto MapToDto(WalletEntity wallet)
    {
        return new(wallet.Id, wallet.OwnerId, wallet.Balance, checked(wallet.Balance - wallet.Holds), wallet.Currency, wallet.CreatedAt);
    }
}