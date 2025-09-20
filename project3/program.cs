using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

// Data model for the Item
public class Item
{
    public int Id { get; set; }
    
    [Required(ErrorMessage = "Name is required")]
    [StringLength(100, ErrorMessage = "Name cannot exceed 100 characters")]
    public string Name { get; set; }
    
    [Required(ErrorMessage = "Description is required")]
    [StringLength(500, ErrorMessage = "Description cannot exceed 500 characters")]
    public string Description { get; set; }
    
    [Range(0, double.MaxValue, ErrorMessage = "Price must be a positive number")]
    public decimal Price { get; set; }
}

// In-memory storage for items (replace with actual database in production)
public static class ItemRepository
{
    private static readonly List<Item> _items = new List<Item>();
    private static int _nextId = 1;

    public static List<Item> GetAll() => _items;

    public static Item GetById(int id) => _items.Find(i => i.Id == id);

    public static Item Add(Item item)
    {
        item.Id = _nextId++;
        _items.Add(item);
        return item;
    }

    public static bool Update(int id, Item updatedItem)
    {
        var existingItem = _items.Find(i => i.Id == id);
        if (existingItem == null) return false;

        existingItem.Name = updatedItem.Name;
        existingItem.Description = updatedItem.Description;
        existingItem.Price = updatedItem.Price;
        return true;
    }

    public static bool Delete(int id)
    {
        var item = _items.Find(i => i.Id == id);
        if (item == null) return false;

        _items.Remove(item);
        return true;
    }
}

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

// Item Controller with CRUD endpoints
[ApiController]
[Route("api/[controller]")]
public class ItemsController : ControllerBase
{
    private readonly ILogger<ItemsController> _logger;

    public ItemsController(ILogger<ItemsController> logger)
    {
        _logger = logger;
    }

    // GET: api/items
    [HttpGet]
    public IActionResult GetAllItems()
    {
        var items = ItemRepository.GetAll();
        return Ok(items);
    }

    // GET: api/items/{id}
    [HttpGet("{id}")]
    public IActionResult GetItem(int id)
    {
        var item = ItemRepository.GetById(id);
        if (item == null)
        {
            return NotFound(new { error = $"Item with ID {id} not found." });
        }
        return Ok(item);
    }

    // POST: api/items
    [HttpPost]
    public IActionResult CreateItem([FromBody] Item item)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var createdItem = ItemRepository.Add(item);
        _logger.LogInformation("Created item with ID {Id}", createdItem.Id);
        return CreatedAtAction(nameof(GetItem), new { id = createdItem.Id }, createdItem);
    }

    // PUT: api/items/{id}
    [HttpPut("{id}")]
    public IActionResult UpdateItem(int id, [FromBody] Item item)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        if (id != item.Id)
        {
            return BadRequest(new { error = "ID in URL must match ID in body." });
        }

        var updated = ItemRepository.Update(id, item);
        if (!updated)
        {
            return NotFound(new { error = $"Item with ID {id} not found." });
        }

        _logger.LogInformation("Updated item with ID {Id}", id);
        return NoContent();
    }

    // DELETE: api/items/{id}
    [HttpDelete("{id}")]
    public IActionResult DeleteItem(int id)
    {
        var deleted = ItemRepository.Delete(id);
        if (!deleted)
        {
            return NotFound(new { error = $"Item with ID {id} not found." });
        }

        _logger.LogInformation("Deleted item with ID {Id}", id);
        return NoContent();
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