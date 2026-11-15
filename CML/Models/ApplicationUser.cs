using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CML.Models
{
    public class ApplicationUser : IdentityUser
    {
        public required string FirstName { get; set; }
        public required string LastName { get; set; }
        public string? NationalCode { get; set; }
        public string? ProfilePicture { get; set; }
        public bool IsActive { get; set; } = true;
        public bool IsDeleted { get; set; } = false;
        public string? JobTitle { get; set; }
        public string? ManagerId { get; set; }
        public virtual ApplicationUser? Manager { get; set; }
        public virtual ICollection<ApplicationUser> Subordinates { get; set; } = new List<ApplicationUser>();
        public List<Letter>? Letters { get; set; }
        public ICollection<CreaterLetter> CreaterLetters { get; set; } = new List<CreaterLetter>();
    }

    public class ApplicationUserMapping : IEntityTypeConfiguration<ApplicationUser>
    {
        public void Configure(EntityTypeBuilder<ApplicationUser> builder)
        {
            builder.Property(u => u.NationalCode)
                .HasMaxLength(10);

            builder.Property(u => u.ProfilePicture)
                .HasMaxLength(500);

            builder.Property(u => u.JobTitle)
                .HasMaxLength(150);

            builder.Property(u => u.IsActive)
                .HasDefaultValue(true);

            builder.Property(u => u.IsDeleted)
                .HasDefaultValue(false);

            builder.HasOne(u => u.Manager)
                .WithMany(u => u.Subordinates)
                .HasForeignKey(u => u.ManagerId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasMany(x => x.Letters).WithMany(x => x.Users);

            builder.HasMany(u => u.CreaterLetters)
             .WithOne(c => c.User)
             .HasForeignKey(c => c.User_Id)
             .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
