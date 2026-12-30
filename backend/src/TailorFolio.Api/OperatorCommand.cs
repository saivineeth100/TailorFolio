using Microsoft.EntityFrameworkCore;
using TailorFolio.Persistence;
using TailorFolio.Persistence.Identity;
using TailorFolio.Persistence.Seeding;

namespace TailorFolio.Api;

internal static class OperatorCommand
{
    internal static async Task<int> RunAsync(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Operator");
        if (string.IsNullOrWhiteSpace(connection))
        {
            Console.Error.WriteLine("Configure ConnectionStrings__Operator for this invocation.");
            return 2;
        }
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        var token = timeout.Token;
        if (args is ["--seed-accounts"])
        {
            if (!Console.IsInputRedirected)
            {
                Console.Error.WriteLine("Supply the admin email, admin password, editor email and editor password on four lines of standard input.");
                return 2;
            }
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddAccountStore(connection);
            services.AddScoped<OwnerAccountSeed>();
            await using var provider = services.BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();
            var seed = scope.ServiceProvider.GetRequiredService<OwnerAccountSeed>();
            if (await seed.CreateAsync(Console.ReadLine() ?? "", Console.ReadLine() ?? "",
                Console.ReadLine() ?? "", Console.ReadLine() ?? "", token))
            {
                Console.WriteLine("Created the first administrator and a separate editor.");
                return 0;
            }
            Console.Error.WriteLine("No accounts created. Check for an existing admin, duplicate addresses or invalid passwords.");
            return 1;
        }
        await using var db = new AccountContext(new DbContextOptionsBuilder<AccountContext>().UseNpgsql(connection).Options);
        var operations = new DatabaseOperator(db);
        switch (args)
        {
            case ["--bootstrap-admin", var target] when Guid.TryParse(target, out var account):
                var allowed = await operations.BootstrapAdminAsync(account, token);
                Console.WriteLine($"Allowed={allowed}");
                return allowed ? 0 : 1;
            case ["--publish-homepage", var owner, var id] when Guid.TryParse(owner, out var publisher)
                && Guid.TryParse(id, out var revision):
                if (await operations.PublishAsync(publisher, revision, token)) return 0;
                Console.Error.WriteLine("Homepage publication failed. Check owner and frozen revision.");
                return 1;
            case ["--withdraw-homepage"]:
                await operations.WithdrawAsync(token);
                return 0;
            default:
                Console.Error.WriteLine("Invalid operator command arguments.");
                return 2;
        }
    }
}
