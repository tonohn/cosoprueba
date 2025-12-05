using Application.DTOs;

namespace Application.Interfaces;

public interface IAuthService
{
    TokenResponse? Authenticate(LoginRequest request);
}

