using Wallet.Api.Common.Model.Enums;
namespace Wallet.Api.Common.Model.Entities;

public class LedgerLinesEntity: BaseEntity
{
    public Guid WalletAccountId {get; set;}
    public Guid JournalEntryId {get; set;}
    public JournalEntryDirection EntryDirection {get;set;}
    public required long Amount {get; set;}
}