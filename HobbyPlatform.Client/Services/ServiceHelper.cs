using Microsoft.Extensions.DependencyInjection;

namespace HobbyPlatform.Client.Services;

public static class ServiceHelper
{
    public static T Get<T>() where T : notnull
    {
        var services = IPlatformApplication.Current?.Services
            ?? throw new InvalidOperationException("Сервіси додатка ще не ініціалізовані.");

        return services.GetRequiredService<T>();
    }
}
