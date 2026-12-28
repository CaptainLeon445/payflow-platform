using Microsoft.AspNetCore.Mvc;
using Wallet.Api.Common.Models;
using Wallet.Api.Common.Infrastructure;

namespace Wallet.Api.Common.Controllers;

[ApiController]
[Route("api/[controller]")]
public abstract class BaseController: ControllerBase
{
    protected string CorrelationId => HttpContext.Items[CorrelationIdMiddleware.HeaderName]?.toString();
    protected ActionResult<ApiResponse<T>> Success(T data)=>
    Ok(ApiResponse<T>.Ok(data, CorrelationId));

        protected ActionResult<ApiResponse<T>> CreatedResponse(string actionName, object? routeValues,T data)=>
    CreatedAtAction(actionName, routeValues, ApiResponse<T>.Ok(data, CorrelationId));

       protected ActionResult<ApiResponse<T>> Failure(
        int statusCode,string code, string message, IDictionary<string, string[]>? details=null
       )=>
    StatusCode(statusCode,ApiResponse<T>.fail(code, message, details, CorrelationId));
}