using Microsoft.EntityFrameworkCore;
using Wallet.Api.Features.Wallets.Interfaces;
using Wallet.Api.Common.Model.Dtos;
using Wallet.Api.Common.Persistence;
using Wallet.Api.Common.Exceptions;
using Wallet.Api.Common.Model.Entities;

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

     private WalletDto MapToDto(WalletEntity wallet)
    {
        return new(wallet.Id, wallet.OwnerId, wallet.Balance, wallet.Currency, wallet.CreatedAt);
    }
}