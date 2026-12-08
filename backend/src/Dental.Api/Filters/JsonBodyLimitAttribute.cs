using Dental.Api.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Dental.Api.Filters;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public class JsonBodyLimitAttribute : Attribute, IAsyncResourceFilter
{
    private readonly long _maxBytes;
    private readonly ApiErrorResponse _errorBody;

    public JsonBodyLimitAttribute(long maxBytes, string code, string message)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBytes);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        _maxBytes = maxBytes;
        _errorBody = new ApiErrorResponse(code, message);
    }

    public long MaxBytes => _maxBytes;
    public string ErrorCode => _errorBody.Code;
    public string ErrorMessage => _errorBody.Message;

    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        if (context.HttpContext.Request.ContentLength > _maxBytes)
        {
            ApplyRejectionHeaders(context.HttpContext);
            context.Result = new ObjectResult(_errorBody) { StatusCode = StatusCodes.Status413PayloadTooLarge };
            return;
        }

        try
        {
            var executed = await next();
            if (executed.Exception is BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge }
                && !context.HttpContext.Response.HasStarted)
            {
                executed.ExceptionHandled = true;
                await WritePayloadTooLargeAsync(context.HttpContext);
            }
        }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge
            && !context.HttpContext.Response.HasStarted)
        {
            await WritePayloadTooLargeAsync(context.HttpContext);
        }
    }

    private Task WritePayloadTooLargeAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
        ApplyRejectionHeaders(context);
        return context.Response.WriteAsJsonAsync(_errorBody, context.RequestAborted);
    }

    private static void ApplyRejectionHeaders(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (context.Request.Protocol is "HTTP/1.0" or "HTTP/1.1")
            context.Response.Headers.Connection = "close";
    }
}
