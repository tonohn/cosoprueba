using System.Net.Http.Json;
using Application.DTOs;
using Application.Interfaces;

namespace Infrastructure.ExternalApi;

public class ExternalUserService(IHttpClientFactory httpClientFactory) : IExternalUserService
{
    public async Task<IEnumerable<ExternalUserDto>> FetchUsersAsync()
    {
        var client = httpClientFactory.CreateClient("JsonPlaceholder");
        var users = await client.GetFromJsonAsync<ExternalUserDto[]>("https://jsonplaceholder.typicode.com/users");
        return users ?? Enumerable.Empty<ExternalUserDto>();
    }
}