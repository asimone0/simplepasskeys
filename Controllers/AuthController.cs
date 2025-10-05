using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SimplePasskeys.Data;
using SimplePasskeys.Models;
using System.Text;
using System.Text.Json;
using Fido2NetLib;
using Fido2NetLib.Objects;
using System.Diagnostics;

namespace SimplePasskeys.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ILogger<AuthController> _logger;
    private readonly IMemoryCache _cache;
    private readonly IFido2 _fido2;

    public AuthController(AppDbContext context, ILogger<AuthController> logger, IMemoryCache cache, IFido2 fido2)
    {
        _context = context;
        _logger = logger;
        _cache = cache;
        _fido2 = fido2;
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

            // Create Fido2 user object
            var user = new Fido2User
            {
                DisplayName = request.DisplayName,
                Name = request.Username,
                Id = Encoding.UTF8.GetBytes(request.Username) // Use username as user ID for simplicity
            };

            // Get existing credentials to exclude (none for new user)
            var existingKeys = new List<PublicKeyCredentialDescriptor>();

            // Create credential creation options using Fido2 library
            var options = _fido2.RequestNewCredential(user, existingKeys, AuthenticatorSelection.Default, AttestationConveyancePreference.None);

            // Store options in cache for verification
            _cache.Set($"fido2.attestationOptions.{request.Username}", options.ToJson(), TimeSpan.FromMinutes(5));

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
        _logger.LogInformation("CompleteRegister request: {Request}", JsonSerializer.Serialize(request));
        try
        {
            // Get the stored options from cache  
            if (!_cache.TryGetValue($"fido2.attestationOptions.{request.Username}", out string? jsonOptions) || jsonOptions == null)
            {
                return BadRequest(new { error = "Challenge not found or expired" });
            }

            var options = CredentialCreateOptions.FromJson(jsonOptions);

            // Log the client data to see the origin
            try
            {
                var clientDataJson = Encoding.UTF8.GetString(Base64UrlDecode(request.ClientDataJSON));
                _logger.LogInformation("Client Data JSON: {ClientData}", clientDataJson);
                
                var clientData = JsonSerializer.Deserialize<JsonElement>(clientDataJson);
                if (clientData.TryGetProperty("origin", out var originElement))
                {
                    var origin = originElement.GetString();
                    _logger.LogInformation("Origin from client data: {Origin}", origin);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to parse client data for origin debugging");
            }

            // Create the attestation response object that Fido2 expects
            var attestationResponse = new AuthenticatorAttestationRawResponse
            {
                Type = PublicKeyCredentialType.PublicKey,
                Id = Base64UrlDecode(request.CredentialId),
                RawId = Base64UrlDecode(request.CredentialId),
                Response = new AuthenticatorAttestationRawResponse.ResponseData
                {
                    AttestationObject = Base64UrlDecode(request.AttestationObject),
                    ClientDataJson = Base64UrlDecode(request.ClientDataJSON)
                }
            };

            // Verify the attestation response using Fido2 library
            var success = await _fido2.MakeNewCredentialAsync(attestationResponse, options, async (args, cancellationToken) =>
            {
                // Callback to check if credential ID already exists
                var credentialIdBytes = args.CredentialId;
                var exists = await _context.UserCredentials
                    .AnyAsync(c => c.CredentialId.SequenceEqual(credentialIdBytes));
                return !exists;
            });

            if (success.Status != "ok")
            {
                return BadRequest(new { error = success.ErrorMessage });
            }

            // Create new user with validated credential
            var user = new User
            {
                Username = request.Username,
                DisplayName = options.User.DisplayName,
                UserHandle = options.User.Id
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            // Store the credential with real public key from Fido2 verification
            var userCredential = new UserCredential
            {
                UserId = user.Id,
                CredentialId = success.Result!.CredentialId,
                PublicKey = success.Result.PublicKey,
                SignatureCounter = success.Result.Counter,
                UserAgent = Request.Headers.UserAgent.ToString(),
                CredentialName = request.CredentialName ?? "Production Passkey"
            };

            _context.UserCredentials.Add(userCredential);
            await _context.SaveChangesAsync();

            // Clean up cache
            _cache.Remove($"fido2.attestationOptions.{request.Username}");

            return Ok(new { success = true, message = "Registration completed successfully with verified credentials" });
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
            List<PublicKeyCredentialDescriptor> allowCredentials = new();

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

                allowCredentials = user.Credentials.Select(c => new PublicKeyCredentialDescriptor(c.CredentialId)).ToList();
            }
            else
            {
                // Usernameless login - get all credentials
                var allCredentials = await _context.UserCredentials.ToListAsync();
                allowCredentials = allCredentials.Select(c => new PublicKeyCredentialDescriptor(c.CredentialId)).ToList();
            }

            // Create assertion options using Fido2 library
            var options = _fido2.GetAssertionOptions(
                allowCredentials, 
                UserVerificationRequirement.Required);

            // Store options in cache for verification (using a key we can retrieve later)
            var cacheKey = $"fido2.assertionOptions.{Guid.NewGuid()}";
            _cache.Set(cacheKey, options.ToJson(), TimeSpan.FromMinutes(5));
            
            // Return options with cache key for complete step
            return Ok(new { options = options, cacheKey = cacheKey });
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
            // Get the stored options from cache
            if (!_cache.TryGetValue(request.CacheKey, out string? jsonOptions) || jsonOptions == null)
            {
                return BadRequest(new { error = "Challenge not found or expired" });
            }

            var options = AssertionOptions.FromJson(jsonOptions);

            // Create the assertion response object that Fido2 expects
            var assertionResponse = new AuthenticatorAssertionRawResponse
            {
                Type = PublicKeyCredentialType.PublicKey,
                Id = Base64UrlDecode(request.CredentialId),
                RawId = Base64UrlDecode(request.CredentialId),
                Response = new AuthenticatorAssertionRawResponse.AssertionResponse
                {
                    AuthenticatorData = Base64UrlDecode(request.AuthenticatorData),
                    ClientDataJson = Base64UrlDecode(request.ClientDataJSON),
                    Signature = Base64UrlDecode(request.Signature)
                }
            };

            // Find the credential to get the stored public key
            var credentialIdBytes = Base64UrlDecode(request.CredentialId);
            var credential = await _context.UserCredentials
                .Include(c => c.User)
                .FirstOrDefaultAsync(c => c.CredentialId.SequenceEqual(credentialIdBytes));

            if (credential == null)
            {
                return BadRequest(new { error = "Credential not found" });
            }

            // Verify the assertion response using Fido2 library
            var success = await _fido2.MakeAssertionAsync(assertionResponse, options, credential.PublicKey, credential.SignatureCounter, async (args, cancellationToken) =>
            {
                // Callback to verify the credential exists and get counter
                var storedCredential = await _context.UserCredentials
                    .FirstOrDefaultAsync(c => c.CredentialId.SequenceEqual(args.CredentialId));
                return storedCredential != null;
            });

            if (success.Status != "ok")
            {
                return BadRequest(new { error = success.ErrorMessage });
            }

            // Update signature counter and last used
            credential.SignatureCounter = success.Counter;
            credential.LastUsed = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            // Clean up cache
            _cache.Remove(request.CacheKey);

            return Ok(new
            {
                success = true,
                message = "Login successful with verified signature",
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
    public string AttestationObject { get; set; } = string.Empty; // Base64 encoded attestation object
    public string ClientDataJSON { get; set; } = string.Empty; // Base64 encoded client data JSON
    public string? CredentialName { get; set; }
}

public class BeginLoginRequest
{
    public string? Username { get; set; } // Optional for usernameless login
}

public class CompleteLoginRequest
{
    public string CacheKey { get; set; } = string.Empty; // Cache key from begin request
    public string CredentialId { get; set; } = string.Empty; // Base64 encoded
    public string AuthenticatorData { get; set; } = string.Empty; // Base64 encoded
    public string ClientDataJSON { get; set; } = string.Empty; // Base64 encoded
    public string Signature { get; set; } = string.Empty; // Base64 encoded
}