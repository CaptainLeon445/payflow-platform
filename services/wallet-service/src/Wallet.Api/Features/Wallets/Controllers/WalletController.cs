using Microsoft.AspNetCore.Mvc;

using Wallet.Api.Features.Wallets.Interfaces;
using Wallet.Api.Features.Wallets.Services;
using Wallet.Api.Common.Model.Dtos;
using Wallet.Api.Common.Persistence;
using Wallet.Api.Common.Controllers;
using Wallet.Api.Common.Models;

namespace Wallet.Api.Features.Wallets.Controllers;

public sealed class WalletController(IWalletService walletService): BaseController
{
    [HttpPost]
    public async Task<ActionResult<ApiResponse<WalletDto>>> Create([FromBody] CreateWalletRequest request, CancellationToken ct)
    {
        var response=await walletService.CreateWalletAsync(request, ct);
        return CreatedResponse(nameof(GetById), new{id=response.Id}, response);
    }


    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<WalletDto>>> GetById([FromRoute] Guid id, CancellationToken ct)
    {
        var response=await walletService.GetWalletAsync(id, ct);
        return Success(response);
    }

    [HttpPost("{id:guid}/deposits")]
    public async Task<ActionResult<ApiResponse<WalletDto>>> Deposit([FromRoute] Guid id, 
    [FromBody] DepositRequest request, CancellationToken ct)
    {
        var response=await walletService.DepositToWalletAsync(id, request, ct);
        return Success(response);
    }
}