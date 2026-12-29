namespace Wallet.Api.Common.Exceptions;

public abstract class DomainException(string errorCode, int statusCode, string message):Exception(message)
{
   public string ErrorCode {get;}=errorCode;
   public int StatusCode {get;}=statusCode; 
}


public sealed class WalletNotFoundException():DomainException(
    errorCode:"NOT_FOUND",statusCode: StatusCodes.Status404NotFound, message: "Wallet not found"
);

public sealed class DuplicateWalletException():DomainException(
    errorCode:"DUPLICATE_WALLET",statusCode: StatusCodes.Status409Conflict, message: "Wallet exists"
);

public sealed class DuplicateReferenceException():DomainException(
    errorCode:"DUPLICATE_REFERENCE",statusCode: StatusCodes.Status409Conflict, message: "Reference was already used for a different transaction."
);

public sealed class InsufficientFundsException()
    : DomainException(
        errorCode: "INSUFFICIENT_FUNDS",
        statusCode: StatusCodes.Status422UnprocessableEntity,
        message: "Wallet has insufficient funds.");

public sealed class InvalidAmountException()
    : DomainException(
        errorCode: "INVALID_AMOUNT",
        statusCode: StatusCodes.Status400BadRequest,
        message: "Amount  must be greater than zero.");


public sealed class UnbalancedJournalLedgerLinesEntryException()
        : DomainException(
        errorCode: "UNBALANCED_JOURNAL_LINES",
        statusCode: StatusCodes.Status400BadRequest,
        message: "The journal lines are not balanced.");