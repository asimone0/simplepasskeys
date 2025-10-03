using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SimplePasskeys.Models;

public class UserCredential
{
    [Key]
    public int Id { get; set; }
    
    // Foreign key to User
    public int UserId { get; set; }
    
    // FIDO2 Credential ID (raw credential ID)
    [Required]
    public byte[] CredentialId { get; set; } = Array.Empty<byte>();
    
    // FIDO2 Public Key (COSE format)
    [Required]
    public byte[] PublicKey { get; set; } = Array.Empty<byte>();
    
    // FIDO2 Signature Counter
    public uint SignatureCounter { get; set; }
    
    // Authenticator AAGUID
    public byte[]? AAGUID { get; set; }
    
    // User Agent string when credential was created
    [StringLength(500)]
    public string? UserAgent { get; set; }
    
    // Friendly name for the credential (optional)
    [StringLength(100)]
    public string? CredentialName { get; set; }
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastUsed { get; set; }
    
    // Navigation property
    [ForeignKey("UserId")]
    public virtual User User { get; set; } = null!;
}