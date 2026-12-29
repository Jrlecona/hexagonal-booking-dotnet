using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Booking.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Booking.IntegrationTests.Http;

internal sealed class BookingApiFactory(string environment = "Production") : WebApplicationFactory<Program>
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "hexagonal-booking-http-" + Guid.NewGuid());
    public static DateTimeOffset Now { get; } = new(2030, 1, 15, 12, 0, 0, TimeSpan.Zero);
    public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
    public string DatabasePath => Path.Combine(_directory, "booking.db");
    public string ConnectionString => $"Data Source={DatabasePath};Foreign Keys=True;Default Timeout=2;Pooling=False";
    public ScopeRecorder Scopes { get; } = new();

    public static async Task<BookingApiFactory> CreateAsync(bool migrate = true, string environment = "Production")
    {
        var factory = new BookingApiFactory(environment);
        Directory.CreateDirectory(factory._directory);
        if (migrate)
        {
            await using var db = factory.NewContext();
            await db.Database.MigrateAsync();
        }

        return factory;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting("ConnectionStrings:Booking", ConnectionString);
        builder.UseSetting("https_port", "7080");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FixedClock());
            services.AddDbContext<BookingDbContext>(options => options.AddInterceptors(Scopes));
        });
    }

    public BookingDbContext NewContext() => new(new DbContextOptionsBuilder<BookingDbContext>()
        .UseSqlite(ConnectionString, sqlite => sqlite.CommandTimeout(2)).Options);

    public HttpClient NewClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false
    });

    public static async Task<Guid> CreateRoomAsync(HttpClient client, string name = "Board Room")
    {
        using var response = await client.PostAsJsonAsync("/api/rooms", new { name, capacity = 8 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(response.Headers.Location);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("id").GetGuid();
    }

    public static Task<HttpResponseMessage> BookAsync(HttpClient client, Guid roomId, int start = 60, int end = 120) =>
        client.PostAsJsonAsync("/api/bookings", new { roomId, start = Now.AddMinutes(start), end = Now.AddMinutes(end) });

    public static string Range(int start, int end) =>
        $"start={Uri.EscapeDataString(Now.AddMinutes(start).ToString("O"))}&end={Uri.EscapeDataString(Now.AddMinutes(end).ToString("O"))}";

    public static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal((int)status, problem.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(code, problem.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(problem.RootElement.GetProperty("title").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(problem.RootElement.GetProperty("traceId").GetString()));
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        Directory.Delete(_directory, recursive: true);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}

internal sealed class ScopeRecorder : DbCommandInterceptor
{
    public ConcurrentDictionary<Guid, byte> Contexts { get; } = new();
    public ConcurrentDictionary<DbConnection, byte> Connections { get; } = new();

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Contexts.TryAdd(eventData.Context!.ContextId.InstanceId, 0);
        Connections.TryAdd(command.Connection!, 0);
        return ValueTask.FromResult(result);
    }
}
