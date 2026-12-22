namespace TailorFolio.Application;

public interface IAccountMail
{
    Task SendAsync(string email, string action, string token, CancellationToken cancellation);
}
