using Abp.Application.Navigation;
using Abp.Authorization;
using Abp.Localization;
using TOEIC.Authorization;

namespace TOEIC.Web.Startup;

public class TOEICNavigationProvider : NavigationProvider
{
    public override void SetNavigation(INavigationProviderContext context)
    {
        context.Manager.MainMenu
            .AddItem(
                new MenuItemDefinition(
                    PageNames.Exams,
                    new FixedLocalizableString("Quản lý Đề thi"),
                    url: "Exams",
                    icon: "fas fa-file-alt",
                    permissionDependency: new SimplePermissionDependency(PermissionNames.Pages_Exams)
                )
            )
            .AddItem(
                new MenuItemDefinition(
                    PageNames.ExamImport,
                    new FixedLocalizableString("Import đề từ Word"),
                    url: "Exams/Import",
                    icon: "fas fa-file-upload",
                    permissionDependency: new SimplePermissionDependency(PermissionNames.Pages_Exams)
                )
            )
            .AddItem(
                new MenuItemDefinition(
                    PageNames.ExamStatistics,
                    new FixedLocalizableString("Thống kê & Phân tích"),
                    url: "Exams/Statistics",
                    icon: "fas fa-chart-bar",
                    permissionDependency: new SimplePermissionDependency(PermissionNames.Pages_Exams)
                )
            )
            .AddItem(
                new MenuItemDefinition(
                    PageNames.Students,
                    new FixedLocalizableString("Tài khoản Sinh viên"),
                    url: "Exams/Students",
                    icon: "fas fa-user-graduate",
                    permissionDependency: new SimplePermissionDependency(PermissionNames.Pages_Exams)
                )
            )
            .AddItem(
                new MenuItemDefinition(
                    PageNames.Users,
                    L("Users"),
                    url: "Users",
                    icon: "fas fa-users",
                    permissionDependency: new SimplePermissionDependency(PermissionNames.Pages_Users)
                )
            )
            .AddItem(
                new MenuItemDefinition(
                    PageNames.Roles,
                    L("Roles"),
                    url: "Roles",
                    icon: "fas fa-theater-masks",
                    permissionDependency: new SimplePermissionDependency(PermissionNames.Pages_Roles)
                )
            );
    }

    private static ILocalizableString L(string name)
    {
        return new LocalizableString(name, TOEICConsts.LocalizationSourceName);
    }
}
