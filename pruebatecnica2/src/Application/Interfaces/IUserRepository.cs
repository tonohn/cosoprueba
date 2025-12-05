using Domain.Entities;
using Application.DTOs;

namespace Application.Interfaces;

public interface  IUserRepository
{
    Task<(IEnumerable<User> Items, int Total)> GetAllAsync(int page, int pageSize, string sort, string dir, string? name, string? email, string? city);
    Task<User?> GetByIdAsync(int id);
    Task<User?> GetByEmailAsync(string email);
    Task<User> CreateAsync(User user);
    Task UpdateAsync(User user); // Debe lanzar excepción si falla concurrencia
    Task DeleteAsync(int id);
    Task<ImportResultDto> ImportUsersAsync(IEnumerable<User> externalUsers);
}