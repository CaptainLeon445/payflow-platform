using Wallet.Api.Common.Model.Enums;
namespace Wallet.Api.Common.Model.Entities;

public class WalletEntity: BaseEntity
{
    public string? OwnerId {get; set;}
    public WalletAccountType AccountType {get; set;}= WalletAccountType.UserWallet;
    public string? SystemName {get; set;}
    public CurrencyISOCode Currency {get; set;}= CurrencyISOCode.NGN;
    public long Balance {get; set;}
    public long Holds {get; set;}
    public uint Version { get; set; }
}