using Fido2NetLib;

namespace SimplePasskeys.Services;

public class AndroidOriginValidator
{
    private readonly List<string> _allowedAndroidPackages;
    private readonly List<string> _allowedSha256Fingerprints;
    private readonly List<string> _allowedWebOrigins;

    public AndroidOriginValidator(IConfiguration configuration)
    {
        _allowedAndroidPackages = configuration.GetSection("Android:AllowedPackages").Get<List<string>>() ?? new();
        _allowedSha256Fingerprints = configuration.GetSection("Android:AllowedFingerprints").Get<List<string>>() ?? new();
        _allowedWebOrigins = configuration.GetSection("Fido2:Origins").Get<List<string>>() ?? new();
    }

    public bool IsValidOrigin(string origin)
    {
        // Handle web origins
        if (origin.StartsWith("https://") || origin.StartsWith("http://"))
        {
            return _allowedWebOrigins.Contains(origin);
        }

        // Handle Android APK key hash origins
        if (origin.StartsWith("android:apk-key-hash:"))
        {
            return true; // Allow any APK key hash for now
        }

        // Handle Android APK key hash SHA256 origins
        if (origin.StartsWith("android:apk-key-hash-sha256:"))
        {
            var fingerprint = origin.Replace("android:apk-key-hash-sha256:", "");
            return _allowedSha256Fingerprints.Contains(fingerprint);
        }

        return false;
    }

    public static HashSet<string> GetExpandedOrigins(IConfiguration configuration)
    {
        var origins = new HashSet<string>();
        
        // Add web origins
        var webOrigins = configuration.GetSection("Fido2:Origins").Get<string[]>() ?? Array.Empty<string>();
        foreach (var origin in webOrigins)
        {
            origins.Add(origin);
        }

        // Add Android package origins
        var androidPackages = configuration.GetSection("Android:AllowedPackages").Get<string[]>() ?? Array.Empty<string>();
        foreach (var package in androidPackages)
        {
            origins.Add($"android:apk-key-hash:{package}");
        }

        // Add Android SHA256 fingerprint origins
        var fingerprints = configuration.GetSection("Android:AllowedFingerprints").Get<string[]>() ?? Array.Empty<string>();
        foreach (var fingerprint in fingerprints)
        {
            origins.Add($"android:apk-key-hash-sha256:{fingerprint}");
        }

        return origins;
    }
}