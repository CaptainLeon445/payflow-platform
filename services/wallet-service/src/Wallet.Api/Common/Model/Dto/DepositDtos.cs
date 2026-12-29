using System.ComponentModel.DataAnnotations;

namespace Wallet.Api.Common.Model.Dtos;

public sealed record DepositRequest
(
    string Reference,

    [Required(ErrorMessage="Amount is required")]
    long Amount

);