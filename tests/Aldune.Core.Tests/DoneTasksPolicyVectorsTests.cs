using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Aldune.Core.Tests;

/// <summary>
/// Shared vectors for the per-note done-task rule (<c>tests/vectors/done-tasks-policy.json</c>): policy 3 «delete after the note's delay» and its optional
/// <c>completedTasksDelay</c> field (minutes, 60 to 525600, written only with policy 3). Core writes the first vector and reads all of them; the Kotlin client
/// (<c>android/core</c>) has to read the same envelopes into the same policy and delay. It is a file of its own so that the existing vectors are not
/// regenerated (new random nonces would change every byte of them). Regenerate only on purpose:
/// <c>ALDUNE_REGEN_VECTORS=1 dotnet test tests/Aldune.Core.Tests --filter DoneTasksPolicyVectorsTests</c>.
/// </summary>
public sealed class DoneTasksPolicyVectorsTests
{
    private static readonly byte[] Key = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();
    private const string Device = "device-a";
    private const string NoteId = "6d1f2a3b-4c5d-4e6f-8a9b-0c1d2e3f4a5b";
    private const string Stamp = "2026-11-29T10:00:00+00:00";

    private static string VectorsPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Aldune.slnx"))) dir = dir.Parent;
        return Path.Combine(dir?.FullName ?? throw new InvalidOperationException("Aldune.slnx not found"), "tests", "vectors", "done-tasks-policy.json");
    }

    // The note JSON a client may find, with the two optional fields as given (null = the key is absent).
    private static string Payload(int? policy, int? delay)
    {
        var extra = (policy is null ? "" : $",\"completedTasks\":{policy}") + (delay is null ? "" : $",\"completedTasksDelay\":{delay}");
        return $"{{\"id\":\"{NoteId}\",\"text\":\"Compra\\n\\u2612 leche\",\"color\":\"#EBD38B\",\"createdAt\":\"{Stamp}\",\"updatedAt\":\"{Stamp}\"," +
               $"\"state\":0,\"screenOrigin\":\"primary\",\"tags\":[],\"isProtected\":false,\"protectedContent\":null,\"dockPosition\":null{extra}}}";
    }

    private static JsonObject Vector(string name, string payloadJson, int expectedPolicy, int expectedDelay)
    {
        using var cipher = new ContentCipher(Key);
        var encrypted = cipher.Encrypt(Convert.ToBase64String(Encoding.UTF8.GetBytes(payloadJson)));
        var envelope = new SyncEnvelope
        {
            NoteId = Guid.Parse(NoteId), Tombstone = false, UpdatedAt = DateTimeOffset.Parse(Stamp), DeviceId = Device,
            CipherText = Convert.ToBase64String(encrypted.CipherText), Nonce = Convert.ToBase64String(encrypted.Nonce), Tag = Convert.ToBase64String(encrypted.Tag)
        };
        return new JsonObject
        {
            ["name"] = name,
            ["envelopeJson"] = Encoding.UTF8.GetString(SyncEnvelopeCodec.Serialize(envelope)),
            ["payloadJson"] = payloadJson,
            ["expected"] = new JsonObject { ["completedTasks"] = expectedPolicy, ["completedTasksDelay"] = expectedDelay }
        };
    }

    private static JsonObject Build()
    {
        // The vector written by Core itself: what a client must produce for «delete after 3 hours».
        var written = new Note
        {
            Id = Guid.Parse(NoteId), Text = "Compra\n☒ leche", Color = "#EBD38B", CreatedAt = DateTimeOffset.Parse(Stamp), UpdatedAt = DateTimeOffset.Parse(Stamp),
            State = NoteState.Active, ScreenOrigin = "primary", CompletedTasks = CompletedTasksPolicy.DeleteAfterDelay, CompletedTasksDelayMinutes = 180
        };
        var coreEnvelope = SyncEnvelopeCodec.CreateNote(written, Key, Device);
        using var cipher = new ContentCipher(Key);
        var corePayload = Encoding.UTF8.GetString(Convert.FromBase64String(cipher.Decrypt(new EncryptedContent(
            Convert.FromBase64String(coreEnvelope.CipherText!), Convert.FromBase64String(coreEnvelope.Nonce!), Convert.FromBase64String(coreEnvelope.Tag!)))));

        return new JsonObject
        {
            ["description"] = "Per-note done-task rule. 'expected' is what a reader must end up with: the policy (0 as in my settings, 1 stay, 2 to the end, 3 delete after the note's delay) " +
                              "and the delay in minutes (0 unless the policy is 3 with a delay from 60 to 525600; a policy 3 without a valid delay reads as policy 0, never as 'delete now').",
            ["key"] = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=",
            ["vectors"] = new JsonArray(
                new JsonObject
                {
                    ["name"] = "written by Core: delete after 3 hours",
                    ["envelopeJson"] = Encoding.UTF8.GetString(SyncEnvelopeCodec.Serialize(coreEnvelope)),
                    ["payloadJson"] = corePayload,
                    ["expected"] = new JsonObject { ["completedTasks"] = 3, ["completedTasksDelay"] = 180 }
                },
                Vector("delete after one hour (the minimum)", Payload(3, 60), 3, 60),
                Vector("delete after one year (the maximum)", Payload(3, 525600), 3, 525600),
                Vector("policy 3 without a delay reads as 0", Payload(3, null), 0, 0),
                Vector("policy 3 with a zero delay reads as 0", Payload(3, 0), 0, 0),
                Vector("policy 3 with a delay under one hour reads as 0", Payload(3, 30), 0, 0),
                Vector("policy 3 with a delay over one year reads as 0", Payload(3, 600000), 0, 0),
                Vector("a stray delay with policy 1 is dropped", Payload(1, 180), 1, 0),
                Vector("a stray delay with no policy is dropped", Payload(null, 180), 0, 0),
                Vector("stay in place", Payload(1, null), 1, 0),
                Vector("move to the end", Payload(2, null), 2, 0),
                Vector("an unknown policy number reads as 0", Payload(7, 180), 0, 0),
                Vector("no field at all (a note of an older version)", Payload(null, null), 0, 0))
        };
    }

    [Fact]
    public void RegenerateVectors_OnlyWhenAsked()
    {
        if (Environment.GetEnvironmentVariable("ALDUNE_REGEN_VECTORS") != "1") return;
        var options = new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        File.WriteAllText(VectorsPath(), Build().ToJsonString(options) + "\n", new UTF8Encoding(false));
    }

    [Fact]
    public void CoreReadsEveryVectorIntoThePolicyAndDelayTheFileSays()
    {
        var file = JsonNode.Parse(File.ReadAllText(VectorsPath()))!.AsObject();
        var vectors = file["vectors"]!.AsArray().Select(n => n!.AsObject()).ToList();
        Assert.True(vectors.Count >= 10);

        foreach (var vector in vectors)
        {
            var name = vector["name"]!.GetValue<string>();
            var envelope = SyncEnvelopeCodec.Deserialize(Encoding.UTF8.GetBytes(vector["envelopeJson"]!.GetValue<string>()));

            var note = SyncEnvelopeCodec.DecryptNote(envelope, Key);

            var expected = vector["expected"]!.AsObject();
            Assert.True(expected["completedTasks"]!.GetValue<int>() == (int)note.CompletedTasks, $"{name}: completedTasks");
            Assert.True(expected["completedTasksDelay"]!.GetValue<int>() == note.CompletedTasksDelayMinutes, $"{name}: completedTasksDelay");
        }
    }

    [Fact]
    public void WhatCoreWritesForPolicy3IsExactlyTheVectorOfTheFile()
    {
        var file = JsonNode.Parse(File.ReadAllText(VectorsPath()))!.AsObject();
        var first = file["vectors"]!.AsArray()[0]!.AsObject();
        var written = new Note
        {
            Id = Guid.Parse(NoteId), Text = "Compra\n☒ leche", Color = "#EBD38B", CreatedAt = DateTimeOffset.Parse(Stamp), UpdatedAt = DateTimeOffset.Parse(Stamp),
            State = NoteState.Active, ScreenOrigin = "primary", CompletedTasks = CompletedTasksPolicy.DeleteAfterDelay, CompletedTasksDelayMinutes = 180
        };
        var envelope = SyncEnvelopeCodec.CreateNote(written, Key, Device);
        using var cipher = new ContentCipher(Key);
        var payload = Encoding.UTF8.GetString(Convert.FromBase64String(cipher.Decrypt(new EncryptedContent(
            Convert.FromBase64String(envelope.CipherText!), Convert.FromBase64String(envelope.Nonce!), Convert.FromBase64String(envelope.Tag!)))));

        Assert.Equal(first["payloadJson"]!.GetValue<string>(), payload);
    }

    // Core and Kotlin must agree on a payload with a malformed rule: the note is still read, and the rule reads as 0 (never a failure, never a deletion).
    [Theory]
    [InlineData("\"completedTasks\":3,\"completedTasksDelay\":99999999999")]
    [InlineData("\"completedTasks\":3,\"completedTasksDelay\":180.5")]
    [InlineData("\"completedTasks\":3,\"completedTasksDelay\":null")]
    [InlineData("\"completedTasks\":99999999999,\"completedTasksDelay\":180")]
    [InlineData("\"completedTasks\":1.5")]
    [InlineData("\"completedTasks\":{\"a\":1},\"completedTasksDelay\":[1,2]")]
    public void AMalformedRuleStillReadsTheNote_AsAsInMySettings(string extra)
    {
        var vector = Vector("malformed", Payload(null, null).TrimEnd('}') + "," + extra + "}", 0, 0);
        var envelope = SyncEnvelopeCodec.Deserialize(Encoding.UTF8.GetBytes(vector["envelopeJson"]!.GetValue<string>()));

        var note = SyncEnvelopeCodec.DecryptNote(envelope, Key);

        Assert.Equal("Compra\n☒ leche", note.Text);
        Assert.Equal(CompletedTasksPolicy.Default, note.CompletedTasks);
        Assert.Equal(0, note.CompletedTasksDelayMinutes);
    }

    // Kotlin reads a number written as text ("180") as the number, so Core does too: the same payload gives the same rule on both sides.
    [Fact]
    public void ANumberWrittenAsTextReadsAsTheNumber_LikeKotlin()
    {
        var vector = Vector("as text", Payload(null, null).TrimEnd('}') + "," + "\"completedTasks\":\"3\",\"completedTasksDelay\":\" 180 \"" + "}", 3, 180);
        var envelope = SyncEnvelopeCodec.Deserialize(Encoding.UTF8.GetBytes(vector["envelopeJson"]!.GetValue<string>()));

        var note = SyncEnvelopeCodec.DecryptNote(envelope, Key);

        Assert.Equal(CompletedTasksPolicy.DeleteAfterDelay, note.CompletedTasks);
        Assert.Equal(180, note.CompletedTasksDelayMinutes);
    }
}
