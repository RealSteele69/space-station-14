using System.Linq;
using System.Net;
using System.Collections.Generic;
using System.Threading;
using Content.IntegrationTests.Fixtures;
using Content.Server.Database;
using Content.Server.Preferences.Managers;
using Content.Shared._ClawCommand.ReferenceImages;
using Content.Shared.Body;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Preferences;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Robust.Shared.Configuration;
using Robust.Shared.Log;
using Robust.Shared.Maths;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;
using Robust.UnitTesting;

namespace Content.IntegrationTests.Tests.Preferences
{
    [TestFixture]
    public sealed class ServerDbSqliteTests : GameTest
    {
        [TestPrototypes]
        private const string Prototypes = @"
- type: dataset
  id: sqlite_test_names_first_male
  values:
  - Aaden

- type: dataset
  id: sqlite_test_names_first_female
  values:
  - Aaliyah

- type: dataset
  id: sqlite_test_names_last
  values:
  - Ackerley";

        private static HumanoidCharacterProfile CharlieCharlieson()
        {
            return new()
            {
                Name = "Charlie Charlieson",
                FlavorText = "The biggest boy around.",
                CharacterBackground = "Grew up on a mining rig. Loud, loyal, terrible at cards.", // Claw Command
                SexualInterests = "Ask first.", // Claw Command
                Species = "Human",
                Age = 21,
                Appearance = new(
                    Color.Azure,
                    Color.Beige,
                    new ())
            };
        }

        private static ServerDbSqlite GetDb(RobustIntegrationTest.ServerIntegrationInstance server)
        {
            var cfg = server.ResolveDependency<IConfigurationManager>();
            var serialization = server.ResolveDependency<ISerializationManager>();
            var opsLog = server.ResolveDependency<ILogManager>().GetSawmill("db.ops");
            var builder = new DbContextOptionsBuilder<SqliteServerDbContext>();
            var conn = new SqliteConnection("Data Source=:memory:");
            conn.Open();
            builder.UseSqlite(conn);
            return new ServerDbSqlite(() => builder.Options, true, cfg, true, opsLog, serialization, false);
        }

        [Test]
        public async Task TestUserDoesNotExist()
        {
            var pair = Pair;
            var db = GetDb(pair.Server);
            // Database should be empty so a new GUID should do it.
            Assert.That(await db.GetPlayerPreferencesAsync(NewUserId()), Is.Null);
        }

        [Test]
        public async Task TestAppearanceValidationAndSave()
        {
            var pair = await PoolManager.GetServerClient();
            var db = GetDb(pair.Server);
            var username = new NetUserId(new Guid("640bd619-fc8d-4fe2-bf3c-4a5fb17d6ddd"));

            var profile = CharlieCharlieson();
            profile.Appearance.Markings["Head"] = new Dictionary<HumanoidVisualLayers, List<Marking>>
            {
                [HumanoidVisualLayers.Hair] = [],
                [HumanoidVisualLayers.FacialHair] = [],
            };
            profile.Appearance.Markings["OrganFake"] = new Dictionary<HumanoidVisualLayers, List<Marking>>();

            await pair.Server.WaitAssertion(() =>
            {
                var updated = HumanoidCharacterAppearance.EnsureValid(profile.Appearance, profile.Species, profile.Sex);
                Assert.That(updated.Markings["Head"], Is.Empty);
                Assert.That(updated.Markings.ContainsKey("OrganFake"), Is.False);
                profile.Appearance = updated;
            });

            Assert.DoesNotThrowAsync(async () => await db.InitPrefsAsync(username, profile));

            var preferences = (ServerPreferencesManager)pair.Server.ResolveDependency<IServerPreferencesManager>();
            var prefs = await db.GetPlayerPreferencesAsync(username);
            var fetchedProfile = preferences.ConvertProfiles(prefs!.Profiles.Find(p => p.Slot == 0));
            Assert.That(fetchedProfile.MemberwiseEquals(profile));

            await pair.CleanReturnAsync();
        }

        [Test]
        public async Task TestInitPrefs()
        {
            var pair = Pair;
            var db = GetDb(pair.Server);
            var preferences = (ServerPreferencesManager)pair.Server.ResolveDependency<IServerPreferencesManager>();
            var username = new NetUserId(new Guid("640bd619-fc8d-4fe2-bf3c-4a5fb17d6ddd"));
            const int slot = 0;
            var originalProfile = CharlieCharlieson();
            await db.InitPrefsAsync(username, originalProfile);
            var prefs = await db.GetPlayerPreferencesAsync(username);
            var profile = preferences.ConvertProfiles(prefs!.Profiles.Find(p => p.Slot == slot));
            Assert.That(profile.MemberwiseEquals(originalProfile));
        }

        [Test]
        public async Task TestDeleteCharacter()
        {
            var pair = Pair;
            var server = pair.Server;
            var db = GetDb(server);
            var username = new NetUserId(new Guid("640bd619-fc8d-4fe2-bf3c-4a5fb17d6ddd"));
            await db.InitPrefsAsync(username, new HumanoidCharacterProfile());
            await db.SaveCharacterSlotAsync(username, CharlieCharlieson(), 1);
            await db.SaveSelectedCharacterIndexAsync(username, 1);
            await db.SaveCharacterSlotAsync(username, null, 1);
            var prefs = await db.GetPlayerPreferencesAsync(username);
            Assert.That(prefs!.Profiles, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task TestNoPendingDatabaseChanges()
        {
            var pair = Pair;
            var server = pair.Server;
            var db = GetDb(server);
            Assert.That(async () => await db.HasPendingModelChanges(), Is.False,
                "The database has pending model changes. Add a new migration to apply them. See https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations");
        }

        // Claw Command - character reference image storage: quotas, replacement, slot checks, cascade delete.
        [Test]
        public async Task TestReferenceImageStorage()
        {
            var pair = Pair;
            var db = GetDb(pair.Server);
            var user = NewUserId();
            var other = NewUserId();

            await db.InitPrefsAsync(user, CharlieCharlieson());
            await db.SaveCharacterSlotAsync(user, CharlieCharlieson(), 1);
            await db.InitPrefsAsync(other, CharlieCharlieson());

            static byte[] Data(int size, byte fill) => Enumerable.Repeat(fill, size).ToArray();
            static string Hash(char c) => new(c, 64);
            const long bigQuota = 1_000_000;

            // Four images fill slot 0.
            for (var i = 0; i < 4; i++)
            {
                Assert.That(await db.SetReferenceImageAsync(user, 0, i, Data(100, (byte) i), Hash((char) ('a' + i)), 10, 10, 4, bigQuota),
                    Is.EqualTo(ReferenceImageError.None));
            }

            // A fifth image anywhere breaks the per-player count quota...
            Assert.That(await db.SetReferenceImageAsync(user, 1, 0, Data(100, 9), Hash('f'), 10, 10, 4, bigQuota),
                Is.EqualTo(ReferenceImageError.QuotaExceeded));

            // ...but replacing an existing one doesn't count twice.
            Assert.That(await db.SetReferenceImageAsync(user, 0, 0, Data(150, 7), Hash('e'), 10, 10, 4, bigQuota),
                Is.EqualTo(ReferenceImageError.None));

            var (hashes, used) = await db.GetReferenceImageHashesAsync(user, 0);
            Assert.That(used, Is.EqualTo(4));
            Assert.That(hashes[0], Is.EqualTo(Hash('e')));

            // Byte quota: 150 + 3 * 100 = 450 stored; replacing slot 3 with 200 bytes needs 550.
            Assert.That(await db.SetReferenceImageAsync(user, 0, 3, Data(200, 1), Hash('9'), 10, 10, 4, 500),
                Is.EqualTo(ReferenceImageError.QuotaExceeded));

            // Only saved characters, only slots 0-3.
            Assert.That(await db.SetReferenceImageAsync(user, 5, 0, Data(10, 1), Hash('8'), 10, 10, 99, bigQuota),
                Is.EqualTo(ReferenceImageError.CharacterNotSaved));
            Assert.That(await db.SetReferenceImageAsync(user, 0, 4, Data(10, 1), Hash('8'), 10, 10, 99, bigQuota),
                Is.EqualTo(ReferenceImageError.InvalidSlot));

            // Another player's quota is separate, and they can't read this player's images as owner.
            Assert.That(await db.SetReferenceImageAsync(other, 0, 0, Data(10, 3), Hash('7'), 10, 10, 4, bigQuota),
                Is.EqualTo(ReferenceImageError.None));
            Assert.That(await db.GetReferenceImageDataAsync(Hash('e'), other), Is.Null);
            Assert.That(await db.GetReferenceImageDataAsync(Hash('e'), user), Has.Length.EqualTo(150));

            // Removing one frees quota.
            Assert.That(await db.DeleteReferenceImageAsync(user, 0, 1), Is.True);
            Assert.That(await db.DeleteReferenceImageAsync(user, 0, 1), Is.False);
            Assert.That(await db.SetReferenceImageAsync(user, 1, 0, Data(100, 9), Hash('f'), 10, 10, 4, bigQuota),
                Is.EqualTo(ReferenceImageError.None));

            // Deleting a character takes its images with it.
            await db.SaveCharacterSlotAsync(user, null, 1);
            (_, used) = await db.GetReferenceImageHashesAsync(user, 0);
            Assert.That(used, Is.EqualTo(3));
            Assert.That(await db.GetReferenceImageDataAsync(Hash('f'), null), Is.Null);

            // Admin clear removes everything of that player only.
            var cleared = await db.ClearReferenceImagesAsync(user, null);
            Assert.That(cleared.Images, Is.EqualTo(3));
            Assert.That(cleared.OrphanedHashes, Has.Count.EqualTo(3));
            (_, used) = await db.GetReferenceImageHashesAsync(other, 0);
            Assert.That(used, Is.EqualTo(1));
        }

        [Test]
        public async Task TestReferenceImageInactivePurge()
        {
            var pair = Pair;
            var db = GetDb(pair.Server);
            var stale = NewUserId();
            var active = NewUserId();
            var neverSeen = NewUserId();

            static byte[] Data(int size) => new byte[size];
            static string Hash(char c) => new(c, 64);

            foreach (var user in new[] { stale, active, neverSeen })
            {
                await db.InitPrefsAsync(user, CharlieCharlieson());
            }

            // The stale account was seen before the cutoff, the active one after it.
            await db.UpdatePlayerRecord(stale, "stale", IPAddress.Loopback, null);
            await Task.Delay(50);
            var cutoff = DateTime.UtcNow;
            await Task.Delay(50);
            await db.UpdatePlayerRecord(active, "active", IPAddress.Loopback, null);

            // The stale player and the active player uploaded the very same picture (same hash).
            Assert.That(await db.SetReferenceImageAsync(stale, 0, 0, Data(100), Hash('a'), 10, 10, 4, 10_000), Is.EqualTo(ReferenceImageError.None));
            Assert.That(await db.SetReferenceImageAsync(stale, 0, 1, Data(50), Hash('b'), 10, 10, 4, 10_000), Is.EqualTo(ReferenceImageError.None));
            Assert.That(await db.SetReferenceImageAsync(active, 0, 0, Data(100), Hash('a'), 10, 10, 4, 10_000), Is.EqualTo(ReferenceImageError.None));
            Assert.That(await db.SetReferenceImageAsync(neverSeen, 0, 0, Data(10), Hash('c'), 10, 10, 4, 10_000), Is.EqualTo(ReferenceImageError.None));

            var removed = await db.PurgeInactiveReferenceImagesAsync(cutoff);
            Assert.That(removed.Images, Is.EqualTo(2));
            Assert.That(removed.Users, Is.EqualTo(1));
            Assert.That(removed.Bytes, Is.EqualTo(150));
            // 'a' is still used by the active player, so only 'b' may be forgotten.
            Assert.That(removed.OrphanedHashes, Is.EquivalentTo(new[] { Hash('b') }));

            var (_, staleUsed) = await db.GetReferenceImageHashesAsync(stale, 0);
            var (activeHashes, activeUsed) = await db.GetReferenceImageHashesAsync(active, 0);
            var (_, neverSeenUsed) = await db.GetReferenceImageHashesAsync(neverSeen, 0);
            Assert.That(staleUsed, Is.EqualTo(0));
            Assert.That(activeUsed, Is.EqualTo(1));
            Assert.That(activeHashes[0], Is.EqualTo(Hash('a')));
            Assert.That(neverSeenUsed, Is.EqualTo(1), "accounts without a player record are left alone");

            // The characters themselves stay.
            Assert.That(await db.GetPlayerPreferencesAsync(stale, CancellationToken.None), Is.Not.Null);

            // Nothing more to do on a second run.
            Assert.That((await db.PurgeInactiveReferenceImagesAsync(cutoff)).Images, Is.EqualTo(0));
        }

        private static NetUserId NewUserId()
        {
            return new(Guid.NewGuid());
        }

        private const string InvalidSpecies = "WingusDingus";

        private static bool[] _trueFalse = [true, false];

        [Test]
        [TestCaseSource(nameof(_trueFalse))]
        public async Task InvalidSpeciesConversion(bool legacy)
        {
            var pair = Pair;
            var server = pair.Server;
            var db = GetDb(pair.Server);
            var preferences = (ServerPreferencesManager)pair.Server.ResolveDependency<IServerPreferencesManager>();

            var proto = server.ResolveDependency<IPrototypeManager>();
            Assert.That(!proto.HasIndex<SpeciesPrototype>(InvalidSpecies), "You should not have added a species called WingusDingus, but change it in this test to something else I guess");

            var bogus = new HumanoidCharacterProfile()
            {
                Species = InvalidSpecies,
            };

            var username = new NetUserId(new Guid("640bd619-fc8d-4fe2-bf3c-4a5fb17d6ddd"));
            await db.InitPrefsAsync(username, new HumanoidCharacterProfile());
            await db.SaveCharacterSlotAsync(username, bogus, 0);
            await db.SaveSelectedCharacterIndexAsync(username, 0);

            if (legacy)
                await db.MakeCharacterSlotLegacyAsync(username, 0);

            var prefs = await db.GetPlayerPreferencesAsync(username, CancellationToken.None);

            Assert.That(prefs, Is.Not.Null);
            await server.WaitAssertion(() =>
            {
                var converted = preferences.ConvertPreferences(prefs);

                Assert.That(converted.Characters, Has.Count.EqualTo(1));
                Assert.That(converted.Characters[0].Species, Is.Not.EqualTo(InvalidSpecies));
                Assert.That(converted.Characters[0].Species, Is.EqualTo(HumanoidCharacterProfile.DefaultSpecies));
            });
        }
    }
}
