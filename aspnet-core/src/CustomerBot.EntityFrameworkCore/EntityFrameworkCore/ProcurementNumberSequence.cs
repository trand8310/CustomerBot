using System.Data;
using System.Threading.Tasks;
using Abp.Dependency;
using Abp.EntityFrameworkCore;
using CustomerBot.Procurement;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CustomerBot.EntityFrameworkCore;

public class ProcurementNumberSequence(IDbContextProvider<CustomerBotDbContext> provider)
    : IProcurementNumberSequence, ITransientDependency
{
    public async Task<int> NextAsync(string series)
    {
        var db = await provider.GetDbContextAsync();
        var value = new SqlParameter("@next", SqlDbType.Int) { Direction = ParameterDirection.Output };
        // HOLDLOCK also serializes competing inserts for the first document of the day.
        await db.Database.ExecuteSqlRawAsync("""
            DECLARE @allocated TABLE (Value int);
            MERGE dbo.AppProcurementNumberSequences WITH (HOLDLOCK) AS target
            USING (SELECT @series AS Series) AS source ON target.Series = source.Series
            WHEN MATCHED THEN UPDATE SET LastValue = target.LastValue + 1
            WHEN NOT MATCHED THEN INSERT (Series, LastValue) VALUES (source.Series, 1)
            OUTPUT inserted.LastValue INTO @allocated;
            SELECT @next = Value FROM @allocated;
            """, new SqlParameter("@series", SqlDbType.VarChar, 12) { Value = series }, value);
        return (int)value.Value;
    }
}
