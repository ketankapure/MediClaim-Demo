using System.Diagnostics;
using MediClaim.Domain;
using Microsoft.AspNetCore.Mvc;
public sealed class RequestTimingMiddleware(RequestDelegate next,ILogger<RequestTimingMiddleware> log)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var watch=Stopwatch.StartNew();
        try { await next(context); }
        finally { log.LogInformation("{Method} {Status} {ElapsedMs}ms trace={TraceId}",
            context.Request.Method,context.Response.StatusCode,watch.ElapsedMilliseconds,context.TraceIdentifier); }
    }
}
public sealed class ApiExceptionMiddleware(RequestDelegate next,ILogger<ApiExceptionMiddleware> log)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try { await next(context); }
        catch(Exception ex) when (!context.Response.HasStarted)
        {
            var status=ex switch { ClaimValidation=>400,ClaimNotFound=>404,ClaimConflict=>409,_=>500 };
            if(status==500) log.LogError("Unexpected {Type}; trace={TraceId}",ex.GetType().Name,context.TraceIdentifier);
            context.Response.Clear(); context.Response.StatusCode=status;
            await context.Response.WriteAsJsonAsync(new ProblemDetails{Status=status,
                Title=status==500?"Unexpected server error":ex.Message,
                Extensions={["traceId"]=context.TraceIdentifier}},options:null,contentType:"application/problem+json");
        }
    }
}
