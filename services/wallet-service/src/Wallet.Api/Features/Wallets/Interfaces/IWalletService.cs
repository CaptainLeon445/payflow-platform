using Wallet.Api.Common.Model.Dtos;

namespace Wallet.Api.Features.Wallets.Interfaces;
public interface IWalletService
{
    Task<WalletDto> CreateWalletAsync(CreateWalletRequest request, CancellationToken ct);
    Task<WalletDto> GetWalletAsync(Guid id,CancellationToken ct);
    Task<WalletDto> DepositToWalletAsync(Guid WalletId,DepositRequest request, CancellationToken ct);

}