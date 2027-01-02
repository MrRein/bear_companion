using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Mecho;

/// <summary>
/// Тайните съобщения: някой пише от малка уеб страница (виж PageUrl), мечокът го казва като
/// свой въпрос, а отговорът на Тут се връща на страницата. Минава през ntfy.sh, но криптирано
/// (AES-GCM с общ ключ) – сървърът вижда само безсмислици. Ключът и каналът са в записа и в
/// линка към страницата (след „#“ – той не стига до никой сървър).
/// Канали: {база}a – към мечока, {база}b – отговорите (и „каза го“), {база}p – само известие „има отговор“.
/// </summary>
internal static class RemoteChat
{
    public const string Server = "https://ntfy.sh/";
    public const string PageUrl = "https://mrrein.github.io/mecho-chat/";
    private const string Prefix = "m1.";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    /// <summary>Самопроверката: вместо в мрежата – тук (канал, текст).</summary>
    internal static Action<string, string>? SendHook;

    public static string NewTopic() => "mecho" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();
    public static string NewKey() => B64(RandomNumberGenerator.GetBytes(32));

    public static string Link(string topic, string key) => $"{PageUrl}#t={topic}&k={key}";

    public static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static byte[] UnB64(string s)
    {
        s = s.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }

    /// <summary>„m1.“ + base64url(nonce 12 | шифър | tag 16) – същото като WebCrypto AES-GCM на страницата.</summary>
    public static string Encrypt(string key, string plain)
    {
        var k = UnB64(key);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var data = Encoding.UTF8.GetBytes(plain);
        var cipher = new byte[data.Length];
        var tag = new byte[16];
        using (var aes = new AesGcm(k, 16)) aes.Encrypt(nonce, data, cipher, tag);
        return Prefix + B64(nonce.Concat(cipher).Concat(tag).ToArray());
    }

    /// <summary>Разкрива; чуждо или повредено – null.</summary>
    public static string? Decrypt(string key, string text)
    {
        try
        {
            if (!text.StartsWith(Prefix)) return null;
            var all = UnB64(text[Prefix.Length..]);
            if (all.Length < 12 + 16) return null;
            var nonce = all[..12];
            var tag = all[^16..];
            var cipher = all[12..^16];
            var plain = new byte[cipher.Length];
            using (var aes = new AesGcm(UnB64(key), 16)) aes.Decrypt(nonce, cipher, tag, plain);
            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception) { return null; }
    }

    /// <summary>Новите съобщения към мечока (след since: id на последното казано или „all“).</summary>
    public static async Task<List<(string Id, string Text)>> Poll(string topic, string key, string since)
    {
        var list = new List<(string, string)>();
        string body = await Http.GetStringAsync($"{Server}{topic}a/json?poll=1&since={Uri.EscapeDataString(since)}");
        foreach (var line in body.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            using var doc = JsonDocument.Parse(line);
            var r = doc.RootElement;
            if (r.GetProperty("event").GetString() != "message") continue;
            string id = r.GetProperty("id").GetString() ?? "";
            string msg = r.TryGetProperty("message", out var m) ? m.GetString() ?? "" : "";
            if (Decrypt(key, msg) is not { } json) continue;
            try
            {
                using var p = JsonDocument.Parse(json);
                if (p.RootElement.TryGetProperty("text", out var t) && t.GetString() is { Length: > 0 } text) list.Add((id, text));
            }
            catch (JsonException) { }
        }
        return list;
    }

    /// <summary>Праща криптирано към страницата (отговор или „каза го“); при отговор – и известие без текста.</summary>
    public static async Task Send(string topic, string key, object payload, bool ping)
    {
        string json = JsonSerializer.Serialize(payload);
        if (SendHook != null) { SendHook(topic + "b", json); return; }
        using (var content = new StringContent(Encrypt(key, json), Encoding.UTF8))
            (await Http.PostAsync($"{Server}{topic}b", content)).EnsureSuccessStatusCode();
        if (!ping) return;
        using var req = new HttpRequestMessage(HttpMethod.Post, $"{Server}{topic}p") { Content = new StringContent("Има нов отговор 🐻", Encoding.UTF8) };
        req.Headers.Add("Title", "Mecho");
        req.Headers.Add("Click", PageUrl);
        await Http.SendAsync(req);
    }
}

public sealed partial class PetWindow
{
    private double _nextRemotePoll = 30;
    private bool _remoteBusy;
    private readonly Queue<(string Id, string Text)> _remoteQueue = new();
    private readonly HashSet<string> _remoteSeen = new();

    /// <summary>Тайните съобщения са свързани (в записа има канал и ключ).</summary>
    internal bool RemoteOn => _save.RemoteTopic.Length > 0 && _save.RemoteKey.Length > 0;

    /// <summary>На кадър: на 15 с пита за нови съобщения; казва ги, щом е свободен (буден, видим, без друг въпрос).</summary>
    private void UpdateRemoteChat(double now)
    {
        if (!RemoteOn) return;
        if (_remoteQueue.Count > 0 && IsVisible && !IsAsleep && !ChatIsOpen && !TutorialRunning && !_intro && _state is not (BearState.Drag or BearState.Falling))
            SayRemote(_remoteQueue.Dequeue());
        if (now < _nextRemotePoll || _remoteBusy || SelfTest.Running) return;
        _nextRemotePoll = now + 15;
        _ = PollRemote();
    }

    private async Task PollRemote()
    {
        _remoteBusy = true;
        try
        {
            string topic = _save.RemoteTopic, key = _save.RemoteKey;
            var got = await RemoteChat.Poll(topic, key, _save.RemoteSince.Length > 0 ? _save.RemoteSince : "all");
            foreach (var m in got)
                if (_remoteSeen.Add(m.Id)) _remoteQueue.Enqueue(m);
        }
        catch (Exception) { /* няма интернет – следващия път */ }
        finally { _remoteBusy = false; }
    }

    /// <summary>Казва съобщението като свой въпрос (с поле за отговор); „каза го“ отива на страницата.</summary>
    internal void SayRemote((string Id, string Text) m)
    {
        _save.RemoteSince = m.Id;   // каза го – следващия път не идва пак
        Persist();
        string topic = _save.RemoteTopic, key = _save.RemoteKey;
        Ask(new ChatQuestion(m.Text)
        {
            FreeText = (p, reply) => _ = SendRemote(topic, key, new { type = "reply", re = m.Text, reId = m.Id, text = reply }, ping: true),
            FreePrompt = "",
        });
        _ = SendRemote(topic, key, new { type = "seen", reId = m.Id }, ping: false);
    }

    private static async Task SendRemote(string topic, string key, object payload, bool ping)
    {
        for (int i = 0; i < 3; i++)
        {
            try { await RemoteChat.Send(topic, key, payload, ping); return; }
            catch (Exception) { await Task.Delay(5000 * (i + 1)); }
        }
    }

    /// <summary>Dev: нова връзка (нов канал и ключ) – линкът за страницата отива в клипборда.</summary>
    internal void NewRemoteLink()
    {
        _save.RemoteTopic = RemoteChat.NewTopic();
        _save.RemoteKey = RemoteChat.NewKey();
        _save.RemoteSince = "";
        _remoteQueue.Clear();
        Persist();
        CopyRemoteLink();
    }

    internal void CopyRemoteLink()
    {
        if (!RemoteOn) { Say("Няма връзка за тайни съобщения.", 3); return; }
        try { System.Windows.Clipboard.SetText(RemoteChat.Link(_save.RemoteTopic, _save.RemoteKey)); }
        catch (Exception) { }
        Say("Линкът е копиран. Отвори го на телефона (само там!).", 5);
    }

    internal void StopRemote()
    {
        _save.RemoteTopic = _save.RemoteKey = _save.RemoteSince = "";
        _remoteQueue.Clear();
        Persist();
        Say("Тайните съобщения са спрени.", 3);
    }
}
