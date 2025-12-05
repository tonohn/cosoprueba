using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using Infrastructure.ExternalApi;
using Microsoft.Extensions.Logging;

namespace Application.Services;

public class UserImportService(
    IExternalUserService externalService,
    IUserRepository userRepository,
    ILogger<UserImportService> logger)
{
    public async Task<ImportResultDto> ImportUsersFromExternalApiAsync()
    {
        // 1. Obtener datos de la API externa (Abstracción)
        var externalDtos = await externalService.FetchUsersAsync();

        // 2. Transformar DTO externo a Entidad de Dominio
        var usersToProcess = externalDtos.Select(e => new User
        {
            Name = e.Name,
            Email = e.Email,
            City = e.Address.City
        });

        // 3. Delegar la persistencia transaccional al repositorio
        var result = await userRepository.ImportUsersAsync(usersToProcess);

        // 4. Logging de negocio [cite: 104-107]
        logger.LogInformation("Importación finalizada. Insertados: {Ins}, Actualizados: {Upd}, Ignorados: {Unc}",
            result.Inserted, result.Updated, result.Unchanged);

        return result;
    }
}