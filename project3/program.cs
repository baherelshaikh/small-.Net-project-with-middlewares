using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;

// Logging Middleware
public class LoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<LoggingMiddleware> _logger;

    public LoggingMiddleware(RequestDelegate next, ILogger<LoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var method = context.Request.Method;
        var path = context.Request.Path;
        _logger.LogInformation("Request: {Method} {Path}", method, path);

        await _next(context);

        var statusCode = context.Response.StatusCode;
        _logger.LogInformation("Response: {StatusCode} for {Method} {Path}", statusCode, method, path);
    }
}

// Error-Handling Middleware
public class ErrorHandlingMiddleware
{
    private readonly RequestDelegate _next;

    public ErrorHandlingMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private static Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;

        var errorResponse = new
        {
            error = "Internal server error."
        };

        var json = JsonSerializer.Serialize(errorResponse);
        return context.Response.WriteAsync(json);
    }
}

// Authentication Middleware
public class AuthenticationMiddleware
{
    private readonly RequestDelegate _next;

    public AuthenticationMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Headers.ContainsKey("Authorization"))
        {
            await ReturnUnauthorizedResponse(context, "Missing Authorization header.");
            return;
        }

        var token = context.Request.Headers["Authorization"].ToString().Replace("Bearer ", "");
        
        if (!IsValidToken(token))
        {
            await ReturnUnauthorizedResponse(context, "Invalid token.");
            return;
        }

        await _next(context);
    }

    private bool IsValidToken(string token)
    {
        // Replace with actual token validation logic (e.g., JWT)
        return token == "valid-token"; // Placeholder for demo purposes
    }

    private static Task ReturnUnauthorizedResponse(HttpContext context, string message)
    {
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)HttpStatusCode.Unauthorized;

        var errorResponse = new
        {
            error = message
        };

        var json = JsonSerializer.Serialize(errorResponse);
        return context.Response.WriteAsync(json);
    }
}

// Program configuration
public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Add services to the container
        builder.Services.AddControllers();
        builder.Services.AddLogging(logging =>
        {
            logging.AddConsole(); // Enable console logging
        });

        var app = builder.Build();

        // Configure the HTTP request pipeline
        app.UseMiddleware<ErrorHandlingMiddleware>(); // Error handling first
        app.UseMiddleware<AuthenticationMiddleware>(); // Authentication second
        app.UseMiddleware<LoggingMiddleware>(); // Logging last

        app.UseRouting();
        app.MapControllers();

        app.Run();
    }
}