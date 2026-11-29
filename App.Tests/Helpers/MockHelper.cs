using System.Linq.Expressions;
using System.Security.Claims;
using App.Domain.Interfaces.Repository;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace App.Tests.Helpers;

public static class MockHelper
{
    public static Mock<IUnitOfWork> CriarUnitOfWorkMock()
    {
        var uow = new Mock<IUnitOfWork>();

        uow.Setup(x => x.ExecuteInTransaction(It.IsAny<Action>()))
            .Callback<Action>(action => action());

        uow.Setup(x => x.ExecuteInTransaction(It.IsAny<Func<It.IsAnyType>>()))
            .Returns((InvocationAction _) => null!);

        return uow;
    }

    public static void ConfigurarQuery<T>(Mock<IRepositoryBase<T>> repo, List<T> dados) where T : class
    {
        repo.Setup(r => r.Query(It.IsAny<Expression<Func<T, bool>>>()))
            .Returns((Expression<Func<T, bool>> predicate) => dados.AsQueryable().Where(predicate));
    }

    public static ControllerContext CriarControllerContextAutenticado(int usuarioId, string nome = "UsuarioTeste", bool isAdmin = false)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, usuarioId.ToString()),
            new(ClaimTypes.Name, nome),
            new(ClaimTypes.Role, isAdmin ? "Admin" : "Cliente")
        };

        var identity = new ClaimsIdentity(claims, "Bearer");
        var principal = new ClaimsPrincipal(identity);

        return new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = principal }
        };
    }

    public static byte[] CriarBytesJpegValidos()
        => [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0x02, 0x03];

    public static byte[] CriarBytesPngValidos()
        => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];

    public static byte[] CriarBytesWebpValidos()
        => [0x52, 0x49, 0x46, 0x46, 0x24, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50, 0x56, 0x50];
}
