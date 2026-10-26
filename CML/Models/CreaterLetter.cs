using CML.Models;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CML.Models
{
    [Table("CreaterLetter", Schema = "public")]
    public class CreaterLetter
    {
        [Key]
        public int Id { get; set; }
        [Required]  
        public string User_Id { get; set; }
        public ApplicationUser? User { get; set; }
        [Required]
        public int Letter_Id { get; set; }
        public Letter Letter { get; set; }
    }

    public class CreaterLetterConfiguration : IEntityTypeConfiguration<CreaterLetter>
    {
        public void Configure(EntityTypeBuilder<CreaterLetter> builder)
        {
            builder.HasOne(c => c.User)
                .WithMany(u => u.CreaterLetters)
                .HasForeignKey(c => c.User_Id)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(c => c.Letter)
                .WithOne(l => l.CreaterLetter)
                .HasForeignKey<CreaterLetter>(c => c.Letter_Id)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
