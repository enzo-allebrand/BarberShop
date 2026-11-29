using App.Domain.Entities;

namespace App.Domain.Interfaces.Application;

public interface ITokenService
{
    string GerarToken(Usuarios usuario);
}
