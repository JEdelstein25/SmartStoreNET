using System;
using EfState = Microsoft.EntityFrameworkCore.EntityState;

namespace SmartStore.Core.Data
{
    /// <summary>
    /// Maps between SmartStore's <see cref="EntityState"/> and EF Core's <see cref="EfState"/>.
    /// The two enums have different numeric values, so never cast one to the other.
    /// </summary>
    public static class EntityStateExtensions
    {
        public static EntityState ToCoreState(this EfState state)
        {
            switch (state)
            {
                case EfState.Detached:
                    return EntityState.Detached;
                case EfState.Unchanged:
                    return EntityState.Unchanged;
                case EfState.Added:
                    return EntityState.Added;
                case EfState.Deleted:
                    return EntityState.Deleted;
                case EfState.Modified:
                    return EntityState.Modified;
                default:
                    throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown EF Core entity state.");
            }
        }

        public static EfState ToEfState(this EntityState state)
        {
            switch (state)
            {
                case EntityState.Detached:
                    return EfState.Detached;
                case EntityState.Unchanged:
                    return EfState.Unchanged;
                case EntityState.Added:
                    return EfState.Added;
                case EntityState.Deleted:
                    return EfState.Deleted;
                case EntityState.Modified:
                    return EfState.Modified;
                default:
                    throw new ArgumentOutOfRangeException(nameof(state), state, "Entity state must be exactly one known state.");
            }
        }
    }
}
