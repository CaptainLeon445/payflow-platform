using Wallet.Api.Common.Model.Dtos;

namespace Wallet.Api.Features.Wallets.Interfaces;
public interface IWalletService
{
    // create wallet, get wallet

    Task<WalletDto> CreateWalletAsync(CreateWalletRequest request, CancellationToken ct);
    Task<WalletDto> GetWalletAsync(Guid id,CancellationToken ct);

}