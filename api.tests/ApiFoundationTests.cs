namespace Maroon1.Api.Tests;

public class ApiFoundationTests
{
    [Fact]
    public void ApiAssembly_is_loadable()
    {
        var assembly = typeof(Program).Assembly;
        Assert.Equal("Maroon1.Api", assembly.GetName().Name);
    }
}