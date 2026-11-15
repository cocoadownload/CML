using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CML.Models
{
    [Table("Letter", Schema = "public")]
    public class Letter
    {
        [Key]
        public required int Letter_Id { get; set; }
        public string? Letter_Num { get; set; }
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy/MM/dd}", ApplyFormatInEditMode = true)]
        [Column("Letter_Date")]
        public DateTime? Letter_Date { get; set; }
        [NotMapped]
        public string Persian_Date { get { return Letter_Date!.Value.GetPersianDate(); }}
        public string? Receiver { get; set; }
        public required string Letter_Title { get; set; }
        public string? Refrence { get; set; }
        public string? Description { get; set; }
        public string? Sender { get; set; }
        public  string? Send_Receive { get; set; }
        public required int Type_Id { get; set; }
        public string? Desc_Assign {  get; set; }
        public List<ApplicationUser> Users { get; set; }
        public List<Attach> Attachs { get; set; }
        public CreaterLetter CreaterLetter { get; set; }

        public List<Responsives> Responsives { get; set; }
        public bool IsDeleted { get; set; } = false;
        public Letter()
        {
            Users = new List<ApplicationUser>();
            Attachs = new List<Attach>();
        }
    }

    public class LetterMapping : IEntityTypeConfiguration<Letter>
    {
        public void Configure(EntityTypeBuilder<Letter> builder)
        {
            builder.HasMany(x => x.Users).WithMany(x => x.Letters);
            builder.HasMany(y => y.Attachs).WithOne(y => y.Letters).HasForeignKey(x => x.Letter_Id);
            builder.HasOne(l => l.CreaterLetter)
            .WithOne(c => c.Letter)
            .HasForeignKey<CreaterLetter>(c => c.Letter_Id)
            .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
