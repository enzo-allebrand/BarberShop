using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IUsuariosService
{
    void Cadastrar(CadastrarUsuarioRequestDTO requestDto, string? ip);
    int CadastrarComoAdmin(string nome, string telefone, string senha);
    UsuarioAutenticadoResponseDTO ObterPerfil(AuthData auth);
    void Excluir(int id, AuthData auth, string? ip);
    void Editar(EditarUsuarioRequestDTO request, AuthData auth, string? ip);
    string AtualizarFotoPerfil(string nomeArquivo, byte[] conteudo, AuthData auth, string? ip);
}
