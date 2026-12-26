namespace Wallet.Api.Common.Models;

public sealed record ApiError(string Code, string Message, IDictionary<string, string[]>? Details=null);
public sealed record ApiResponse<T>(bool Success, T? Data,ApiError? Error, string? CorrelationId=null)
{
   public static ApiResponse<T> Ok (T? Data, string? CorrelationId=null)=> new (true, Data, null, CorrelationId);
   public static ApiResponse<T> Fail (string Code, string Message, IDictionary<string, string[]>? Details=null, string? CorrelationId=null)=> new (false, default, new ApiError(Code, Message, Details), CorrelationId); 
}