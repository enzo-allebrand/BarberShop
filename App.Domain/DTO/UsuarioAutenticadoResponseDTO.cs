namespace App.Domain.DTO;

public class UsuarioAutenticadoResponseDTO
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Usuario { get; set; } = string.Empty;
    public string NumeroTelefone { get; set; } = string.Empty;
    public bool IsAdmin { get; set; }
    public string? FotoPerfil { get; set; }
    public string? Token { get; set; }
}
