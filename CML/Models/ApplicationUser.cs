using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CML.Models
{
    public class ApplicationUser:IdentityUser
    {
        public required string FirstName { get; set; }
        public required string LastName { get; set; }
        public List<Letter>? Letters { get; set; }
    }

    public class ApplicationUserMapping : IEntityTypeConfiguration<ApplicationUser>
    {
        public void Configure(EntityTypeBuilder<ApplicationUser> builder)
        {
            builder.HasMany(x => x.Letters).WithMany(x => x.Users);
        }
    }
}
