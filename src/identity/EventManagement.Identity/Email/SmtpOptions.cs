using System.ComponentModel.DataAnnotations;

namespace EventManagement.Identity.Email;

/// <summary>Bound from <c>Email:Smtp</c>. Required outside Development (account confirmation, password reset).</summary>
public sealed class SmtpOptions
{
    public const string SectionName = "Email:Smtp";

    [Required]
    public string Host { get; init; } = string.Empty;

    [Range(1, 65535)]
    public int Port { get; init; } = 587;

    /// <summary>STARTTLS on submission port 587 (recommended). Set false only for port 465 implicit TLS.</summary>
    public bool UseStartTls { get; init; } = true;

    public string? UserName { get; init; }

    /// <summary>Supply from a secret store / environment variable (Email__Smtp__Password).</summary>
    public string? Password { get; init; }

    [Required, EmailAddress]
    public string FromAddress { get; init; } = string.Empty;

    public string FromName { get; init; } = "Event Management";
}
