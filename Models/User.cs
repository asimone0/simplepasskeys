using System.ComponentModel.DataAnnotations;

namespace SimplePasskeys.Models;

public class User
{
    [Key]
    public int Id { get; set; }
    
    [Required]
    [StringLength(100)]
    public string Username { get; set; } = string.Empty;
    
    [Required]
    [StringLength(100)]
    public string DisplayName { get; set; } = string.Empty;
    
    // FIDO2 User Handle - unique identifier for the user in the context of the authenticator
    [Required]
    public byte[] UserHandle { get; set; } = Array.Empty<byte>();
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    // Navigation property for user's registered passkeys
    public virtual ICollection<UserCredential> Credentials { get; set; } = new List<UserCredential>();
}