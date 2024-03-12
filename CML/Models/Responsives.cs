using CML.Models;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CML.Models
{
    [Table("Responsives", Schema = "public")]
    public class Responsives
    {
        [Key]
        public int Res_Id { get; set; }
        public required string User_Id { get; set;}
        public required string Res_Text { get; set; }
        public required int Letter_Id { get;set; }
        public Letter Letters { get; set; }
        public required string Res_Date { get; set; }
    }
}
public class ResponsivesMapping : IEntityTypeConfiguration<Responsives>
{
    public void Configure(EntityTypeBuilder<Responsives > builder)
    {
        builder.HasOne(a => a.Letters).WithMany(l => l.Responsives).HasForeignKey(x => x.Letter_Id);
    }
}
