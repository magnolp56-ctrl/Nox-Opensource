using Nox.Contracts;
using Nox.Contracts.Memory;
using Nox.Contracts.Security;
using Nox.Memory;
using Xunit;

namespace Nox.UnitTests;

public sealed class MemoryTests
{
    private sealed class XorTestProtector : ISecretProtector
    {
        public bool IsAvailable => true;
        public byte[] Protect(byte[] plaintext) => plaintext.Select(b => (byte)(b ^ 0x5A)).ToArray();
        public byte[] Unprotect(byte[] ciphertext) => ciphertext.Select(b => (byte)(b ^ 0x5A)).ToArray();
    }

    [Fact]
    public async Task SqliteMemoryStore_SupportsCrudEncryptionExportAndAudit()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"nox-mem-{Guid.NewGuid():N}.db");
        try
        {
            using (var store = new SqliteMemoryStore(dbPath, new XorTestProtector()))
            {
                await store.InitializeAsync();

                var item = new MemoryItem(
                    "m1", MemoryCategory.Preference, "Sprache", "Deutsch bevorzugen",
                    IsEncrypted: true, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
                await store.UpsertMemoryAsync(item);

                var list = await store.GetMemoriesAsync("Sprache");
                Assert.Single(list);
                Assert.Equal("Deutsch bevorzugen", list[0].Content);
                Assert.True(list[0].IsEncrypted);

                string exportJson = await store.ExportAllJsonAsync();
                Assert.Contains("Deutsch bevorzugen", exportJson);

                await store.SetFavoriteAsync(new AppFavoriteEntry("calc", "Rechner", "calc.exe", 0, DateTimeOffset.UtcNow));
                Assert.Single(await store.GetFavoritesAsync());

                await store.RecordLaunchAsync(new AppRecentEntry("calc", "Rechner", "calc.exe", DateTimeOffset.UtcNow, 1));
                await store.RecordLaunchAsync(new AppRecentEntry("calc", "Rechner", "calc.exe", DateTimeOffset.UtcNow, 1));
                var recents = await store.GetRecentsAsync();
                Assert.Equal(2, recents[0].LaunchCount);

                store.Record(new AuditEntry("a1", DateTimeOffset.UtcNow, "Perm", "test", "unit", PermissionLevel.Level0ReadInfo, true, "OK"));
                Assert.Single(store.GetRecent(10));

                await store.DeleteMemoryAsync("m1");
                Assert.Empty(await store.GetMemoriesAsync());
            }
        }
        finally
        {
            foreach (string ext in new[] { "", "-wal", "-shm" })
            {
                string f = dbPath + ext;
                if (File.Exists(f)) File.Delete(f);
            }
        }
    }
}
