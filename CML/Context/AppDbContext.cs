using CML.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.Reflection;

namespace CML.Context
{
    public class AppDbContext: IdentityDbContext<ApplicationUser>
    {
        public virtual DbSet<Attach> attach { get; set; }
        public virtual DbSet<Letter> letter { get; set; }
        public virtual DbSet<TypeOfLetter> typeOfLetter { get; set; }
        public virtual DbSet<SeenLetter> seenLetter { get; set; }
        public virtual DbSet<CreaterLetter> createrLetter { get; set; }
        public virtual DbSet<Responsives> responsives { get; set; }
        public virtual DbSet<AppSetting> AppSettings { get; set; }
        public virtual DbSet<RoleHierarchy> RoleHierarchies { get; set; }

        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        { }
        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<ApplicationUser>().HasQueryFilter(u => !u.IsDeleted);
            builder.Entity<Letter>().HasQueryFilter(l => !l.IsDeleted);
            builder.Entity<Attach>().HasQueryFilter(a => !a.IsDeleted);

            builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
        }
    }
}
