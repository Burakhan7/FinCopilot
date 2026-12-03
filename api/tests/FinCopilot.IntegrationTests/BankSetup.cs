using System.Net.Http.Json;
using FinCopilot.Application.Consents;
using FinCopilot.Application.Sync;
using FinCopilot.Application.Users;
using FinCopilot.Domain.Consents;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

internal sealed record ConnectedUser(HttpClient Client, Guid UserId, Guid ConsentId, string RizaNo, FakeHhsClient.State Bank);

/// <summary>Kayıtlı kullanıcı + bağlı banka + tamamlanmış ilk yükleme (analitik uçların testleri için).</summary>
internal static class BankSetup
{
    public static async Task<ConnectedUser> ConnectedWithDataAsync(
        this ApiFactory factory, FakeHhsClient.BankData data, HttpClient? existing = null)
    {
        var client = existing ?? await factory.RegisteredClientWithTcknAsync();
        var created = await (await client.PostAsJsonAsync("/consents", new { hhsKod = ApiFactory.TestBankCode }))
            .Content.ReadFromJsonAsync<CreateConsentResult>();
        var uri = new Uri(created!.GkdUrl!);
        var rizaNo = uri.AbsolutePath.Split('/').Last();
        var bank = factory.Hhs.Consents[rizaNo];
        bank.Data = data;

        (await client.PostAsJsonAsync($"/consents/{created.ConsentId}/callback", new
        {
            rizaNo,
            drmKod = QueryHelpers.ParseQuery(uri.Query)["drmKod"].ToString(),
            yetKod = factory.Hhs.Authorize(rizaNo),
        })).EnsureSuccessStatusCode();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var status = await scope.ServiceProvider.GetRequiredService<SyncService>().BackfillAsync(created.ConsentId, default);
            if (status != SyncStatus.Succeeded)
                throw new InvalidOperationException($"İlk yükleme başarısız: {status}");
        }

        var me = await client.GetFromJsonAsync<MeDto>("/me");
        return new ConnectedUser(client, me!.Id, created.ConsentId, rizaNo, bank);
    }
}
