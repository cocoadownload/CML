using CML.Models;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CML.Models
{
    [Table("Attach", Schema = "public")]
    public class Attach
    {
        [Key]
        [Required]
        public int Attach_Id { get; set; }
        public required string Attach_Name { get; set; }
        public required string Attach_Type { get; set; }
        public int Letter_Id { get; set; }
        public Letter Letters { get; set; }
        public bool IsDeleted { get; set; } = false;
    }
}
public class AttachMapping : IEntityTypeConfiguration<Attach>
{
    public void Configure(EntityTypeBuilder<Attach> builder)
    {
        builder.HasOne(a => a.Letters).WithMany(l => l.Attachs).HasForeignKey(x=>x.Letter_Id);
    }
}