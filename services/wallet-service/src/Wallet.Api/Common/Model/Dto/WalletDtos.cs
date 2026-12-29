using System.ComponentModel.DataAnnotations;
using Wallet.Api.Common.Model.Enums;

namespace Wallet.Api.Common.Model.Dtos;

public sealed record WalletDto
(
    Guid Id,
    string OwnerId,
    long Balance,
    long Available,
    CurrencyISOCode Currency,
    DateTime CreatedAt
);

public sealed record CreateWalletRequest
(
    // "ownerId": "string", "currency": "NGN"
    [Required(ErrorMessage="OwnerId is required")]
    string OwnerId,

    [Required(ErrorMessage="Currency is required")]
    [EnumDataType(typeof(CurrencyISOCode), ErrorMessage = "Unsupported currency. Allowed values: USD, NGN.")]
    CurrencyISOCode Currency

);