using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using SmartStore.Core;

namespace SmartStore.Tests
{
    /// <summary>
    /// An in-memory <see cref="DbSet{TEntity}"/> without a <see cref="DbContext"/>. Queries run with LINQ to Objects,
    /// including EF Core's async operators such as <c>ToListAsync</c>. Add, Attach and Remove return <c>null</c>,
    /// because an <see cref="EntityEntry{TEntity}"/> needs a change tracker; <see cref="DbSet{TEntity}.Local"/> is not supported.
    /// </summary>
    public class TestDbSet<TEntity> : DbSet<TEntity>, IQueryable<TEntity>, IAsyncEnumerable<TEntity>
        where TEntity : BaseEntity, new()
    {
        private readonly HashSet<TEntity> _data;
        private readonly IQueryable<TEntity> _query;

        public TestDbSet()
        {
            _data = new HashSet<TEntity>();
            _query = _data.AsQueryable();
        }

        /// <summary>
        /// The entities in the set.
        /// </summary>
        public ICollection<TEntity> Data => _data;

        public override IEntityType EntityType => null;

        public override EntityEntry<TEntity> Add(TEntity entity)
        {
            _data.Add(entity);
            return null;
        }

        public override EntityEntry<TEntity> Remove(TEntity entity)
        {
            _data.Remove(entity);
            return null;
        }

        public override void RemoveRange(IEnumerable<TEntity> entities)
        {
            entities.ToList().Each(x => Remove(x));
        }

        public override EntityEntry<TEntity> Attach(TEntity entity)
        {
            _data.Add(entity);
            return null;
        }

        public override TEntity Find(params object[] keyValues)
        {
            var id = (int)keyValues.Single();
            return _data.FirstOrDefault(b => b.Id == id);
        }

        public override ValueTask<TEntity> FindAsync(params object[] keyValues)
        {
            return new ValueTask<TEntity>(Find(keyValues));
        }

        public override ValueTask<TEntity> FindAsync(object[] keyValues, CancellationToken cancellationToken)
        {
            return new ValueTask<TEntity>(Find(keyValues));
        }

        public TEntity Create()
        {
            return new TEntity();
        }

        public TDerivedEntity Create<TDerivedEntity>() where TDerivedEntity : class, TEntity
        {
            return Activator.CreateInstance<TDerivedEntity>();
        }

        Type IQueryable.ElementType => _query.ElementType;

        Expression IQueryable.Expression => _query.Expression;

        IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<TEntity>(_query.Provider);

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return _data.GetEnumerator();
        }

        IEnumerator<TEntity> IEnumerable<TEntity>.GetEnumerator()
        {
            return _data.GetEnumerator();
        }

        IAsyncEnumerator<TEntity> IAsyncEnumerable<TEntity>.GetAsyncEnumerator(CancellationToken cancellationToken)
        {
            return new TestAsyncEnumerator<TEntity>(_data.GetEnumerator());
        }
    }

    internal class TestAsyncQueryProvider<TEntity> : IAsyncQueryProvider
    {
        private static readonly MethodInfo _executeMethod = typeof(IQueryProvider)
            .GetMethods()
            .Single(x => x.Name == nameof(IQueryProvider.Execute) && x.IsGenericMethod);

        private static readonly MethodInfo _fromResultMethod = typeof(Task).GetMethod(nameof(Task.FromResult));

        private readonly IQueryProvider _inner;

        internal TestAsyncQueryProvider(IQueryProvider inner)
        {
            _inner = inner;
        }

        public IQueryable CreateQuery(Expression expression)
        {
            return new TestAsyncEnumerable<TEntity>(expression);
        }

        public IQueryable<TElement> CreateQuery<TElement>(Expression expression)
        {
            return new TestAsyncEnumerable<TElement>(expression);
        }

        public object Execute(Expression expression)
        {
            return _inner.Execute(expression);
        }

        public TResult Execute<TResult>(Expression expression)
        {
            return _inner.Execute<TResult>(expression);
        }

        public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
        {
            // EF Core's async operators (FirstAsync, CountAsync, ...) ask for a Task<T>.
            var resultType = typeof(TResult).GetGenericArguments()[0];
            var result = _executeMethod.MakeGenericMethod(resultType).Invoke(this, new object[] { expression });

            return (TResult)_fromResultMethod.MakeGenericMethod(resultType).Invoke(null, new[] { result });
        }
    }

    internal class TestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
    {
        public TestAsyncEnumerable(IEnumerable<T> enumerable)
            : base(enumerable)
        { }

        public TestAsyncEnumerable(Expression expression)
            : base(expression)
        { }

        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
        {
            return new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
        }

        IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);
    }

    internal class TestAsyncEnumerator<T> : IAsyncEnumerator<T>
    {
        private readonly IEnumerator<T> _inner;

        public TestAsyncEnumerator(IEnumerator<T> inner)
        {
            _inner = inner;
        }

        public ValueTask DisposeAsync()
        {
            _inner.Dispose();
            return default;
        }

        public ValueTask<bool> MoveNextAsync()
        {
            return new ValueTask<bool>(_inner.MoveNext());
        }

        public T Current => _inner.Current;
    }
}
