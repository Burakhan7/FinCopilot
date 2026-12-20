namespace FinCopilot.Application.Abstractions;

/// <summary>Senkron ve olay işlerini arka plana (Hangfire → Worker) atar.</summary>
public interface ISyncJobScheduler
{
    void EnqueueBackfill(Guid consentId);
    void EnqueueScheduledSync(Guid consentId);
    /// <summary>Kullanıcı yenilemesi (PSU-Initiated=E, son başarılı senkrondan bugüne).</summary>
    void EnqueueUserRefresh(Guid consentId);
    /// <summary>event_inbox kaydını işler (POST /olay-dinleme 202 döndükten sonra).</summary>
    void EnqueueEventProcessing(Guid inboxId);
    /// <summary>Kullanıcının kategorizasyon işi (İP4-4); birleştirme <c>EnrichmentCoordinator</c>'da.</summary>
    void EnqueueEnrichment(Guid userId);
}
