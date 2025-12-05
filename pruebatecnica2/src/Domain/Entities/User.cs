namespace Domain.Entities;

public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    // [cite: 50, 56] Necesario para concurrencia optimista
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}