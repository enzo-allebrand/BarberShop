using System.Linq.Expressions;

namespace App.Domain.Interfaces.Repositories;

public interface IRepositoryBase<TEntity>
{
    IEnumerable<TEntity> GetAll();
    void Insert(TEntity entity);
    void InsertRange(IEnumerable<TEntity> entities);
    void Update(TEntity entity);
    void Remove(TEntity entity);
    void RemoveRange(IEnumerable<TEntity> entities);
    TEntity? FindById(int id);
    IQueryable<TEntity> Query(Expression<Func<TEntity, bool>> where);
}
