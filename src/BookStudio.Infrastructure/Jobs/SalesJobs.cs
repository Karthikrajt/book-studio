using BookStudio.Infrastructure.Publishing;
using Hangfire;

namespace BookStudio.Infrastructure.Jobs;

/// <summary>Imports store sales. Etsy is imported through its API; KDP has none, so KDP sales are still typed in
/// on the Money page.</summary>
public sealed class SalesJobs(EtsySalesImporter etsy)
{
    [AutomaticRetry(Attempts = 2)]
    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    public Task ImportEtsySales() => etsy.ImportAsync();
}
