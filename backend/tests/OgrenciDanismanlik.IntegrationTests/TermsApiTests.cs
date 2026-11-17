using System.Net;
using System.Net.Http.Json;
using OgrenciDanismanlik.Application.Terms;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

[Collection(DatabaseCollection.Name)]
public class TermsApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Now);

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        await TestUsers.CreateAsync(fixture.Factory, "ayse.kaya", Roles.Advisor);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Returns_term_that_contains_today()
    {
        await AddTermsAsync(
            new Term { AcademicYear = "2024-2025", Season = TermSeason.Spring, StartDate = Today.AddDays(-300), EndDate = Today.AddDays(-200) },
            new Term { AcademicYear = "2025-2026", Season = TermSeason.Fall, StartDate = Today.AddDays(-30), EndDate = Today.AddDays(60) });

        var term = await GetCurrentAsync();

        Assert.Equal("2025–2026 Güz", term!.Label);
        Assert.True(term.IsInSession);
    }

    [Fact]
    public async Task Between_terms_returns_latest_started_term()
    {
        await AddTermsAsync(
            new Term { AcademicYear = "2025-2026", Season = TermSeason.Spring, StartDate = Today.AddDays(-120), EndDate = Today.AddDays(-10) },
            new Term { AcademicYear = "2026-2027", Season = TermSeason.Fall, StartDate = Today.AddDays(30), EndDate = Today.AddDays(150) });

        var term = await GetCurrentAsync();

        Assert.Equal("2025–2026 Bahar", term!.Label);
        Assert.False(term.IsInSession);                       // dönem bitti, yenisi başlamadı
    }

    [Fact]
    public async Task Without_terms_returns_204()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "ayse.kaya");

        Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync("/api/terms/current")).StatusCode);
    }

    private async Task AddTermsAsync(params Term[] terms)
    {
        await using var db = fixture.CreateContext();
        db.Terms.AddRange(terms);
        await db.SaveChangesAsync();
    }

    private async Task<CurrentTerm?> GetCurrentAsync()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "ayse.kaya");
        return await client.GetFromJsonAsync<CurrentTerm>("/api/terms/current", TestUsers.Json);
    }
}
