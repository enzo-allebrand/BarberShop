using App.Domain.Enums;
using App.Domain.Exceptions;

namespace App.Domain.DTO.Auth;

// Dados do usuário autenticado, lidos do JWT validado (JwtIssuerOptions.GetAuthData).
// Services recebem sempre o AuthData: o id do usuário vem do token, nunca do corpo da requisição.
public class AuthData
{
    public int IdUsuario { get; set; }
    public TipoUsuario Permissao { get; set; }

    // Teto da sessão (UTC), fixado no login e levado no claim "sessao_expira": a renovação automática
    // (RenovarTokenFilter) nunca passa dele. Null = sessão nova (o teto é calculado na emissão).
    public DateTime? SessaoExpiraEm { get; set; }

    public bool EhAdministrador => Permissao == TipoUsuario.Administrador;

    public AuthData(int idUsuario, TipoUsuario permissao)
    {
        IdUsuario = idUsuario;
        Permissao = permissao;
    }

    // Formato do claim "sub": "{IdUsuario}.{Permissao}". Sem dado pessoal no token.
    public string ToTokenSubject()
        => $"{IdUsuario}.{(int)Permissao}";

    public static AuthData Parse(string? sub)
    {
        var partes = (sub ?? string.Empty).Split('.');
        if (partes.Length != 2
            || !int.TryParse(partes[0], out var idUsuario) || idUsuario <= 0
            || !int.TryParse(partes[1], out var permissao) || !Enum.IsDefined(typeof(TipoUsuario), permissao))
        {
            throw new NaoAutenticadoException("Sessão inválida ou expirada.");
        }

        return new AuthData(idUsuario, (TipoUsuario)permissao);
    }

    public override string ToString()
        => ToTokenSubject();
}
