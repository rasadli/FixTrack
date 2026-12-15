using System.Net;
using System.Net.Http.Headers;
using FixTrack.Application.Cases;
using FixTrack.Tests.Infrastructure;

namespace FixTrack.Tests.Cases;

public sealed class EvidenceValidatorTests
{
    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1 }, "image/jpeg")]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1 }, "image/png")]
    [InlineData(new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31 }, "application/pdf")]
    [InlineData(new byte[] { 0x4D, 0x5A, 0x90, 0x00 }, null)] // a Windows executable
    [InlineData(new byte[] { 0x3C, 0x73, 0x76, 0x67 }, null)] // "<svg"
    public void DetectsTheTypeFromTheFileContent(byte[] data, string? expected) =>
        Assert.Equal(expected, EvidenceValidator.DetectContentType(data));

    [Theory]
    [InlineData("../../etc/passwd.png", "passwd.png")]
    [InlineData("C:\\Users\\me\\photo.jpg", "photo.jpg")]
    [InlineData("   ", "evidence.png")]
    [InlineData(null, "evidence.png")]
    public void CleansTheFileName(string? name, string expected) =>
        Assert.Equal(expected, EvidenceValidator.CleanFileName(name, "image/png"));
}

[Collection(PostgresCollection.Name)]
public sealed class EvidenceEndpointTests(PostgresFixture postgres)
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 1, 2, 3];

    private FixTrackApiFactory Factory() => new()
    {
        ConnectionString = postgres.NewDatabaseConnectionString(),
        MigrateOnStartup = true,
        SeedDemoData = true
    };

    private static MultipartFormDataContent Upload(byte[] data, string fileName = "screen.png", string? note = null,
        string contentType = "image/png")
    {
        var file = new ByteArrayContent(data);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        var form = new MultipartFormDataContent { { file, "file", fileName } };
        if (note is not null) form.Add(new StringContent(note), "note");
        return form;
    }

    [Fact]
    public async Task Technician_AddsEvidence_AndStaffCanListAndDownloadIt()
    {
        await using var factory = Factory();
        using var technician = await factory.CreateSignedInClientAsync("tech1@fixtrack.local");
        var id = await technician.CaseIdAsync("FT-84A2");

        using var created = await technician.PostAsync($"/api/v1/cases/{id}/evidence", Upload(Png, note: "Cracked screen at intake"));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var data = await created.DataAsync();
        Assert.Equal("screen.png", data.GetProperty("fileName").GetString());
        Assert.Equal("image/png", data.GetProperty("contentType").GetString());
        Assert.Equal(Png.Length, data.GetProperty("sizeBytes").GetInt64());
        Assert.Equal("Cracked screen at intake", data.GetProperty("note").GetString());
        Assert.Equal("Tural Mammadli", data.GetProperty("uploadedBy").GetProperty("name").GetString());
        var evidenceId = data.GetProperty("id").GetString();

        using var frontDesk = await factory.CreateSignedInClientAsync("frontdesk@fixtrack.local");
        using var list = await frontDesk.GetAsync($"/api/v1/cases/{id}/evidence");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var items = await list.DataAsync();
        Assert.Equal(evidenceId, Assert.Single(items.EnumerateArray()).GetProperty("id").GetString());

        using var file = await frontDesk.GetAsync($"/api/v1/cases/{id}/evidence/{evidenceId}/file");
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal("image/png", file.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Png, await file.Content.ReadAsByteArrayAsync());
        Assert.Equal("nosniff", file.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task TheTypeComesFromTheContent_NotFromTheNameOrHeader()
    {
        await using var factory = Factory();
        using var technician = await factory.CreateSignedInClientAsync("tech1@fixtrack.local");
        var id = await technician.CaseIdAsync("FT-84A2");

        using var fake = await technician.PostAsync($"/api/v1/cases/{id}/evidence",
            Upload("<script>alert(1)</script>"u8.ToArray(), "photo.png"));

        Assert.Equal(HttpStatusCode.BadRequest, fake.StatusCode);
        var error = await fake.ReadErrorAsync("VALIDATION_ERROR");
        Assert.Equal("file", error.GetProperty("details")[0].GetProperty("field").GetString());
    }

    [Fact]
    public async Task RejectsEmptyAndTooLargeFiles()
    {
        await using var factory = Factory();
        using var technician = await factory.CreateSignedInClientAsync("tech1@fixtrack.local");
        var id = await technician.CaseIdAsync("FT-84A2");

        using var empty = await technician.PostAsync($"/api/v1/cases/{id}/evidence", Upload([]));
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);

        var big = new byte[EvidenceValidator.MaxFileBytes + 1];
        Png.CopyTo(big, 0);
        using var tooBig = await technician.PostAsync($"/api/v1/cases/{id}/evidence", Upload(big));
        Assert.Equal(HttpStatusCode.BadRequest, tooBig.StatusCode);
    }

    [Fact]
    public async Task ClosedCase_RejectsNewEvidence()
    {
        await using var factory = Factory();
        using var manager = await factory.CreateSignedInClientAsync("manager@fixtrack.local");
        var id = await manager.CaseIdAsync("FT-5T8X");

        using var response = await manager.PostAsync($"/api/v1/cases/{id}/evidence", Upload(Png));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await response.ReadErrorAsync("CONFLICT");
    }

    [Fact]
    public async Task UnknownCase_Returns404_AndAnonymousUsersGet401()
    {
        await using var factory = Factory();
        using var technician = await factory.CreateSignedInClientAsync("tech1@fixtrack.local");

        using var missing = await technician.GetAsync($"/api/v1/cases/{Guid.NewGuid()}/evidence");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        var id = await technician.CaseIdAsync("FT-84A2");
        using var anonymous = factory.CreateClient();
        using var noToken = await anonymous.GetAsync($"/api/v1/cases/{id}/evidence");
        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);
    }

    [Fact]
    public async Task OnlyAManagerCanDeleteEvidence()
    {
        await using var factory = Factory();
        using var technician = await factory.CreateSignedInClientAsync("tech1@fixtrack.local");
        var id = await technician.CaseIdAsync("FT-84A2");
        using var created = await technician.PostAsync($"/api/v1/cases/{id}/evidence", Upload(Png));
        var evidenceId = (await created.DataAsync()).GetProperty("id").GetString();

        using var forbidden = await technician.DeleteAsync($"/api/v1/cases/{id}/evidence/{evidenceId}");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var manager = await factory.CreateSignedInClientAsync("manager@fixtrack.local");
        using var deleted = await manager.DeleteAsync($"/api/v1/cases/{id}/evidence/{evidenceId}");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);

        using var gone = await manager.GetAsync($"/api/v1/cases/{id}/evidence/{evidenceId}/file");
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }
}
