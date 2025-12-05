using Application.DTOs;

namespace Application.Interfaces;

public interface IAuthService
{
    Task<TokenResponse?> AuthenticateAsync(LoginRequest request);
}

