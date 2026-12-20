using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TributaFlow.Api.Domain;

namespace TributaFlow.Api;

/// <summary>One place to turn errors into HTTP answers. Unknown errors never show internal details.</summary>
public class ErrorHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception error, CancellationToken ct)
    {
        var (status, message) = error switch
        {
            BusinessException => (422, error.Message),
            NotFoundException => (404, error.Message),
            ForbiddenException => (403, error.Message),
            DbUpdateConcurrencyException => (409, "Otra persona ha cambiado estos datos. Recarga la página."),
            BadHttpRequestException bad => (bad.StatusCode, "La petición no es válida."),
            _ => (500, "Ha ocurrido un error inesperado.")
        };
        http.Response.StatusCode = status;
        await http.Response.WriteAsJsonAsync(new ProblemDetails { Status = status, Detail = message }, ct);
        return true;
    }
}
