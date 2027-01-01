using System.Data.Common;
using Billing.Application.AppJobs;
using Billing.Core.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Billing.Infrastructure.Persistence;

/// <summary>
/// Queues an Everinn sync for every organization whose subscription or extras were saved, once the change is committed.
/// It is done here because payments, renewals, cancellations and plan changes all save them. A change that is rolled
/// back queues nothing. Bulk updates (ExecuteUpdate) do not pass through here.
/// </summary>
public sealed class EverinnSyncInterceptor : SaveChangesInterceptor, IDbTransactionInterceptor
{
    private readonly IAppJobQueue _jobs;
    private readonly ILogger<EverinnSyncInterceptor> _logger;
    private readonly HashSet<Guid> _saving = [];
    private readonly HashSet<Guid> _saved = [];

    public EverinnSyncInterceptor(IAppJobQueue jobs, ILogger<EverinnSyncInterceptor> logger)
    {
        _jobs = jobs;
        _logger = logger;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Collect(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Collect(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Saved(eventData.Context);
        return result;
    }

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        Saved(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => _saving.Clear();

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _saving.Clear();
        return Task.CompletedTask;
    }

    public void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData) => Queue();

    public Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        Queue();
        return Task.CompletedTask;
    }

    public void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData eventData) => _saved.Clear();

    public Task TransactionRolledBackAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        _saved.Clear();
        return Task.CompletedTask;
    }

    #region Private helpers

    private void Collect(DbContext? context)
    {
        _saving.Clear();
        if (context == null)
            return;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;
            if (entry.Entity is TenantSubscription subscription)
                _saving.Add(subscription.TenantId);
            else if (entry.Entity is TenantFeatureAdjustment extra)
                _saving.Add(extra.TenantId);
        }
    }

    private void Saved(DbContext? context)
    {
        _saved.UnionWith(_saving);
        _saving.Clear();
        if (context?.Database.CurrentTransaction == null)
            Queue();
    }

    // The change is already committed, so a queue that fails must not fail the request.
    private void Queue()
    {
        foreach (var organizationId in _saved)
        {
            try
            {
                _jobs.QueueEverinnSync(organizationId);
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Queueing the Everinn sync of organization {OrganizationId} failed.", organizationId);
            }
        }
        _saved.Clear();
    }

    #endregion
}
