using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using ShopSphere.API.Models;
using ShopSphere.API.DTOs.Auth;
using ShopSphere.API.Services;

namespace ShopSphere.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly UserManager<AppUser> _userManager;
    private readonly RoleManager<IdentityRole<int>> _roleManager;
    private readonly TokenService _tokenService;

    public AuthController(
        UserManager<AppUser> userManager,
        RoleManager<IdentityRole<int>> roleManager,
        TokenService tokenService)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _tokenService = tokenService;
    }

    // REGISTER
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var email = dto.Email.Trim().ToLowerInvariant();

        var existingUser = await _userManager.FindByEmailAsync(email);

        if (existingUser != null)
        {
            return BadRequest(new
            {
                message = "Email already registered."
            });
        }

        if (!await _roleManager.RoleExistsAsync("Customer"))
        {
            return StatusCode(500, new
            {
                message = "Customer role does not exist."
            });
        }

        var user = new AppUser
        {
            FullName = dto.FullName.Trim(),
            UserName = email,
            Email = email,
            CreatedAt = DateTime.UtcNow,
            EmailConfirmed = true
        };

        var result = await _userManager.CreateAsync(
            user,
            dto.Password
        );

        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                message = "Registration failed.",
                errors = result.Errors.Select(x => x.Description)
            });
        }

        var roleResult = await _userManager.AddToRoleAsync(
            user,
            "Customer"
        );

        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user);

            return StatusCode(500, new
            {
                message = "Could not assign Customer role.",
                errors = roleResult.Errors.Select(x => x.Description)
            });
        }

        return await CreateAuthResponse(user, "Registration successful.");
    }

    // LOGIN
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var email = dto.Email.Trim().ToLowerInvariant();

        var user = await _userManager.FindByEmailAsync(email);

        if (user == null)
        {
            return Unauthorized(new
            {
                message = "Account not found. Please register first."
            });
        }

        var passwordValid = await _userManager.CheckPasswordAsync(
            user,
            dto.Password
        );

        if (!passwordValid)
        {
            return Unauthorized(new
            {
                message = "Incorrect email or password."
            });
        }

        return await CreateAuthResponse(user, "Login successful.");
    }

    // CREATE TOKEN AND RESPONSE
    private async Task<IActionResult> CreateAuthResponse(
        AppUser user,
        string message)
    {
        var roles = await _userManager.GetRolesAsync(user);

        var token = await _tokenService.CreateToken(user);

        return Ok(new
        {
            message,
            token,
            user = new
            {
                user.Id,
                user.FullName,
                user.Email,
                role = roles.FirstOrDefault(),
                roles
            }
        });
    }
}