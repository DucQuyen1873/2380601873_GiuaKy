using Abp.Authorization;
using Abp.Authorization.Roles;
using Abp.Authorization.Users;
using Abp.MultiTenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Collections.Generic;
using System.Linq;
using TOEIC.Authorization;
using TOEIC.Authorization.Roles;
using TOEIC.Authorization.Users;

namespace TOEIC.EntityFrameworkCore.Seed.Tenants;

public class TenantRoleAndUserBuilder
{
    private readonly TOEICDbContext _context;
    private readonly int _tenantId;

    public TenantRoleAndUserBuilder(TOEICDbContext context, int tenantId)
    {
        _context = context;
        _tenantId = tenantId;
    }

    public void Create()
    {
        CreateRolesAndUsers();
    }

    private void CreateRolesAndUsers()
    {
        var hasher = new PasswordHasher<User>(new OptionsWrapper<PasswordHasherOptions>(new PasswordHasherOptions()));

        // 1. Admin role
        var adminRole = EnsureRole(StaticRoleNames.Tenants.Admin, "Quản trị viên", isStatic: true);
        GrantPermissions(adminRole.Id, PermissionFinder
            .GetAllPermissions(new TOEICAuthorizationProvider())
            .Where(p => p.MultiTenancySides.HasFlag(MultiTenancySides.Tenant))
            .Select(p => p.Name));

        // 2. Teacher role (Giảng viên)
        var teacherRole = EnsureRole(StaticRoleNames.Tenants.Teacher, "Giảng viên", isStatic: true);
        GrantPermissions(teacherRole.Id, new[]
        {
            PermissionNames.Pages_Exams,
            PermissionNames.Pages_Exams_Import,
            PermissionNames.Pages_Exams_Edit,
            PermissionNames.Pages_Exams_Publish,
            PermissionNames.Pages_Exams_Statistics,
            PermissionNames.Pages_Students
        });

        // 3. Student role (Sinh viên)
        var studentRole = EnsureRole(StaticRoleNames.Tenants.Student, "Sinh viên", isStatic: true);
        GrantPermissions(studentRole.Id, new[]
        {
            PermissionNames.Pages_StudentExam
        });

        // 4. Default Admin user (admin / 123qwe)
        EnsureUser(hasher, AbpUserBase.AdminUserName, "Admin", "System", "admin@toeic.edu.vn", "123qwe", null, adminRole.Id);

        // 5. Demo Teacher user (giangvien / 123456)
        EnsureUser(hasher, "giangvien", "Văn An", "Nguyễn", "giangvien@toeic.edu.vn", "123456", null, teacherRole.Id);

        // 6. Demo Student accounts (MSSV >= 10 digits, password = 1234)
        EnsureUser(hasher, "2380601873", "Đức Quyền", "Chu", "2380601873@student.toeic.edu.vn", "1234", "2380601873", studentRole.Id);
        EnsureUser(hasher, "2380601874", "Minh Khang", "Nguyễn", "2380601874@student.toeic.edu.vn", "1234", "2380601874", studentRole.Id);
        EnsureUser(hasher, "2380601875", "Thảo Vy", "Trần", "2380601875@student.toeic.edu.vn", "1234", "2380601875", studentRole.Id);
    }

    private Role EnsureRole(string name, string displayName, bool isStatic)
    {
        var role = _context.Roles.IgnoreQueryFilters()
            .FirstOrDefault(r => r.TenantId == _tenantId && r.Name == name);
        if (role == null)
        {
            role = _context.Roles.Add(new Role(_tenantId, name, displayName) { IsStatic = isStatic }).Entity;
            _context.SaveChanges();
        }
        return role;
    }

    private void GrantPermissions(int roleId, IEnumerable<string> permissionNames)
    {
        var granted = _context.Permissions.IgnoreQueryFilters()
            .OfType<RolePermissionSetting>()
            .Where(p => p.TenantId == _tenantId && p.RoleId == roleId)
            .Select(p => p.Name)
            .ToHashSet();

        var toAdd = permissionNames
            .Where(n => !granted.Contains(n))
            .Select(n => new RolePermissionSetting
            {
                TenantId = _tenantId,
                Name = n,
                IsGranted = true,
                RoleId = roleId
            })
            .ToList();

        if (toAdd.Any())
        {
            _context.Permissions.AddRange(toAdd);
            _context.SaveChanges();
        }
    }

    private void EnsureUser(
        PasswordHasher<User> hasher,
        string userName,
        string name,
        string surname,
        string email,
        string plainPassword,
        string studentCode,
        int roleId)
    {
        var user = _context.Users.IgnoreQueryFilters()
            .FirstOrDefault(u => u.TenantId == _tenantId && u.UserName == userName);
        if (user == null)
        {
            user = new User
            {
                TenantId = _tenantId,
                UserName = userName,
                Name = name,
                Surname = surname,
                EmailAddress = email,
                StudentCode = studentCode,
                IsEmailConfirmed = true,
                IsActive = true
            };
            user.Password = hasher.HashPassword(user, plainPassword);
            user.SetNormalizedNames();

            _context.Users.Add(user);
            _context.SaveChanges();

            _context.UserRoles.Add(new UserRole(_tenantId, user.Id, roleId));
            _context.SaveChanges();
        }
    }
}
