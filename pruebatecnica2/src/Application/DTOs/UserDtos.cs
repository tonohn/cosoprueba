namespace Application.DTOs;

// DTOs principales de la aplicación
public record UserDto(int Id, string Name, string Email, string City, byte[] RowVersion);
public record CreateUserDto(string Name, string Email, string City);
public record UpdateUserDto(string Name, string City, byte[] RowVersion);
public record ImportResultDto(int Inserted, int Updated, int Unchanged);

// --- ESTO ES LO QUE TE FALTABA ---

// 1. Parámetros para el Endpoint GET /users (Filtros y Paginación)
public record UserFilterParams(
    int Page = 1,
    int PageSize = 10,
    string SortBy = "Id",
    string SortDir = "asc",
    string? Name = null,
    string? Email = null,
    string? City = null
);

// 2. DTOs para mapear la respuesta de JSONPlaceholder (API Externa)
public record ExternalUserDto(string Name, string Email, ExternalAddressDto Address);
public record ExternalAddressDto(string City);