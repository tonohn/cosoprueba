using Application.DTOs;
using Application.Interfaces;

namespace Api.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/auth");

        // POST /auth/login
        group.MapPost("/login", async (LoginRequest request, IAuthService authService) =>
        {
            var result = await authService.AuthenticateAsync(request);
            
            if (result is null)
                return Results.Unauthorized();

            return Results.Ok(result);
        })
        .AllowAnonymous();
    }
}

