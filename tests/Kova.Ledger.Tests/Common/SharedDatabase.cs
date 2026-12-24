namespace Kova.Ledger.Tests.Common;

[CollectionDefinition(nameof(SharedDatabase))]
public sealed class SharedDatabase : ICollectionFixture<DatabaseFixture>
{
}
