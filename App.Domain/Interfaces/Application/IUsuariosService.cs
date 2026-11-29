using App.Domain.DTO;
using App.Domain.Entities;

namespace App.Domain.Interfaces.Application;

public interface IUsuariosService
{
    IEnumerable<Usuarios> Listar();
    void Cadastrar(CadastrarUsuarioRequestDTO requestDto);
    int CadastrarComoAdmin(string nome, string telefone, string senha);
    UsuarioAutenticadoResponseDTO Logar(LoginUsuarioRequestDTO requestDto);
    UsuarioAutenticadoResponseDTO ObterPerfil(int usuarioId);
    void Excluir(int id, int usuarioSolicitanteId);
    void Editar(int usuarioAutenticadoId, EditarUsuarioRequestDTO request);
    string AtualizarFotoPerfil(int usuarioAutenticadoId, string nomeArquivo, byte[] conteudo);
}
