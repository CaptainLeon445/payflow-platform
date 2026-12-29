using Wallet.Api.Common.Model.Enums;
namespace Wallet.Api.Common.Model.Entities;

public class JournalEntriesEntity: BaseEntity
{
    public JournalEntryType Type {get; set;}
    public required string Reference {get; set;}
}