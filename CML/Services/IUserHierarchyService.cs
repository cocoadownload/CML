using CML.Models;
using CML.ViewModels;
using Microsoft.AspNetCore.Identity;

namespace CML.Services
{
    public interface IUserHierarchyService
    {
        /// <summary>
        /// شناسه‌های تمام کاربران زیرمجموعه سازمانی بر اساس سلسله‌مراتب نقش‌ها را برمی‌گرداند.
        /// </summary>
        Task<List<string>> GetAllSubordinateUserIdsAsync(string userId);

        /// <summary>
        /// درخت کامل سلسله‌مراتب سازمانی را بر اساس نقش‌ها و اعضای آن‌ها برمی‌گرداند.
        /// </summary>
        Task<List<RoleHierarchyNodeVM>> GetRoleHierarchyTreeAsync();

        /// <summary>
        /// نقش‌های مجاز برای انتخاب به عنوان نقش بالادست (مافوق) را برمی‌گرداند (نقش جاری و زیرمجموعه‌های آن فیلتر می‌شوند).
        /// </summary>
        Task<List<IdentityRole>> GetPotentialParentRolesAsync(string? roleId);

        /// <summary>
        /// انتساب یا به‌روزرسانی نقش بالادست (مافوق) برای یک نقش.
        /// </summary>
        Task<(bool Succeeded, string? ErrorMessage)> SetRoleParentAsync(string roleId, string? parentRoleId);

        /// <summary>
        /// شناسه نقش بالادست یک نقش را برمی‌گرداند.
        /// </summary>
        Task<string?> GetRoleParentIdAsync(string roleId);
    }
}
