using Abp.Authorization;
using Abp.UI;
using Abp.Authorization.Users;
using CustomerBot.Authentication.Captcha;
using CustomerBot.Configuration;
using Abp.MultiTenancy;
using Abp.Runtime.Security;
using CustomerBot.Authentication.JwtBearer;
using CustomerBot.Authorization;
using CustomerBot.Authorization.Users;
using CustomerBot.Models.TokenAuth;
using CustomerBot.MultiTenancy;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace CustomerBot.Controllers
{
    [Route("api/[controller]/[action]")]
    public class TokenAuthController : CustomerBotControllerBase
    {
        private readonly LogInManager _logInManager;
        private readonly ILoginCaptchaStore _captchaStore;
        private readonly ITenantCache _tenantCache;
        private readonly AbpLoginResultTypeHelper _abpLoginResultTypeHelper;
        private readonly TokenAuthConfiguration _configuration;

        public TokenAuthController(
            ILoginCaptchaStore captchaStore,
            LogInManager logInManager,
            ITenantCache tenantCache,
            AbpLoginResultTypeHelper abpLoginResultTypeHelper,
            TokenAuthConfiguration configuration)
        {
            _logInManager = logInManager;
            _captchaStore = captchaStore;
            _tenantCache = tenantCache;
            _abpLoginResultTypeHelper = abpLoginResultTypeHelper;
            _configuration = configuration;
        }

        [HttpPost]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("login-captcha")]
        public async Task<object> GetLoginCaptcha([FromBody] LoginCaptchaInput input)
        {
            var clientId = input.ClientId;
            if (clientId == Guid.Empty) throw new UserFriendlyException(L("InvalidCaptcha"));
            if (await LoginCaptchaMode.GetAsync(SettingManager) == "disabled")
                return new { enabled = false };
            var captcha = new LoginCaptcha(_captchaStore, AbpSession.TenantId, clientId);
            return new { enabled = true, image = Convert.ToBase64String(await captcha.IssueAsync()) };
        }

        [HttpPost]
        public async Task<AuthenticateResultModel> Authenticate([FromBody] AuthenticateModel model)
        {
            var mode = await LoginCaptchaMode.GetAsync(SettingManager);
            var captcha = new LoginCaptcha(_captchaStore, AbpSession.TenantId, model.CaptchaClientId);
            var attempt = await captcha.BeginAsync(mode, model.UserNameOrEmailAddress, model.CaptchaCode);
            if (attempt == LoginCaptcha.RequiredError || attempt == LoginCaptcha.InvalidError)
                throw new UserFriendlyException(attempt, L(attempt == LoginCaptcha.RequiredError ? "CaptchaRequired" : "InvalidCaptcha"));

            var loginResult = await GetLoginResultAsync(
                model.UserNameOrEmailAddress,
                model.Password,
                GetTenancyNameOrNull(),
                attempt == 2
            );

            await captcha.SucceededAsync(model.UserNameOrEmailAddress);
            var accessToken = CreateAccessToken(CreateJwtClaims(loginResult.Identity));

            return new AuthenticateResultModel
            {
                AccessToken = accessToken,
                EncryptedAccessToken = GetEncryptedAccessToken(accessToken),
                ExpireInSeconds = (int)_configuration.Expiration.TotalSeconds,
                UserId = loginResult.User.Id
            };
        }

        private string GetTenancyNameOrNull()
        {
            if (!AbpSession.TenantId.HasValue)
            {
                return null;
            }

            return _tenantCache.GetOrNull(AbpSession.TenantId.Value)?.TenancyName
                ?? throw new UserFriendlyException(L("LoginFailed"), L("InvalidUserNameOrPassword"));
        }

        private async Task<AbpLoginResult<Tenant, User>> GetLoginResultAsync(string usernameOrEmailAddress, string password, string tenancyName, bool requireCaptcha)
        {
            var loginResult = await _logInManager.LoginAsync(usernameOrEmailAddress, password, tenancyName);

            switch (loginResult.Result)
            {
                case AbpLoginResultType.Success:
                    return loginResult;
                default:
                    var error = _abpLoginResultTypeHelper.CreateExceptionForFailedLoginAttempt(loginResult.Result, usernameOrEmailAddress, tenancyName);
                    if (requireCaptcha && error is UserFriendlyException loginError)
                        throw new UserFriendlyException(LoginCaptcha.RequiredError, loginError.Message, loginError.Details);
                    throw error;
            }
        }

        private string CreateAccessToken(IEnumerable<Claim> claims, TimeSpan? expiration = null)
        {
            var now = DateTime.UtcNow;

            var jwtSecurityToken = new JwtSecurityToken(
                issuer: _configuration.Issuer,
                audience: _configuration.Audience,
                claims: claims,
                notBefore: now,
                expires: now.Add(expiration ?? _configuration.Expiration),
                signingCredentials: _configuration.SigningCredentials
            );

            return new JwtSecurityTokenHandler().WriteToken(jwtSecurityToken);
        }

        private static List<Claim> CreateJwtClaims(ClaimsIdentity identity)
        {
            var claims = identity.Claims.ToList();
            var nameIdClaim = claims.First(c => c.Type == ClaimTypes.NameIdentifier);

            // Specifically add the jti (random nonce), iat (issued timestamp), and sub (subject/user) claims.
            claims.AddRange(new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, nameIdClaim.Value),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim(JwtRegisteredClaimNames.Iat, DateTimeOffset.Now.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)
            });

            return claims;
        }

        private string GetEncryptedAccessToken(string accessToken)
        {
            return SimpleStringCipher.Instance.Encrypt(accessToken);
        }
    }
}
