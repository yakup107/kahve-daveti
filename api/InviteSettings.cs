using System.Security.Cryptography;
using MimeKit;

sealed record InviteSettings(
    string ConnectionString, byte[] TokenHash, string FrontendOrigin,
    string SmtpHost, int SmtpPort, string SmtpUser, string SmtpPassword,
    MailboxAddress From, MailboxAddress To)
{
    public static InviteSettings? Load(IConfiguration config)
    {
        var connectionString = config.GetConnectionString("CoffeeInvite");
        var origin = config["Invitation:FrontendOrigin"];
        var host = config["Smtp:Host"];
        var user = config["Smtp:User"];
        var password = config["Smtp:Password"];
        if (string.IsNullOrWhiteSpace(connectionString) && string.IsNullOrWhiteSpace(config["Invitation:Token"]))
            return null;

        if (string.IsNullOrWhiteSpace(connectionString) ||
            !TryHashToken(config["Invitation:Token"], out var hash) ||
            !Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            origin != uri.GetLeftPart(UriPartial.Authority) ||
            string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(password) ||
            !int.TryParse(config["Smtp:Port"], out var port) || port is not (465 or 587) ||
            !MailboxAddress.TryParse(config["Smtp:From"], out var from) ||
            !MailboxAddress.TryParse(config["Smtp:To"], out var to))
            throw new InvalidOperationException("Yapılandırma eksik veya geçersiz. README içindeki ayarları kontrol edin.");

        return new(connectionString, hash, origin, host, port, user, password, from, to);
    }

    public static bool TryHashToken(string? token, out byte[] hash)
    {
        hash = [];
        if (token?.Length != 64 || token.Any(character => !char.IsAsciiHexDigitLower(character))) return false;
        hash = SHA256.HashData(Convert.FromHexString(token));
        return true;
    }
}
