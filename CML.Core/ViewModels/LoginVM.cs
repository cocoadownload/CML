using System.ComponentModel.DataAnnotations;

namespace CML.ViewModels
{
    public class LoginVM
    {
        [Required(ErrorMessage = "نام کاربری الزامی است")]
        public required string Username { get; set; }
        [Required(ErrorMessage = "رمز عبور الزامی است")]
        public required string Password { get; set; }
    }
}
