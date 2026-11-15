using CML.Context;
using CML.Models;
using CML.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CML.Services
{
    public class UserHierarchyService : IUserHierarchyService
    {
        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ILogger<UserHierarchyService> _logger;

        public UserHierarchyService(
            AppDbContext context,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            ILogger<UserHierarchyService> logger)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
            _logger = logger;
        }

        public async Task<List<string>> GetAllSubordinateUserIdsAsync(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
                return new List<string>();

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null)
                return new List<string>();

            // اکانت admin و نقش مدیر کل سرپرست تمامی اکانت‌های سامانه است
            var userRoles = await _userManager.GetRolesAsync(user);
            if (string.Equals(user.UserName, "admin", StringComparison.OrdinalIgnoreCase) ||
                userRoles.Contains("مدیر کل"))
            {
                return await _context.Users
                    .Where(u => u.IsActive && u.Id != user.Id)
                    .Select(u => u.Id)
                    .ToListAsync();
            }

            // گرفتن تمام نقش‌ها و نگاشت سلسله‌مراتب
            var allRoles = await _roleManager.Roles.ToListAsync();
            var adminRole = allRoles.FirstOrDefault(r => r.Name == "مدیر کل");
            var adminRoleId = adminRole?.Id;

            var roleHierarchies = await _context.RoleHierarchies.ToListAsync();
            var hierarchyDict = roleHierarchies.ToDictionary(rh => rh.RoleId, rh => rh.ParentRoleId);

            // ایجاد نگاشت والد -> فرزندان (نقش‌ها)
            // اگر نقشی در RoleHierarchy نبود یا ParentRoleId آن نال بود، زیرمجموعه "مدیر کل" است
            var parentToChildrenMap = new Dictionary<string, List<string>>();
            foreach (var role in allRoles)
            {
                if (role.Id == adminRoleId) continue; // مدیر کل راس است

                string parentId;
                if (hierarchyDict.TryGetValue(role.Id, out var pId) && !string.IsNullOrEmpty(pId))
                {
                    parentId = pId;
                }
                else
                {
                    parentId = adminRoleId ?? string.Empty;
                }

                if (!string.IsNullOrEmpty(parentId))
                {
                    if (!parentToChildrenMap.ContainsKey(parentId))
                        parentToChildrenMap[parentId] = new List<string>();

                    parentToChildrenMap[parentId].Add(role.Id);
                }
            }

            // پیدا کردن تمام نقش‌های فرزند و نوه‌ی نقش‌های این کاربر
            var userRoleIds = allRoles.Where(r => userRoles.Contains(r.Name!)).Select(r => r.Id).ToList();
            var subordinateRoleIds = new HashSet<string>();
            var queue = new Queue<string>(userRoleIds);

            while (queue.Count > 0)
            {
                var currentRoleId = queue.Dequeue();
                if (parentToChildrenMap.TryGetValue(currentRoleId, out var childRoleIds))
                {
                    foreach (var childId in childRoleIds)
                    {
                        if (subordinateRoleIds.Add(childId))
                        {
                            queue.Enqueue(childId);
                        }
                    }
                }
            }

            if (!subordinateRoleIds.Any())
                return new List<string>();

            // استخراج کاربران فعالی که در این نقش‌های زیرمجموعه عضو هستند
            var subordinateRoleNames = allRoles
                .Where(r => subordinateRoleIds.Contains(r.Id))
                .Select(r => r.Name!)
                .ToList();

            var subordinateUserIds = new HashSet<string>();
            foreach (var roleName in subordinateRoleNames)
            {
                var usersInRole = await _userManager.GetUsersInRoleAsync(roleName);
                foreach (var u in usersInRole)
                {
                    if (u.IsActive && u.Id != userId)
                    {
                        subordinateUserIds.Add(u.Id);
                    }
                }
            }

            return subordinateUserIds.ToList();
        }

        public async Task<List<RoleHierarchyNodeVM>> GetRoleHierarchyTreeAsync()
        {
            var allRoles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
            var adminRole = allRoles.FirstOrDefault(r => r.Name == "مدیر کل") ?? allRoles.FirstOrDefault();
            if (adminRole == null) return new List<RoleHierarchyNodeVM>();

            var roleHierarchies = await _context.RoleHierarchies.ToListAsync();
            var hierarchyDict = roleHierarchies.ToDictionary(rh => rh.RoleId, rh => rh.ParentRoleId);

            // واکشی کاربران برای هر نقش
            var roleUsersMap = new Dictionary<string, List<RoleMemberUserVM>>();
            foreach (var role in allRoles)
            {
                var users = await _userManager.GetUsersInRoleAsync(role.Name!);
                roleUsersMap[role.Id] = users
                    .Where(u => u.IsActive)
                    .Select(u => new RoleMemberUserVM
                    {
                        Id = u.Id,
                        FullName = $"{u.FirstName} {u.LastName}".Trim(),
                        UserName = u.UserName ?? string.Empty,
                        ProfilePicture = u.ProfilePicture,
                        Email = u.Email,
                        PhoneNumber = u.PhoneNumber
                    })
                    .OrderBy(u => u.FullName)
                    .ToList();
            }

            // ساخت نودها برای تمام نقش‌ها
            var nodeMap = allRoles.ToDictionary(
                r => r.Id,
                r => new RoleHierarchyNodeVM
                {
                    RoleId = r.Id,
                    RoleName = r.Name!,
                    Users = roleUsersMap.GetValueOrDefault(r.Id) ?? new List<RoleMemberUserVM>(),
                    Children = new List<RoleHierarchyNodeVM>()
                });

            // ساختار درختی: اتصال فرزندان به والد
            var rootNodes = new List<RoleHierarchyNodeVM>();

            foreach (var role in allRoles)
            {
                var node = nodeMap[role.Id];
                if (role.Id == adminRole.Id)
                {
                    rootNodes.Add(node);
                    continue;
                }

                string parentId;
                if (hierarchyDict.TryGetValue(role.Id, out var pId) && !string.IsNullOrEmpty(pId) && nodeMap.ContainsKey(pId))
                {
                    parentId = pId;
                }
                else
                {
                    // "اگر زیر مجموعه نقشی نبود زیر محموع مدیر هست"
                    parentId = adminRole.Id;
                }

                node.ParentRoleId = parentId;
                node.ParentRoleName = nodeMap.GetValueOrDefault(parentId)?.RoleName;

                if (nodeMap.TryGetValue(parentId, out var parentNode))
                {
                    parentNode.Children.Add(node);
                }
                else
                {
                    rootNodes.Add(node);
                }
            }

            return rootNodes;
        }

        public async Task<List<IdentityRole>> GetPotentialParentRolesAsync(string? roleId)
        {
            var allRoles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
            if (string.IsNullOrEmpty(roleId))
                return allRoles;

            // پیدا کردن تمام فرزندان برای جلوگیری از ایجاد حلقه دوره‌ای
            var roleHierarchies = await _context.RoleHierarchies.ToListAsync();
            var parentToChildren = new Dictionary<string, List<string>>();
            foreach (var rh in roleHierarchies)
            {
                if (!string.IsNullOrEmpty(rh.ParentRoleId))
                {
                    if (!parentToChildren.ContainsKey(rh.ParentRoleId))
                        parentToChildren[rh.ParentRoleId] = new List<string>();

                    parentToChildren[rh.ParentRoleId].Add(rh.RoleId);
                }
            }

            var excludedIds = new HashSet<string> { roleId };
            var queue = new Queue<string>();
            queue.Enqueue(roleId);
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                if (parentToChildren.TryGetValue(cur, out var children))
                {
                    foreach (var c in children)
                    {
                        if (excludedIds.Add(c))
                            queue.Enqueue(c);
                    }
                }
            }

            return allRoles.Where(r => !excludedIds.Contains(r.Id)).ToList();
        }

        public async Task<(bool Succeeded, string? ErrorMessage)> SetRoleParentAsync(string roleId, string? parentRoleId)
        {
            if (string.IsNullOrWhiteSpace(roleId))
                return (false, "شناسه نقش نامعتبر است.");

            var role = await _roleManager.FindByIdAsync(roleId);
            if (role == null)
                return (false, "نقش مورد نظر یافت نشد.");

            if (role.Name == "مدیر کل")
                return (false, "نقش مدیر کل راس سامانه است و نمی‌تواند زیرمجموعه نقش دیگری باشد.");

            if (!string.IsNullOrEmpty(parentRoleId))
            {
                if (roleId == parentRoleId)
                    return (false, "یک نقش نمی‌تواند زیرمجموعه خودش باشد.");

                var parentRole = await _roleManager.FindByIdAsync(parentRoleId);
                if (parentRole == null)
                    return (false, "نقش بالادست انتخاب شده یافت نشد.");

                // بررسی حلقه
                var potentialParents = await GetPotentialParentRolesAsync(roleId);
                if (!potentialParents.Any(r => r.Id == parentRoleId))
                    return (false, "انتخاب این نقش به عنوان بالادست به دلیل ایجاد رابطه دوره‌ای (حلقه) مجاز نیست.");
            }

            var existing = await _context.RoleHierarchies.FirstOrDefaultAsync(rh => rh.RoleId == roleId);
            if (existing != null)
            {
                existing.ParentRoleId = parentRoleId;
            }
            else
            {
                _context.RoleHierarchies.Add(new RoleHierarchy
                {
                    RoleId = roleId,
                    ParentRoleId = parentRoleId
                });
            }

            await _context.SaveChangesAsync();
            return (true, null);
        }

        public async Task<string?> GetRoleParentIdAsync(string roleId)
        {
            var rh = await _context.RoleHierarchies.FirstOrDefaultAsync(r => r.RoleId == roleId);
            return rh?.ParentRoleId;
        }
    }
}
