using System.ComponentModel.DataAnnotations;

namespace CML.ViewModels
{
    public class RegisterVM
    {
        //[RegularExpression(@"^[a-zA-Z0-9_]+$", ErrorMessage = "  .نام کاربری فقط شامل حروف ،اعداد و _  می تواند باشد")]
        [Required(ErrorMessage = "نام کاربری الزامی است")]
        public required string Username { get; set; }
        //[RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d)[A-Za-z\d]{8,}$", ErrorMessage = " رمز عبور باید حداقل 8 کاراکتر و شامل یک عدد باشد")]
        [Required(ErrorMessage = "رمز عبور الزامی است")]
        public required string Password { get; set; }
        [Required(ErrorMessage = "نام الزامی است")]
        public required string FirstName { get; set; }
        [Required(ErrorMessage = "نام خانوادگی الزامی است")]
        public required string LastName { get; set; }
        [Required(ErrorMessage = "نقش الزامی است")]
        public required string RoleStr { get; set; } = "کاربر";
    }
}
