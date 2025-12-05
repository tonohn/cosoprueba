using Application.DTOs;

namespace Application.Interfaces;

public interface IExternalUserService
{
    Task<IEnumerable<ExternalUserDto>> FetchUsersAsync();
}