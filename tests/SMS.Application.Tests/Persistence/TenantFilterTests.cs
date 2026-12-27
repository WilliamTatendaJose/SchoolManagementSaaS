using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using SMS.Application.Interfaces;
using SMS.Domain.Entities;
using SMS.Infrastructure.Persistence;
using SMS.Infrastructure.Services;
using Xunit;

namespace SMS.Application.Tests.Persistence;

public class TenantFilterTests
{
    private readonly DbContextOptions<ApplicationDbContext> _options =
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

    // Each call stands for one web request: its own tenant service and its own context.
    private ApplicationDbContext Request(Guid? tenantId)
    {
        var tenant = new TenantService();
        if (tenantId.HasValue)
            tenant.SetCurrentTenant(tenantId.Value);

        return new ApplicationDbContext(_options, tenant, Mock.Of<ICurrentUserService>());
    }

    [Fact]
    public async Task Each_request_sees_only_its_own_school()
    {
        Guid schoolA = Guid.NewGuid(), schoolB = Guid.NewGuid();

        // The app's first context has no tenant, as at startup when the seeder runs.
        await using (var startup = Request(null))
            (await startup.Set<Class>().ToListAsync()).Should().BeEmpty();

        await using (var a = Request(schoolA))
        {
            a.Add(new Class { Name = "A class" });
            await a.SaveChangesAsync();
        }

        await using (var b = Request(schoolB))
        {
            b.Add(new Class { Name = "B class" });
            await b.SaveChangesAsync();
        }

        await using var readA = Request(schoolA);
        await using var readB = Request(schoolB);
        await using var readNone = Request(null);

        (await readA.Set<Class>().Select(c => c.Name).ToListAsync()).Should().Equal("A class");
        (await readB.Set<Class>().Select(c => c.Name).ToListAsync()).Should().Equal("B class");
        (await readNone.Set<Class>().ToListAsync()).Should().BeEmpty();
    }
}
