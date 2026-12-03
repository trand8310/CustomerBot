using Abp.UI;
using CustomerBot.Authorization.Accounts;
using CustomerBot.Users;
using CustomerBot.Users.Dto;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using System.Threading.Tasks;
using Xunit;

namespace CustomerBot.Tests.Users;

public class UserAppService_Tests : CustomerBotTestBase
{
    private readonly IUserAppService _userAppService;

    public UserAppService_Tests()
    {
        _userAppService = Resolve<IUserAppService>();
    }

    [Fact]
    public async Task Ordinary_user_can_change_own_password_only_with_current_password()
    {
        await _userAppService.CreateAsync(new CreateUserDto
        {
            UserName = "ordinary", Name = "Ordinary", EmailAddress = "ordinary@example.com",
            IsActive = true, Password = "Original123"
        });
        LoginAsTenant("Default", "ordinary");
        var account = Resolve<IAccountAppService>();
        var input = new ChangePasswordDto { CurrentPassword = "Wrong123", NewPassword = "Updated123" };
        await Should.ThrowAsync<UserFriendlyException>(() => account.ChangePassword(input));
        input.CurrentPassword = "Original123";
        (await account.ChangePassword(input)).ShouldBeTrue();
        await Should.ThrowAsync<UserFriendlyException>(() => account.ChangePassword(input));
        input.CurrentPassword = "Updated123";
        input.NewPassword = "Another123";
        (await account.ChangePassword(input)).ShouldBeTrue();
    }

    [Fact]
    public async Task GetUsers_Test()
    {
        // Act
        var output = await _userAppService.GetAllAsync(new PagedUserResultRequestDto { MaxResultCount = 20, SkipCount = 0 });

        // Assert
        output.Items.Count.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task CreateUser_Test()
    {
        // Act
        await _userAppService.CreateAsync(
            new CreateUserDto
            {
                EmailAddress = "john@volosoft.com",
                IsActive = true,
                Name = "John Nash",
                Password = "123qwe",
                UserName = "john.nash"
            });

        await UsingDbContextAsync(async context =>
        {
            var johnNashUser = await context.Users.FirstOrDefaultAsync(u => u.UserName == "john.nash");
            johnNashUser.ShouldNotBeNull();
            johnNashUser.Name.ShouldBe("John Nash");
            johnNashUser.Surname.ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task Legacy_name_is_searchable_and_can_be_replaced_with_a_single_full_name()
    {
        await UsingDbContextAsync(async context =>
        {
            var admin = await context.Users.FirstAsync(user => user.UserName == "admin" && user.TenantId == AbpSession.TenantId);
            admin.Name = "小明";
            admin.Surname = "张";
        });

        var result = await _userAppService.GetAllAsync(new PagedUserResultRequestDto { Keyword = "张小明" });
        var user = result.Items.ShouldHaveSingleItem();
        user.Name.ShouldBe("张小明");
        user.FullName.ShouldBe("张小明");

        user.Name = "张明";
        var updated = await _userAppService.UpdateAsync(user);
        updated.FullName.ShouldBe("张明");
    }
}
