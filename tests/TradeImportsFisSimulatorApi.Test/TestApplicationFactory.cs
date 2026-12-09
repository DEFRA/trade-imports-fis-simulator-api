using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using TradeImportsFisSimulatorApi.Admin.Services;
using TradeImportsFisSimulatorApi.IuuNotifications.Services;

namespace TradeImportsFisSimulatorApi.Test;

/// <summary>
/// Runs the real application with MongoDB, the reference counter and SNS replaced by substitutes, and the clock
/// fixed at <see cref="Now"/>.
/// </summary>
public sealed class TestApplicationFactory : WebApplicationFactory<Program>
{
    public static readonly DateTimeOffset Now = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    public IIuuNotificationRepository Repository { get; } = Substitute.For<IIuuNotificationRepository>();

    public IIuuNotificationPublisher Publisher { get; } = Substitute.For<IIuuNotificationPublisher>();

    public IMongoResetService ResetService { get; } = Substitute.For<IMongoResetService>();

    public IIuuReferenceCounter ReferenceCounter { get; } = Substitute.For<IIuuReferenceCounter>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IIuuNotificationRepository>();
            services.AddSingleton(Repository);
            services.RemoveAll<IIuuNotificationPublisher>();
            services.AddSingleton(Publisher);
            services.RemoveAll<IMongoResetService>();
            services.AddSingleton(ResetService);
            services.RemoveAll<IIuuReferenceCounter>();
            services.AddSingleton(ReferenceCounter);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
        });
    }
}

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
