using System.Net;
using System.Net.Mail;
using TailorFolio.Application;

namespace TailorFolio.Infrastructure;

public sealed class AccountMail(string host, int port, string from, string? user, string? password, string? pickup)
    : IAccountMail
{
    public async Task SendAsync(string email, string action, string token, CancellationToken cancellation)
    {
        using var client = new SmtpClient(host, port);
        if (pickup is not null)
        {
            if (OperatingSystem.IsWindows())
            {
                Directory.CreateDirectory(pickup);
            }
            else
            {
                Directory.CreateDirectory(pickup, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
            client.DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory;
            client.PickupDirectoryLocation = pickup;
        }
        else
        {
            client.EnableSsl = true;
            if (user is not null)
            {
                client.Credentials = new NetworkCredential(user, password);
            }
        }
        using var message = new MailMessage(from, email, $"TailorFolio {action}", $"Your single-use {action} code:\n{token}");
        await client.SendMailAsync(message, cancellation);
    }
}
