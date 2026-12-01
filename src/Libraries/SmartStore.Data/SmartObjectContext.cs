using Microsoft.EntityFrameworkCore;
using SmartStore.Core.Domain.Cms;

namespace SmartStore.Data
{
    public class SmartObjectContext : ObjectContextBase
    {
        public SmartObjectContext(DbContextOptions<SmartObjectContext> options)
            : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Every IEntityTypeConfiguration<T> in Mapping/.
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(SmartObjectContext).Assembly);

            // Mapped by data annotations only.
            modelBuilder.Entity<MenuRecord>();
            modelBuilder.Entity<MenuItemRecord>();

            base.OnModelCreating(modelBuilder);
        }
    }
}
