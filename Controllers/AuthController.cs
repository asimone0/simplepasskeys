using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimplePasskeys.Data;
using SimplePasskeys.Models;
using System.Text;
using System.Text.Json;

namespace SimplePasskeys.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ILogger<AuthController> _logger;

    public AuthController(AppDbContext context, ILogger<AuthController> logger)
    {
        _context = context;
        _logger = logger;
    }

    // Helper method to decode Base64URL (used by WebAuthn)
    private static byte[] Base64UrlDecode(string input)
    {
        var base64 = input.Replace('-', '+').Replace('_', '/');
        switch (base64.Length % 4)
        {
            case 2: base64 += "=="; break;
            case 3: base64 += "="; break;
        }
        return Convert.FromBase64String(base64);
    }

    // Helper method to encode Base64URL (used by WebAuthn)
    private static string Base64UrlEncode(byte[] input)
    {
        return Convert.ToBase64String(input).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    [HttpPost("register/begin")]
    public async Task<IActionResult> BeginRegister([FromBody] BeginRegisterRequest request)
    {
        try
        {
            // Check if user already exists
            var existingUser = await _context.Users
                .FirstOrDefaultAsync(u => u.Username == request.Username);
            
            if (existingUser != null)
            {
                return BadRequest(new { error = "User already exists" });
            }

            // Generate user handle (unique identifier for the user)
            var userHandle = new byte[32];
            Random.Shared.NextBytes(userHandle);
            
            // Generate challenge
            var challenge = new byte[32];
            Random.Shared.NextBytes(challenge);

            // Create WebAuthn credential creation options manually
            var options = new
            {
                rp = new { name = "Simple Passkeys Demo", id = "localhost" },
                user = new
                {
                    id = Convert.ToBase64String(userHandle).TrimEnd('=').Replace('+', '-').Replace('/', '_'),
                    name = request.Username,
                    displayName = request.DisplayName
                },
                challenge = Base64UrlEncode(challenge),
                pubKeyCredParams = new[]
                {
                    new { alg = -7, type = "public-key" }, // ES256
                    new { alg = -257, type = "public-key" } // RS256
                },
                timeout = 60000,
                attestation = "none",
                authenticatorSelection = new
                {
                    authenticatorAttachment = "platform",
                    userVerification = "required",
                    requireResidentKey = true
                },
                excludeCredentials = new object[0]
            };

            // Store the challenge and user info in session
            var sessionData = new
            {
                Challenge = challenge,
                UserHandle = userHandle,
                Username = request.Username,
                DisplayName = request.DisplayName
            };
            
            HttpContext.Session.SetString($"fido2.attestationOptions.{request.Username}", 
                JsonSerializer.Serialize(sessionData));

            return Ok(options);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in BeginRegister");
            return StatusCode(500, new { error = "Internal server error" });
        }
    }

    [HttpPost("register/complete")]
    public async Task<IActionResult> CompleteRegister([FromBody] CompleteRegisterRequest request)
    {
        try
        {
            // Get the challenge from session
            var sessionJson = HttpContext.Session.GetString($"fido2.attestationOptions.{request.Username}");
            if (string.IsNullOrEmpty(sessionJson))
            {
                return BadRequest(new { error = "Challenge not found or expired" });
            }

            var sessionData = JsonSerializer.Deserialize<JsonElement>(sessionJson);

            // In a real implementation, you would verify the attestation response here
            // For this demo, we'll simulate successful verification
            
            // Create new user
            var user = new User
            {
                Username = request.Username,
                DisplayName = sessionData.GetProperty("DisplayName").GetString() ?? request.Username,
                UserHandle = sessionData.GetProperty("UserHandle").GetBytesFromBase64()
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            _logger.LogInformation("credentialIds: {CredentialId}", request.CredentialId);
            _logger.LogInformation("publicKeys: {PublicKey}", request.PublicKey);

            // Store the credential (simplified)
            var userCredential = new UserCredential
            {
                UserId = user.Id,
                CredentialId = Base64UrlDecode(request.CredentialId),
                PublicKey = Convert.FromBase64String(request.PublicKey),
                SignatureCounter = 0,
                UserAgent = Request.Headers.UserAgent.ToString(),
                CredentialName = request.CredentialName ?? "Demo Passkey"
            };

            _context.UserCredentials.Add(userCredential);
            await _context.SaveChangesAsync();

            // Clean up session
            HttpContext.Session.Remove($"fido2.attestationOptions.{request.Username}");

            return Ok(new { success = true, message = "Registration completed successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in CompleteRegister");
            return StatusCode(500, new { error = "Internal server error" });
        }
    }

    [HttpPost("login/begin")]
    public async Task<IActionResult> BeginLogin([FromBody] BeginLoginRequest request)
    {
        try
        {
            List<object> allowCredentials = new();

            if (!string.IsNullOrEmpty(request.Username))
            {
                // Username-based login
                var user = await _context.Users
                    .Include(u => u.Credentials)
                    .FirstOrDefaultAsync(u => u.Username == request.Username);

                if (user == null)
                {
                    return BadRequest(new { error = "User not found" });
                }

                allowCredentials = user.Credentials.Select(c => new
                {
                    id = Base64UrlEncode(c.CredentialId),
                    type = "public-key"
                }).Cast<object>().ToList();
            }
            else
            {
                // Usernameless login - get all credentials
                var allCredentials = await _context.UserCredentials.ToListAsync();
                allowCredentials = allCredentials.Select(c => new
                {
                    id = Base64UrlEncode(c.CredentialId),
                    type = "public-key"
                }).Cast<object>().ToList();
            }

            // Generate challenge
            var challenge = new byte[32];
            Random.Shared.NextBytes(challenge);

            var options = new
            {
                challenge = Base64UrlEncode(challenge),
                timeout = 60000,
                rpId = "localhost",
                allowCredentials = allowCredentials,
                userVerification = "required"
            };

            // Store the challenge in session
            var key = string.IsNullOrEmpty(request.Username) 
                ? $"fido2.assertionOptions.usernameless.{Guid.NewGuid()}"
                : $"fido2.assertionOptions.{request.Username}";
            
            HttpContext.Session.SetString(key, JsonSerializer.Serialize(new { Challenge = challenge }));
            
            return Ok(new { options, challengeKey = key });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in BeginLogin");
            return StatusCode(500, new { error = "Internal server error" });
        }
    }

    [HttpPost("login/complete")]
    public async Task<IActionResult> CompleteLogin([FromBody] CompleteLoginRequest request)
    {
        try
        {
            // Get the challenge from session
            var challengeKey = request.ChallengeKey ?? $"fido2.assertionOptions.{request.Username}";
            var challengeJson = HttpContext.Session.GetString(challengeKey);
            
            if (string.IsNullOrEmpty(challengeJson))
            {
                return BadRequest(new { error = "Challenge not found or expired" });
            }

            // Find the credential by converting the ID to byte array
            var credentialIdBytes = Base64UrlDecode(request.CredentialId);
            var credential = await _context.UserCredentials
                .Include(c => c.User)
                .FirstOrDefaultAsync(c => c.CredentialId.SequenceEqual(credentialIdBytes));

            if (credential == null)
            {
                return BadRequest(new { error = "Credential not found" });
            }

            // In a real implementation, you would verify the assertion response here
            // For this demo, we'll simulate successful verification

            // Update last used
            credential.LastUsed = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            // Clean up session
            HttpContext.Session.Remove(challengeKey);

            return Ok(new 
            { 
                success = true, 
                message = "Login successful",
                user = new
                {
                    username = credential.User.Username,
                    displayName = credential.User.DisplayName
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in CompleteLogin");
            return StatusCode(500, new { error = "Internal server error" });
        }
    }

    [HttpGet("users")]
    public async Task<IActionResult> GetUsers()
    {
        var users = await _context.Users
            .Include(u => u.Credentials)
            .Select(u => new
            {
                u.Id,
                u.Username,
                u.DisplayName,
                u.CreatedAt,
                CredentialsCount = u.Credentials.Count
            })
            .ToListAsync();

        return Ok(users);
    }
}

// Simplified Request/Response DTOs
public class BeginRegisterRequest
{
    public string Username { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
}

public class CompleteRegisterRequest
{
    public string Username { get; set; } = string.Empty;
    public string CredentialId { get; set; } = string.Empty; // Base64 encoded
    public string PublicKey { get; set; } = string.Empty; // Base64 encoded
    public string? CredentialName { get; set; }
}

public class BeginLoginRequest
{
    public string? Username { get; set; } // Optional for usernameless login
}

public class CompleteLoginRequest
{
    public string? Username { get; set; } // Optional for usernameless login
    public string? ChallengeKey { get; set; } // For usernameless login
    public string CredentialId { get; set; } = string.Empty; // Base64 encoded
}