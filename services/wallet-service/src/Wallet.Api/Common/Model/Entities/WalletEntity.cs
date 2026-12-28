using Wallet.Api.Common.Model.Enums;
namespace Wallet.Api.Common.Model.Entities;

public class WalletEntity: BaseEntity
{
    public required string OwnerId {get; set;}
    public required CurrencyISOCode Currency {get; set;}
    public long Balance {get; set;}
    public uint Version { get; set; }
}