using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Moq;
using SmartStore.Core;
using SmartStore.Core.Data;

namespace SmartStore.Tests
{
    public class MemoryRepository<T> : IRepository<T> where T : BaseEntity, new()
    {
        private readonly TestDbSet<T> _dbSet = new TestDbSet<T>();
        private IDbContext _dbContext;

        public IQueryable<T> Table => _dbSet;

        public IQueryable<T> TableUntracked => Table;

        public ICollection<T> Local => _dbSet.Data;

        public T Create()
        {
            return _dbSet.Create<T>();
        }

        public T GetById(object id)
        {
            return _dbSet.Find(id);
        }

        public Task<T> GetByIdAsync(object id)
        {
            return _dbSet.FindAsync(id).AsTask();
        }

        public T Attach(T entity)
        {
            _dbSet.Attach(entity);
            return entity;
        }

        public void Insert(T entity)
        {
            if (entity.Id <= 0)
            {
                entity.Id = Local.Count == 0 ? 1 : Local.Max(x => x.Id) + 1;
            }
            _dbSet.Add(entity);
        }


        public Task InsertAsync(T entity)
        {
            Insert(entity);
            return Task.FromResult(0);
        }

        public void InsertRange(IEnumerable<T> entities, int batchSize = 100)
        {
            entities.Each(x => Insert(x));
        }

        public Task InsertRangeAsync(IEnumerable<T> entities, int batchSize = 100)
        {
            InsertRange(entities, batchSize);
            return Task.FromResult(0);
        }

        public void Update(T entity)
        {
            // Noop
        }

        public Task UpdateAsync(T entity)
        {
            return Task.FromResult(0);
        }

        public void UpdateRange(IEnumerable<T> entities)
        {
            entities.Each(x => Update(x));
        }

        public Task UpdateRangeAsync(IEnumerable<T> entities)
        {
            UpdateRange(entities);
            return Task.FromResult(0);
        }

        public void Delete(T entity)
        {
            _dbSet.Remove(entity);
        }

        public Task DeleteAsync(T entity)
        {
            Delete(entity);
            return Task.FromResult(0);
        }

        public void DeleteRange(IEnumerable<T> entities)
        {
            _dbSet.RemoveRange(entities);
        }

        public Task DeleteRangeAsync(IEnumerable<T> entities)
        {
            DeleteRange(entities);
            return Task.FromResult(0);
        }

        public IQueryable<T> Expand(IQueryable<T> query, string path)
        {
            return Table;
        }

        public IQueryable<T> Expand<TProperty>(IQueryable<T> query, Expression<Func<T, TProperty>> path)
        {
            return Table;
        }

        public IDbContext Context
        {
            get
            {
                if (_dbContext == null)
                {
                    var ctx = new Mock<IDbContext>();
                    ctx.Setup(x => x.Set<T>()).Returns(_dbSet);
                    ctx.Setup(x => x.SaveChangesAsync()).ReturnsAsync(0);
                    ctx.Setup(x => x.ExecuteStoredProcedureList<T>(It.IsAny<string>(), It.IsAny<object[]>())).Returns(new List<T>());
                    ctx.Setup(x => x.GetModifiedProperties(It.IsAny<BaseEntity>())).Returns(new Dictionary<string, object>());
                    ctx.Setup(x => x.BeginTransaction(It.IsAny<IsolationLevel>())).Returns(Mock.Of<ITransaction>());

                    // Callers pass either T or BaseEntity as the generic argument.
                    ctx.Setup(x => x.ChangeState(It.IsAny<T>(), It.IsAny<EntityState>()))
                        .Callback<T, EntityState>(ChangeState);
                    ctx.Setup(x => x.ChangeState(It.IsAny<BaseEntity>(), It.IsAny<EntityState>()))
                        .Callback<BaseEntity, EntityState>((entity, state) => ChangeState(entity as T, state));

                    _dbContext = ctx.Object;
                }

                return _dbContext;
            }
        }

        private void ChangeState(T entity, EntityState state)
        {
            if (entity == null)
            {
                return;
            }

            if (state == EntityState.Deleted)
            {
                if (_dbSet.Data.Contains(entity))
                {
                    _dbSet.Remove(entity);
                }
            }
            else if (state == EntityState.Added)
            {
                if (!_dbSet.Data.Contains(entity))
                {
                    _dbSet.Add(entity);
                }
            }
        }

        public bool? AutoCommitEnabled { get; set; }
    }
}
