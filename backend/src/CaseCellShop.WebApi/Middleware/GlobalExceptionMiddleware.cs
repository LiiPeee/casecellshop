using System.Text.Json;
using CaseCellShop.Core.Domain.Errors;
using CaseCellShop.Core.Infrastructure.Services;

namespace CaseCellShop.WebApi.Middleware
{
    public class GlobalExceptionMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly IAppLogger _logger;

        public GlobalExceptionMiddleware(RequestDelegate next, IAppLogger logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (AppError error)
            {
                context.Response.StatusCode = error.StatusCode;
                await WriteErrorAsync(context, error.Code, error.Message);
            }
            catch (Exception error) when (error is BadHttpRequestException or JsonException)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await WriteErrorAsync(context, "VALIDATION_ERROR", "Invalid request body");
            }
            catch (Exception error)
            {
                _logger.Info("unhandled_error", new Dictionary<string, object?> { ["message"] = error.Message });
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                await WriteErrorAsync(context, "INTERNAL_ERROR", "Internal server error");
            }
        }

        private static async Task WriteErrorAsync(HttpContext context, string code, string? message)
        {
            context.Response.ContentType = "application/json";

            var response = new
            {
                error = new { code, message },
            };

            await context.Response.WriteAsync(JsonSerializer.Serialize(response));
        }
    }
}
