namespace App.Domain.DTO;

public class ServicoResponseDTO
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? Descricao { get; set; }
    public TimeSpan Duracao { get; set; }
    public decimal Valor { get; set; }
    public bool Ativo { get; set; }
}
