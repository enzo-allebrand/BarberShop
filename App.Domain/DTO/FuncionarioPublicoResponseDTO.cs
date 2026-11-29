namespace App.Domain.DTO;

public class FuncionarioPublicoResponseDTO
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? FotoPerfil { get; set; }
}
