using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using OktaAuthTest.Api.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();

// Configure EF Core with PostgreSQL
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") 
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString));

// Configure CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngular", policy =>
    {
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });
});

// Configure JWT Authentication
var jwtKey = builder.Configuration["Jwt:Key"] ?? "a_very_long_secret_key_that_is_at_least_32_chars_long_12345";
var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));

const string LocalScheme = "Local";
const string OktaScheme = "Okta";
const string MockOktaScheme = "MockOkta";
const string BearerScheme = "Bearer";

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = BearerScheme;
    options.DefaultChallengeScheme = BearerScheme;
})
.AddPolicyScheme(BearerScheme, BearerScheme, options =>
{
    options.ForwardDefaultSelector = context =>
    {
        string authorization = context.Request.Headers.Authorization.ToString();
        if (!string.IsNullOrEmpty(authorization) && authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            var token = authorization.Substring("Bearer ".Length).Trim();
            try
            {
                var handler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
                if (handler.CanReadToken(token))
                {
                    var jwtToken = handler.ReadJwtToken(token);
                    var issuer = jwtToken.Issuer;

                    // Check if it's Mock Okta
                    if (issuer.Equals("https://mock-okta.local", StringComparison.OrdinalIgnoreCase))
                    {
                        Console.WriteLine($"[AUTH POLICY] Routing to {MockOktaScheme} for issuer {issuer}");
                        return MockOktaScheme;
                    }

                    // Check if it's real Okta
                    var oktaAuthority = context.RequestServices.GetRequiredService<IConfiguration>()["Okta:Authority"];
                    if (!string.IsNullOrEmpty(oktaAuthority) && issuer.StartsWith(oktaAuthority, StringComparison.OrdinalIgnoreCase))
                    {
                        Console.WriteLine($"[AUTH POLICY] Routing to {OktaScheme} for issuer {issuer}");
                        return OktaScheme;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AUTH POLICY] Error parsing token: {ex.Message}");
            }
        }

        // Default to Local authentication
        return LocalScheme;
    };
})
.AddJwtBearer(LocalScheme, options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "OktaAuthTestApi",
        ValidAudience = builder.Configuration["Jwt:Audience"] ?? "OktaAuthTestClient",
        IssuerSigningKey = securityKey,
        ClockSkew = TimeSpan.Zero
    };
})
.AddJwtBearer(MockOktaScheme, options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = "https://mock-okta.local",
        ValidAudience = "OktaAuthTestClient",
        IssuerSigningKey = securityKey,
        ClockSkew = TimeSpan.Zero,
        RoleClaimType = "groups"
    };
})
.AddJwtBearer(OktaScheme, options =>
{
    options.Authority = builder.Configuration["Okta:Authority"];
    options.Audience = builder.Configuration["Okta:Audience"];
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        RoleClaimType = builder.Configuration["Okta:RoleClaimType"] ?? "groups"
    };
});

builder.Services.AddAuthorization();

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Automatically apply database migrations / ensure database is created and seeded
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        
        Console.WriteLine("[DB SETUP] Ensuring database is created...");
        context.Database.EnsureCreated();
        Console.WriteLine("[DB SETUP] Database ensured.");

        // Robust runtime seeding for Users
        int userCount = context.Users.Count();
        Console.WriteLine($"[DB SETUP] Current user count in database: {userCount}");
        if (userCount == 0)
        {
            Console.WriteLine("[DB SETUP] Seeding default users...");
            context.Users.AddRange(
                new User
                {
                    Username = "admin",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("Password1!"),
                    Role = "Admin"
                },
                new User
                {
                    Username = "user",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("Password1!"),
                    Role = "User"
                }
            );
            context.SaveChanges();
            Console.WriteLine("[DB SETUP] Default users seeded successfully.");
        }

        // Robust runtime seeding for Items
        int itemCount = context.Items.Count();
        Console.WriteLine($"[DB SETUP] Current item count in database: {itemCount}");
        if (itemCount == 0)
        {
            Console.WriteLine("[DB SETUP] Seeding default items...");
            context.Items.AddRange(
                new Item
                {
                    Name = "Developer Laptop",
                    Description = "16-inch display, 32GB RAM, 1TB SSD. Built for high performance.",
                    Price = 1899.99m,
                    CreatedAt = DateTime.UtcNow
                },
                new Item
                {
                    Name = "Ergonomic Office Chair",
                    Description = "Adjustable lumber support, 4D armrests, breathable mesh back.",
                    Price = 349.50m,
                    CreatedAt = DateTime.UtcNow
                },
                new Item
                {
                    Name = "Ultrawide Curved Monitor",
                    Description = "34-inch screen, 144Hz refresh rate, HDR support for multitasking.",
                    Price = 499.00m,
                    CreatedAt = DateTime.UtcNow
                },
                new Item
                {
                    Name = "Mechanical Keyboard",
                    Description = "Tenkeyless layout, hot-swappable tactile switches, RGB backlighting.",
                    Price = 129.99m,
                    CreatedAt = DateTime.UtcNow
                }
            );
            context.SaveChanges();
            Console.WriteLine("[DB SETUP] Default items seeded successfully.");
        }
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred while creating/seeding the database.");
        Console.WriteLine($"[DB SETUP] ERROR: {ex.Message}");
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseCors("AllowAngular");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
