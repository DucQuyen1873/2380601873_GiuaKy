using Abp.Authorization;
using Abp.Authorization.Users;
using Abp.Web.Models;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using TOEIC.Authentication.JwtBearer;
using TOEIC.Authorization;
using TOEIC.Authorization.Roles;
using TOEIC.Authorization.Users;
using TOEIC.Exams.Dto;

namespace TOEIC.Controllers
{
    [Route("api/student/auth")]
    [ApiController]
    [IgnoreAntiforgeryToken]
    [DontWrapResult]
    public class StudentAuthController : TOEICControllerBase
    {
        private readonly LogInManager _logInManager;
        private readonly UserManager _userManager;
        private readonly TokenAuthConfiguration _configuration;

        public StudentAuthController(
            LogInManager logInManager,
            UserManager userManager,
            TokenAuthConfiguration configuration)
        {
            _logInManager = logInManager;
            _userManager = userManager;
            _configuration = configuration;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] StudentLoginInput input)
        {
            var code = input?.StudentCode?.Trim();
            var password = input?.Password;

            if (string.IsNullOrWhiteSpace(code) || code.Length < 10)
            {
                return BadRequest(new { message = "Mã số sinh viên (MSSV) phải có tối thiểu 10 ký tự." });
            }
            if (string.IsNullOrWhiteSpace(password))
            {
                return BadRequest(new { message = "Vui lòng nhập mật khẩu." });
            }

            var loginResult = await _logInManager.LoginAsync(code, password, null);
            if (loginResult.Result != AbpLoginResultType.Success)
            {
                return Unauthorized(new { message = "Sai mã số sinh viên hoặc mật khẩu." });
            }

            // Strict Role Separation: Teacher / Admin CANNOT log in to the Student Mobile App!
            var isStudent = await _userManager.IsInRoleAsync(loginResult.User, StaticRoleNames.Tenants.Student);
            if (!isStudent)
            {
                return StatusCode(403, new { message = "Tài khoản Giảng viên/Quản trị không được phép đăng nhập ứng dụng Sinh viên." });
            }

            var accessToken = CreateAccessToken(CreateJwtClaims(loginResult.Identity, loginResult.User));

            return Ok(new StudentLoginResultDto
            {
                AccessToken = accessToken,
                ExpireInSeconds = (int)_configuration.Expiration.TotalSeconds,
                UserId = loginResult.User.Id,
                StudentCode = loginResult.User.StudentCode ?? loginResult.User.UserName,
                FullName = $"{loginResult.User.Surname} {loginResult.User.Name}".Trim()
            });
        }

        private string CreateAccessToken(IEnumerable<Claim> claims)
        {
            var now = DateTime.UtcNow;
            var jwt = new JwtSecurityToken(
                issuer: _configuration.Issuer,
                audience: _configuration.Audience,
                claims: claims,
                notBefore: now,
                expires: now.Add(_configuration.Expiration),
                signingCredentials: _configuration.SigningCredentials
            );
            return new JwtSecurityTokenHandler().WriteToken(jwt);
        }

        private static List<Claim> CreateJwtClaims(ClaimsIdentity identity, User user)
        {
            var claims = identity.Claims.ToList();
            var nameIdClaim = claims.First(c => c.Type == ClaimTypes.NameIdentifier);

            claims.AddRange(new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, nameIdClaim.Value),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim(JwtRegisteredClaimNames.Iat, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
                new Claim("student_code", user.StudentCode ?? user.UserName)
            });
            return claims;
        }
    }
}
