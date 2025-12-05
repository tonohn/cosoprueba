using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Text;

namespace Infrastructure.Sql;

public class UserRepository(SqlConnectionFactory connectionFactory) : IUserRepository
{
    // [cite: 66] Implementación compleja de GET con filtros dinámicos y paginación
    public async Task<(IEnumerable<User> Items, int Total)> GetAllAsync(
        int page, int pageSize, string sort, string dir, string? name, string? email, string? city)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync();

        var builder = new StringBuilder("SELECT Id, Name, Email, City, CreatedAt, UpdatedAt, RowVersion FROM Users WHERE 1=1 ");
        var countBuilder = new StringBuilder("SELECT COUNT(*) FROM Users WHERE 1=1 ");
        var parameters = new List<SqlParameter>();

        // Filtros dinámicos [cite: 71-74]
        if (!string.IsNullOrEmpty(name))
        {
            var filter = " AND Name LIKE @Name";
            builder.Append(filter);
            countBuilder.Append(filter);
            parameters.Add(new SqlParameter("@Name", $"%{name}%"));
        }
        // ... (Repetir lógica para Email y City si es necesario)
        if (!string.IsNullOrEmpty(email))
        {
            var filter = " AND Email LIKE @Email";
            builder.Append(filter);
            countBuilder.Append(filter);
            parameters.Add(new SqlParameter("@Email", $"%{email}%"));
        }
        if (!string.IsNullOrEmpty(city))
        {
            var filter = " AND City LIKE @City";
            builder.Append(filter);
            countBuilder.Append(filter);
            parameters.Add(new SqlParameter("@City", $"%{city}%"));
        }

        // Ordenamiento y Paginación (Seguridad: validar columnas para evitar inyección)
        var validColumns = new[] { "Name", "Email", "CreatedAt" };
        var sortCol = validColumns.Contains(sort) ? sort : "Id";
        var sortDir = dir?.ToLower() == "desc" ? "DESC" : "ASC";

        builder.Append($" ORDER BY {sortCol} {sortDir} OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY");
        parameters.Add(new SqlParameter("@Skip", (page - 1) * pageSize));
        parameters.Add(new SqlParameter("@Take", pageSize));

        // Ejecución
        using var cmd = connection.CreateCommand();
        cmd.CommandText = builder.ToString();
        cmd.Parameters.AddRange(parameters.ToArray());

        var users = new List<User>();
        using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                users.Add(MapUser(reader));
            }
        }

        // Obtener total para paginación
        using var cmdCount = connection.CreateCommand();
        cmdCount.CommandText = countBuilder.ToString();
        // Reusar parámetros de filtro (excluyendo skip/take)
        foreach (var p in parameters.Where(x => x.ParameterName != "@Skip" && x.ParameterName != "@Take"))
            cmdCount.Parameters.Add(new SqlParameter(p.ParameterName, p.Value));

        var total = (int)await cmdCount.ExecuteScalarAsync()!;

        return (users, total);
    }

    public async Task<User?> GetByIdAsync(int id)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync();
        using var cmd = new SqlCommand("SELECT * FROM Users WHERE Id = @Id", connection);
        cmd.Parameters.AddWithValue("@Id", id);

        using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapUser(reader) : null;
    }

    public async Task<User?> GetByEmailAsync(string email)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync();
        using var cmd = new SqlCommand("SELECT * FROM Users WHERE Email = @Email", connection);
        cmd.Parameters.AddWithValue("@Email", email);

        using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapUser(reader) : null;
    }

    public async Task<User> CreateAsync(User user)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync();

        // [cite: 87] Retornar usuario creado con su RowVersion
        var sql = @"
            INSERT INTO Users (Name, Email, City) 
            OUTPUT INSERTED.Id, INSERTED.CreatedAt, INSERTED.UpdatedAt, INSERTED.RowVersion
            VALUES (@Name, @Email, @City)";

        using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@Name", user.Name);
        cmd.Parameters.AddWithValue("@Email", user.Email);
        cmd.Parameters.AddWithValue("@City", user.City);

        using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            user.Id = (int)reader["Id"];
            user.CreatedAt = (DateTime)reader["CreatedAt"];
            user.UpdatedAt = (DateTime)reader["UpdatedAt"];
            user.RowVersion = (byte[])reader["RowVersion"];
        }
        return user;
    }

    // [cite: 89-91] Actualización con Concurrencia Optimista
    public async Task UpdateAsync(User user)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync();

        var sql = @"
            UPDATE Users 
            SET Name = @Name, City = @City, UpdatedAt = GETUTCDATE()
            WHERE Id = @Id AND RowVersion = @RowVersion"; // La magia ocurre aquí

        using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@Id", user.Id);
        cmd.Parameters.AddWithValue("@Name", user.Name);
        cmd.Parameters.AddWithValue("@City", user.City);
        cmd.Parameters.AddWithValue("@RowVersion", user.RowVersion);

        var rowsAffected = await cmd.ExecuteNonQueryAsync();

        // Si 0 filas, significa que el registro no existe O el RowVersion cambió (conflicto)
        if (rowsAffected == 0)
        {
            // Verificamos si existe para lanzar la excepción correcta
            var exists = await new SqlCommand($"SELECT Count(1) FROM Users WHERE Id = {user.Id}", connection).ExecuteScalarAsync();
            if ((int)exists! > 0)
                throw new DBConcurrencyException("El registro fue modificado por otro usuario."); // 409 Conflict
            else
                throw new KeyNotFoundException("Usuario no encontrado."); // 404 Not Found
        }
    }

    public async Task DeleteAsync(int id)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync();
        var cmd = new SqlCommand("DELETE FROM Users WHERE Id = @Id", connection);
        cmd.Parameters.AddWithValue("@Id", id);
        if (await cmd.ExecuteNonQueryAsync() == 0) throw new KeyNotFoundException();
    }

    // [cite: 96-103] Importación Transaccional
    public async Task<ImportResultDto> ImportUsersAsync(IEnumerable<User> externalUsers)
    {
        using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction(); // [cite: 102] Transacción explícita

        int inserted = 0, updated = 0, unchanged = 0;

        try
        {
            foreach (var extUser in externalUsers)
            {
                // Buscar por email
                var cmdCheck = new SqlCommand("SELECT Id, Name, City FROM Users WHERE Email = @Email", connection, transaction);
                cmdCheck.Parameters.AddWithValue("@Email", extUser.Email);

                using var reader = await cmdCheck.ExecuteReaderAsync();
                bool exists = await reader.ReadAsync();

                if (exists)
                {
                    var currentName = reader["Name"].ToString();
                    var currentCity = reader["City"].ToString();
                    var id = (int)reader["Id"];
                    reader.Close(); // Importante cerrar antes de otro comando

                    // [cite: 101] Actualizar solo si cambió
                    if (currentName != extUser.Name || currentCity != extUser.City)
                    {
                        var cmdUpdate = new SqlCommand("UPDATE Users SET Name = @N, City = @C, UpdatedAt = GETUTCDATE() WHERE Id = @Id", connection, transaction);
                        cmdUpdate.Parameters.AddWithValue("@N", extUser.Name);
                        cmdUpdate.Parameters.AddWithValue("@C", extUser.City);
                        cmdUpdate.Parameters.AddWithValue("@Id", id);
                        await cmdUpdate.ExecuteNonQueryAsync();
                        updated++;
                    }
                    else
                    {
                        unchanged++;
                    }
                }
                else
                {
                    reader.Close();
                    // [cite: 100] Insertar faltantes
                    var cmdInsert = new SqlCommand("INSERT INTO Users (Name, Email, City) VALUES (@N, @E, @C)", connection, transaction);
                    cmdInsert.Parameters.AddWithValue("@N", extUser.Name);
                    cmdInsert.Parameters.AddWithValue("@E", extUser.Email);
                    cmdInsert.Parameters.AddWithValue("@C", extUser.City);
                    await cmdInsert.ExecuteNonQueryAsync();
                    inserted++;
                }
            }

            transaction.Commit();// [cite: 102]
            return new ImportResultDto(inserted, updated, unchanged);
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static User MapUser(SqlDataReader reader) => new()
    {
        Id = (int)reader["Id"],
        Name = (string)reader["Name"],
        Email = (string)reader["Email"],
        City = (string)reader["City"],
        CreatedAt = (DateTime)reader["CreatedAt"],
        UpdatedAt = (DateTime)reader["UpdatedAt"],
        RowVersion = (byte[])reader["RowVersion"]
    };
}