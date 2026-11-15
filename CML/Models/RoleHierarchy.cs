using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CML.Models
{
    [Table("RoleHierarchy", Schema = "public")]
    public class RoleHierarchy
    {
        [Key]
        public required string RoleId { get; set; }

        public string? ParentRoleId { get; set; }
    }
}
