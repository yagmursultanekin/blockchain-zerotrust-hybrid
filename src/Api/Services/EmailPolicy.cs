using System.Net.Mail;

namespace ZeroTrust.Api.Services;

/// <summary>Kabul edilen e-posta alan adı (appsettings: Auth:AllowedEmailDomain).</summary>
public class EmailPolicy
{
    public string Domain { get; }

    public EmailPolicy(IConfiguration config)
    {
        Domain = (config["Auth:AllowedEmailDomain"] ?? "nebula.com")
            .Trim().TrimStart('@').ToLowerInvariant();
    }

    public bool IsAllowed(string? email) => Check(email, Domain);

    /// <summary>Saf fonksiyon (xUnit ile test edilir). Karşılaştırma kültürden bağımsızdır (Ordinal).</summary>
    public static bool Check(string? email, string domain)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 256) return false;

        // "Ad <a@nebula.com>" gibi biçimleri reddetmek için adres, girdiyle birebir aynı olmalı
        if (!MailAddress.TryCreate(email, out var addr)
            || !string.Equals(addr.Address, email, StringComparison.OrdinalIgnoreCase))
            return false;

        var at = email.LastIndexOf('@');
        if (at <= 0) return false;

        // Tam eşleşme: alt alan adı (x@sub.nebula.com) ve benzer adlar (x@evil-nebula.com) kabul edilmez
        return string.Equals(email[(at + 1)..], domain, StringComparison.OrdinalIgnoreCase);
    }
}