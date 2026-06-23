using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using WinformTemplateServer.Contracts;
using WinformTemplateServer.Models;
using WinformTemplateServer.Requests;

namespace WinformTemplateServer.Tests;

public sealed class DemoNoteEndpointsTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private DemoApiFactory _factory = null!;
    private HttpClient _client = null!;
    private string _tempDirectory = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "WinformTemplateServerTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);

        _factory = new DemoApiFactory(Path.Combine(_tempDirectory, "demo-notes.db"));
        _client = _factory.CreateClient();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        SqliteConnection.ClearAllPools();

        if (Directory.Exists(_tempDirectory))
        {
            DeleteDirectoryWithRetry(_tempDirectory);
        }
    }

    [Test]
    public async Task QueryNotes_ReturnsSeededPagedEnvelope()
    {
        var response = await _client.GetAsync("/api/Demo/notes?page=1&pageSize=2");

        var envelope = await ReadEnvelopeAsync<PagedResult<DemoNote>>(response);

        Assert.Multiple(() =>
        {
            Assert.That(envelope.Success, Is.True);
            Assert.That(envelope.IsTransportError, Is.False);
            Assert.That(envelope.Data, Is.Not.Null);
            Assert.That(envelope.Data!.Total, Is.GreaterThanOrEqualTo(3));
            Assert.That(envelope.Data.Items, Has.Count.LessThanOrEqualTo(2));
            Assert.That(envelope.Data.Items.First().Pinned, Is.True);
        });
    }

    [Test]
    public async Task CrudNotes_CreatesReadsUpdatesAndDeletes()
    {
        var createResponse = await _client.PostAsJsonAsync("/api/Demo/notes", new DemoNoteRequest
        {
            Title = "CRUD note",
            Content = "Created by integration test.",
            Pinned = false
        });
        var createEnvelope = await ReadEnvelopeAsync<DemoNote>(createResponse);
        var created = createEnvelope.Data!;

        Assert.Multiple(() =>
        {
            Assert.That(createEnvelope.Success, Is.True);
            Assert.That(created.Id, Is.GreaterThan(0));
            Assert.That(created.Title, Is.EqualTo("CRUD note"));
            Assert.That(created.CreateAt, Is.EqualTo(created.UpdateAt).Within(TimeSpan.FromSeconds(1)));
        });

        var getEnvelope = await ReadEnvelopeAsync<DemoNote>(
            await _client.GetAsync($"/api/Demo/notes/{created.Id}"));
        Assert.That(getEnvelope.Data!.Content, Is.EqualTo("Created by integration test."));

        var updateResponse = await _client.PutAsJsonAsync($"/api/Demo/notes/{created.Id}", new DemoNoteRequest
        {
            Id = created.Id,
            Title = "Updated CRUD note",
            Content = "Updated by integration test.",
            Pinned = true
        });
        var updateEnvelope = await ReadEnvelopeAsync<bool>(updateResponse);
        Assert.That(updateEnvelope.Data, Is.True);

        var updatedEnvelope = await ReadEnvelopeAsync<DemoNote>(
            await _client.GetAsync($"/api/Demo/notes/{created.Id}"));
        Assert.Multiple(() =>
        {
            Assert.That(updatedEnvelope.Data!.Title, Is.EqualTo("Updated CRUD note"));
            Assert.That(updatedEnvelope.Data.Pinned, Is.True);
            Assert.That(updatedEnvelope.Data.UpdateAt, Is.GreaterThanOrEqualTo(created.UpdateAt));
        });

        var deleteEnvelope = await ReadEnvelopeAsync<bool>(
            await _client.DeleteAsync($"/api/Demo/notes/{created.Id}"));
        Assert.That(deleteEnvelope.Data, Is.True);

        var missingEnvelope = await ReadEnvelopeAsync<DemoNote>(
            await _client.GetAsync($"/api/Demo/notes/{created.Id}"));
        Assert.Multiple(() =>
        {
            Assert.That(missingEnvelope.Success, Is.False);
            Assert.That(missingEnvelope.ErrorCode, Is.EqualTo(404));
            Assert.That(missingEnvelope.IsTransportError, Is.False);
            Assert.That(missingEnvelope.Data, Is.Null);
        });
    }

    [Test]
    public async Task QueryNotes_AppliesKeywordSortingAndPaging()
    {
        var marker = $"note-{Guid.NewGuid():N}";
        await AddNoteAsync($"{marker} Alpha", "first", pinned: false);
        await AddNoteAsync($"{marker} Beta", "second", pinned: false);

        var firstPage = await ReadEnvelopeAsync<PagedResult<DemoNote>>(
            await _client.GetAsync($"/api/Demo/notes?page=1&pageSize=1&keyword={marker}&sortBy=Title&desc=false"));
        var secondPage = await ReadEnvelopeAsync<PagedResult<DemoNote>>(
            await _client.GetAsync($"/api/Demo/notes?page=2&pageSize=1&keyword={marker}&sortBy=Title&desc=false"));

        Assert.Multiple(() =>
        {
            Assert.That(firstPage.Success, Is.True);
            Assert.That(firstPage.Data!.Total, Is.EqualTo(2));
            Assert.That(firstPage.Data.Items, Has.Count.EqualTo(1));
            Assert.That(firstPage.Data.Items[0].Title, Does.EndWith("Alpha"));
            Assert.That(secondPage.Data!.Items, Has.Count.EqualTo(1));
            Assert.That(secondPage.Data.Items[0].Title, Does.EndWith("Beta"));
        });
    }

    private async Task AddNoteAsync(string title, string content, bool pinned)
    {
        var response = await _client.PostAsJsonAsync("/api/Demo/notes", new DemoNoteRequest
        {
            Title = title,
            Content = content,
            Pinned = pinned
        });

        var envelope = await ReadEnvelopeAsync<DemoNote>(response);
        Assert.That(envelope.Success, Is.True);
    }

    private static async Task<ApiResponse<T>> ReadEnvelopeAsync<T>(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.That(response.IsSuccessStatusCode, Is.True, body);

        var envelope = JsonSerializer.Deserialize<ApiResponse<T>>(body, JsonOptions);
        Assert.That(envelope, Is.Not.Null, body);

        return envelope!;
    }

    private static void DeleteDirectoryWithRetry(string path)
    {
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            try
            {
                Directory.Delete(path, recursive: true);
                return;
            }
            catch (IOException) when (attempt < 5)
            {
                SqliteConnection.ClearAllPools();
                Thread.Sleep(100);
            }
        }

        Directory.Delete(path, recursive: true);
    }

    private sealed class DemoApiFactory(string databasePath) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Database:Path"] = databasePath
                });
            });
        }
    }
}
