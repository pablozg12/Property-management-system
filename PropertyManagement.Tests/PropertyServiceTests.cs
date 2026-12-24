using PropertyManagement.Models;
using PropertyManagement.Services;

namespace PropertyManagement.Tests;

public sealed class PropertyServiceTests : IDisposable
{
    private readonly TestDatabase _db = new();

    public void Dispose() => _db.Dispose();

    [Theory]
    [InlineData("", "Centro", 500)]
    [InlineData("Casa", " ", 500)]
    [InlineData("Casa", "Centro", 0)]
    [InlineData("Casa", "Centro", -1)]
    public async Task RejectsIncompleteProperties(string name, string description, int monthlyPayment)
    {
        using var context = _db.CreateContext();
        var property = new Property { Name = name, Description = description, MonthlyPayment = monthlyPayment };

        await Assert.ThrowsAsync<InvalidOperationException>(() => new PropertyService(context).AddPropertyAsync(property));
        Assert.Empty(context.Properties);
    }

    [Fact]
    public async Task PropertiesWithoutRentsCanChangeStateAndBeDeleted()
    {
        var id = _db.AddProperty();
        using var context = _db.CreateContext();
        var service = new PropertyService(context);

        Assert.True(await service.ChangePropertyStateAsync(id, PropertyState.NOT_AVAILABLE));
        Assert.Equal(PropertyState.NOT_AVAILABLE, _db.StateOf(id));
        Assert.True(await service.DeletePropertyAsync(id));
        Assert.Null(await service.GetPropertyByIdAsync(id));
        Assert.False(await service.DeletePropertyAsync(id));
    }
}
