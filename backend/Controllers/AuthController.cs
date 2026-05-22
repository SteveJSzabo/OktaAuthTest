using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using OktaAuthTest.Api.Models;

namespace OktaAuthTest.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _configuration;

        public AuthController(ApplicationDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new { message = "Username and password are required." });
            }

            // Check if user already exists
            if (await _context.Users.AnyAsync(u => u.Username.ToLower() == request.Username.ToLower()))
            {
                return BadRequest(new { message = "Username is already taken." });
            }

            // Validate role
            string role = "User";
            if (!string.IsNullOrWhiteSpace(request.Role))
            {
                if (request.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase))
                {
                    role = "Admin";
                }
                else if (request.Role.Equals("User", StringComparison.OrdinalIgnoreCase))
                {
                    role = "User";
                }
                else
                {
                    return BadRequest(new { message = "Invalid role. Role must be either 'Admin' or 'User'." });
                }
            }

            // Hash password using BCrypt
            string passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);

            var user = new User
            {
                Username = request.Username,
                PasswordHash = passwordHash,
                Role = role
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            return Ok(new { message = "User registered successfully." });
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            Console.WriteLine($"[AUTH LOGIN] Attempt for username: '{request.Username}'");

            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            {
                Console.WriteLine("[AUTH LOGIN] Missing username or password.");
                return BadRequest(new { message = "Username and password are required." });
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == request.Username.ToLower());
            if (user == null)
            {
                Console.WriteLine($"[AUTH LOGIN] User '{request.Username}' not found in database.");
                return Unauthorized(new { message = "Invalid username or password." });
            }

            Console.WriteLine($"[AUTH LOGIN] User found. ID: {user.Id}, Role: {user.Role}");
            Console.WriteLine($"[AUTH LOGIN] Stored Hash: '{user.PasswordHash}'");
            
            // Check if password matches
            bool isVerifySuccess = false;
            try
            {
                isVerifySuccess = BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash);
                Console.WriteLine($"[AUTH LOGIN] BCrypt Verification result: {isVerifySuccess}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AUTH LOGIN] BCrypt Verification threw exception: {ex.Message}");
            }

            // Diagnostic runtime checks
            try
            {
                bool testVerifyWithSamePassword = BCrypt.Net.BCrypt.Verify("Password1!", user.PasswordHash);
                Console.WriteLine($"[AUTH LOGIN] Diagnostic verification of 'Password1!' against DB Hash: {testVerifyWithSamePassword}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AUTH LOGIN] Diagnostic verification threw exception: {ex.Message}");
            }

            if (!isVerifySuccess)
            {
                Console.WriteLine("[AUTH LOGIN] Verification failed. Returning 401 Unauthorized.");
                return Unauthorized(new { message = "Invalid username or password." });
            }

            Console.WriteLine("[AUTH LOGIN] Verification succeeded. Generating token...");
            string token = GenerateJwtToken(user);

            return Ok(new AuthResponse
            {
                Token = token,
                Username = user.Username,
                Role = user.Role
            });
        }

        private string GenerateJwtToken(User user)
        {
            var jwtKey = _configuration["Jwt:Key"] ?? "a_very_long_secret_key_that_is_at_least_32_chars_long_12345";
            var issuer = _configuration["Jwt:Issuer"] ?? "OktaAuthTestApi";
            var audience = _configuration["Jwt:Audience"] ?? "OktaAuthTestClient";
            var expireMinutesStr = _configuration["Jwt:ExpireMinutes"] ?? "60";
            double expireMinutes = double.TryParse(expireMinutesStr, out var val) ? val : 60;

            var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
            var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.Username),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.Role, user.Role)
            };

            var token = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(expireMinutes),
                signingCredentials: credentials);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        [HttpPost("mock-okta")]
        public IActionResult MockOktaLogin([FromBody] MockOktaRequest request)
        {
            Console.WriteLine($"[AUTH MOCK OKTA] Request for user: '{request.Username}', Role: '{request.Role}'");

            if (string.IsNullOrWhiteSpace(request.Username))
            {
                return BadRequest(new { message = "Username is required." });
            }

            string role = string.Equals(request.Role, "Admin", StringComparison.OrdinalIgnoreCase) ? "Admin" : "User";

            var jwtKey = _configuration["Jwt:Key"] ?? "a_very_long_secret_key_that_is_at_least_32_chars_long_12345";
            var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
            var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

            // Mock Okta token claims:
            // The role must be placed within the configured Okta claim type ("groups")
            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, request.Username),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim(ClaimTypes.Name, request.Username),
                new Claim("groups", role)
            };

            var token = new JwtSecurityToken(
                issuer: "https://mock-okta.local",
                audience: "OktaAuthTestClient",
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(60),
                signingCredentials: credentials);

            string tokenString = new JwtSecurityTokenHandler().WriteToken(token);

            return Ok(new AuthResponse
            {
                Token = tokenString,
                Username = request.Username,
                Role = role
            });
        }
    }

    public class MockOktaRequest
    {
        public string Username { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
    }

    public class RegisterRequest
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string? Role { get; set; }
    }

    public class LoginRequest
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    public class AuthResponse
    {
        public string Token { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
    }
}
