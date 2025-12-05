using Application.DTOs;
using Application.Interfaces;
using Application.Services;
using Microsoft.AspNetCore.OutputCaching;

namespace Api.Endpoints;

public static class UserEndpoints
{
    public static void MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/users")
            .RequireAuthorization(); // Proteger todos los endpoints de usuarios con JWT

        // GET /users
        group.MapGet("/", async ([AsParameters] UserFilterParams filters, IUserRepository repo) =>
        {
            var (items, total) = await repo.GetAllAsync(
                filters.Page, filters.PageSize, filters.SortBy, filters.SortDir,
                filters.Name, filters.Email, filters.City);

            return Results.Ok(new { total, page = filters.Page, pageSize = filters.PageSize, items });
        })
        .CacheOutput(x => x.Expire(TimeSpan.FromSeconds(30)).Tag("users_tag")); // [cite: 122-123]

        // GET /users/{id}
        group.MapGet("/{id}", async (int id, IUserRepository repo) =>
        {
            var user = await repo.GetByIdAsync(id);
            return user is not null ? Results.Ok(user) : Results.NotFound();
        });

        // POST /users
        group.MapPost("/", async (CreateUserDto dto, IUserRepository repo, IOutputCacheStore cache) =>
        {
            // Aquí podrías inyectar un IValidator<CreateUserDto>
            var user = new Domain.Entities.User { Name = dto.Name, Email = dto.Email, City = dto.City };
            var created = await repo.CreateAsync(user);
            await cache.EvictByTagAsync("users_tag", CancellationToken.None);
            return Results.Created($"/users/{created.Id}", created);
        });

        // PUT /users/{id}
        group.MapPut("/{id}", async (int id, UpdateUserDto dto, IUserRepository repo, IOutputCacheStore cache) =>
        {
            var userToUpdate = new Domain.Entities.User
            {
                Id = id,
                Name = dto.Name,
                City = dto.City,
                RowVersion = dto.RowVersion
            };
            await repo.UpdateAsync(userToUpdate);
            await cache.EvictByTagAsync("users_tag", CancellationToken.None);
            return Results.NoContent();
        });

        // DELETE /users/{id}
        group.MapDelete("/{id}", async (int id, IUserRepository repo, IOutputCacheStore cache) =>
        {
            await repo.DeleteAsync(id);
            await cache.EvictByTagAsync("users_tag", CancellationToken.None);
            return Results.NoContent();
        });

        // POST /users/import
        // Nótese que aquí inyectamos el SERVICIO de aplicación, no el repositorio directamente
        group.MapPost("/import", async (UserImportService importService) =>
        {
            var result = await importService.ImportUsersFromExternalApiAsync();
            return Results.Ok(result);
        });
    }
}