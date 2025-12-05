namespace Application.DTOs;

/// <summary>
/// DTOs para autenticación JWT
/// </summary>
public record LoginRequest(string Email, string Password);
public record TokenResponse(string Token, DateTime Expiration);

