using BuildingBlocks.Application.Abstractions;
using Catalog.Contracts.DTOs.Category;
using Catalog.Contracts.DTOs.Product;
using Catalog.Contracts.Services;
using Catalog.Contracts.UseCases.CategoryCases;
using Catalog.Contracts.UseCases.ProductCases;
using Inventory.Contracts.UseCases.BatchCases;
using Inventory.Contracts.UseCases.StockCases;
using Inventory.Contracts.UseCases.WarehouseCases;
using Inventory.Infrastructure;
using Inventory.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Inventory.Integration.Tests;

/// <summary>
/// Current-user context that tests can switch per scope. Scopes that use the same
/// OrganizationId share organization data; a different OrganizationId is a different
/// tenant entirely. Role is irrelevant for the Inventory module.
/// </summary>
public sealed class TestCurrentUserService : ICurrentUserService
{
    public Guid? UserId => null;
    public Guid? OrganizationId { get; set; } = Guid.NewGuid();
    public string? Role => null;
}

/// <summary>
/// Test-only Catalog boundary for Inventory integration tests. The fixture runs the Inventory
/// module alone, but Inventory resolves ICatalogServices for product display data; this double
/// answers the two read calls Inventory uses and rejects everything else.
/// </summary>
internal sealed class StubCatalogServices : ICatalogServices
{
    public Task<ProductDto?> RegisterProductAsync(RegisterProductCommand command, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<ProductDto> UpdateProductAsync(UpdateProductCommand command, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<ProductDto> ActivateProductAsync(ActivateProductCommand command, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<ProductDto> DeactivateProductAsync(DeactivateProductCommand command, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<ProductDto> RetrieveProductAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(Product(id));

    public Task<IEnumerable<ProductDto>> RetrieveProductByNameAsync(string name, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<ProductDto>>([]);

    public Task<IEnumerable<ProductDto>> ListProductsAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<ProductDto>>([]);

    public Task<IEnumerable<ProductDto>> ListProductsByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<ProductDto>>(ids.Select(Product).ToArray());

    public Task<CategoryDto?> RegisterCategoryAsync(RegisterCategoryCommand command, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<CategoryDto> UpdateCategoryAsync(UpdateCategoryCommand command, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<CategoryDto> ActivateCategoryAsync(ActivateCategoryCommand command, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<CategoryDto> DeactivateCategoryAsync(DeactivateCategoryCommand command, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<CategoryDto> RetrieveCategoryAsync(Guid id, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<CategoryDto> RetrieveCategoryByNameAsync(string name, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<IEnumerable<CategoryDto>> ListCategoriesAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<CategoryDto>>([]);

    private static ProductDto Product(Guid id) =>
        new(id, "Test product", string.Empty, Guid.Empty, 0m, true, string.Empty);
}

public sealed class InventoryScope : IDisposable
{
    private readonly IServiceScope _scope;

    public InventoryScope(IServiceScope scope, Guid? organizationId = null)
    {
        _scope = scope;
        CurrentUser = (TestCurrentUserService)scope.ServiceProvider.GetRequiredService<ICurrentUserService>();
        if (organizationId != null)
            CurrentUser.OrganizationId = organizationId!.Value;

        Sender = scope.ServiceProvider.GetRequiredService<ISender>();
        Db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();

        WarehouseCases = scope.ServiceProvider.GetRequiredService<IWarehouseCases>();
        BatchCases = scope.ServiceProvider.GetRequiredService<IBatchCases>();
        StockCases = scope.ServiceProvider.GetRequiredService<IStockCases>();
    }

    public TestCurrentUserService CurrentUser { get; }
    public ISender Sender { get; }
    public InventoryDbContext Db { get; }

    /// <summary>Pure contract use-case boundaries resolved from the scope's DI container.</summary>
    public IWarehouseCases WarehouseCases { get; }
    public IBatchCases BatchCases { get; }
    public IStockCases StockCases { get; }

    public void Dispose() => _scope.Dispose();
}

/// <summary>
/// One SQL Server (LocalDB) database per test run, migrated to the latest schema, shared by
/// every Inventory integration test (real relational behavior: constraints, RowVersion,
/// global query filters - not an EF InMemory fake).
/// </summary>
public sealed class InventoryDatabaseFixture : IAsyncLifetime
{
    private static readonly string DatabaseName = $"StockaInventoryTests_{Guid.NewGuid():N}";

    private readonly ServiceProvider _provider;
    private readonly string _connectionString =
        $@"Server=(localdb)\MSSQLLocalDB;Database={DatabaseName};Trusted_Connection=True;MultipleActiveResultSets=True;";

    public InventoryDatabaseFixture()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = _connectionString
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddInventoryModule(configuration);

        // Inventory resolves the Catalog module boundary for product display data; the fixture
        // does not run the Catalog module, so provide a test double for that boundary.
        services.AddScoped<ICatalogServices, StubCatalogServices>();

        // The Inventory module reads the current organization from ICurrentUserService;
        // in the real host it is registered by the Identity module. Tests supply a
        // switchable double so a scope can impersonate a specific organization.
        services.AddScoped<ICurrentUserService, TestCurrentUserService>();

        _provider = services.BuildServiceProvider();
    }

    public async Task InitializeAsync()
    {
        var db = _provider.GetRequiredService<InventoryDbContext>();
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    public InventoryScope NewScope(Guid? organizationId = null) =>
        new(_provider.CreateScope(), organizationId);

    public async Task DisposeAsync()
    {
        try
        {
            using var scope = NewScope();
            await scope.Db.Database.EnsureDeletedAsync();
        }
        catch
        {
            // Best effort cleanup; the test database name is unique per run anyway.
        }

        await _provider.DisposeAsync();
    }
}

[CollectionDefinition("InventoryDatabase")]
public sealed class InventoryDatabaseCollection : ICollectionFixture<InventoryDatabaseFixture>
{
}
