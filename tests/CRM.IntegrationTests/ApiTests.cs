using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace CRM.IntegrationTests;

public class ApiTests : IClassFixture<CrmApiFactory>
{
    private readonly CrmApiFactory _factory;

    public ApiTests(CrmApiFactory factory) => _factory = factory;

    private async Task<HttpClient> AuthenticatedClientAsync(string email, string password)
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var token = json.RootElement.GetProperty("token").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task Health_ReturnsHealthy_WhenDatabaseIsReachable()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("Healthy");
    }

    [Fact]
    public async Task Login_WithWrongPassword_ReturnsUnauthorized()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login",
            new { email = "admin@crm.demo", password = "wrong-password" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetCompanies_WithoutToken_ReturnsUnauthorized()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/companies");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetCompanies_AsAdmin_ReturnsSeededCompanies()
    {
        var client = await AuthenticatedClientAsync("admin@crm.demo", "Admin123!");

        var response = await client.GetAsync("/api/companies");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("totalCount").GetInt32().Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task CreateCompany_AsViewer_ReturnsForbidden()
    {
        var client = await AuthenticatedClientAsync("viewer@crm.demo", "Viewer123!");

        var response = await client.PostAsJsonAsync("/api/companies", new { name = "Nope Inc" });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CreateCompany_AsSales_ReturnsCreated_AndCompanyIsRetrievable()
    {
        var client = await AuthenticatedClientAsync("sales@crm.demo", "Sales123!");

        var create = await client.PostAsJsonAsync("/api/companies",
            new { name = "Integration Test Co", industry = "Software" });

        create.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = (await create.Content.ReadAsStringAsync()).Trim('"');

        var get = await client.GetAsync($"/api/companies/{id}");
        get.StatusCode.Should().Be(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await get.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("name").GetString().Should().Be("Integration Test Co");
    }
}
