using System.Globalization;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QimErp.Shared.Common.Knowledge.Entities;
using QimErp.Shared.Common.Repositories;
using QimErp.Shared.Common.Services.MultiTenancy;

namespace QimErp.Shared.Common.Knowledge.Repositories;

public class KnowledgeChunkRepository<TDbContext>(
    TDbContext context,
    ILogger<KnowledgeChunkRepository<TDbContext>> logger)
    : Repository<KnowledgeChunk, Guid, TDbContext>(context, logger)
    where TDbContext : DbContext
{
    protected override DbSet<KnowledgeChunk> DbSet => Context.Set<KnowledgeChunk>();
    protected override Expression<Func<KnowledgeChunk, Guid>> KeySelector => e => e.Id;

    public async Task DeleteByDocumentAsync(
        string tenantId,
        string collectionKey,
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        await DbSet
            .Where(c => c.TenantId == tenantId
                && c.CollectionKey == collectionKey
                && c.DocumentId == documentId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<List<KnowledgeChunkMatch>> SearchByCosineAsync(
        string tenantId,
        string collectionKey,
        float[] queryEmbedding,
        int topK,
        Guid? documentId = null,
        CancellationToken cancellationToken = default)
    {
        var vectorLiteral = ToVectorLiteral(queryEmbedding);
        var scope = CompanyContext.CurrentScope;

        var parameters = new List<object> { tenantId, collectionKey, topK };
        var where = "WHERE c.\"TenantId\" = {0} AND c.\"CollectionKey\" = {1} AND c.\"DataStatus\" = 'Active'";

        if (documentId.HasValue)
        {
            where += " AND c.\"DocumentId\" = {" + parameters.Count + "}";
            parameters.Add(documentId.Value);
        }

        if (scope.FilterActive)
        {
            where += " AND c.\"CompanyId\" = ANY({" + parameters.Count + "})";
            parameters.Add(scope.AllowedCompanyIds);
        }

        var sql = "SELECT c.\"DocumentId\", c.\"DocumentTitle\", c.\"Category\", c.\"ChunkIndex\", c.\"Content\", " +
                  "1 - (c.\"Embedding\" <=> " + vectorLiteral + "::vector) AS \"Score\" " +
                  "FROM \"KnowledgeChunks\" c " + where + " " +
                  "ORDER BY c.\"Embedding\" <=> " + vectorLiteral + "::vector LIMIT {2}";

        return await Context.Database
            .SqlQueryRaw<KnowledgeChunkMatch>(sql, parameters.ToArray())
            .ToListAsync(cancellationToken);
    }

    private static string ToVectorLiteral(float[] values)
    {
        var parts = string.Join(",", values.Select(v => v.ToString(CultureInfo.InvariantCulture)));
        return $"'[{parts}]'";
    }
}

public sealed class KnowledgeChunkMatch
{
    public Guid DocumentId { get; set; }
    public string DocumentTitle { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int ChunkIndex { get; set; }
    public string Content { get; set; } = string.Empty;
    public double Score { get; set; }
}
