using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Returspar.Api.Auth;
using Returspar.Infrastructure.Persistence;

namespace Returspar.IntegrationTests;

// En DbContext mot testdatabasen utan DI, så att ett test kan lägga till en interceptor. Samma databas och
// inställningar som API:t. Utan pågående anrop ser HttpCurrentUser alla företag, som seedern och testerna.
internal static class DirectDb
{
    public static RetursparDbContext Context(PostgresApiFactory factory, params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<RetursparDbContext>()
                .UseNpgsql(factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("Default"),
                    npgsql => npgsql.EnableRetryOnFailure())
                .AddInterceptors(interceptors)
                .Options,
            new HttpCurrentUser(new HttpContextAccessor()));
}

// Kör en annan användares ändring en gång, precis innan kontexten sparar. Då har servicen redan läst raden,
// och samtidigheten testas varje gång i stället för när två anrop råkar krocka.
internal sealed class RunBeforeFirstSaveInterceptor(Func<Task> competitor) : SaveChangesInterceptor
{
    private bool _done;

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (!_done)
        {
            _done = true;
            await competitor();
        }

        return result;
    }
}
