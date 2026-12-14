// Geçici test arayüzü (IMGUI): kayıt, giriş, karakter oluşturma/seçme, sohbet.
// Hiçbir UI kurulumu gerektirmez; gerçek arayüz yapılınca bu bileşen kaldırılır.

using System;
using System.Collections.Generic;
using Mmo.Net;
using Mmo.Net.Proto;
using UnityEngine;

public class DebugGameGUI : MonoBehaviour
{
    string _user = "", _pass = "", _newName = "";
    int _class = 1, _faction = 1;
    string _status = "";
    bool _busy;
    CharacterListResponse _chars;
    string _chatInput = "";
    readonly List<string> _chatLog = new List<string>();
    Vector2 _chatScroll;

    GameClient Client => NetworkManager.Instance.Client;

    void OnEnable()
    {
        Client.OnChat += HandleChat;
        Client.OnKicked += HandleKick;
        Client.OnSessionLost += HandleLost;
        Client.OnServerError += HandleError;
        _user = PlayerPrefs.GetString("debug_user", "");
    }

    void OnDisable()
    {
        if (NetworkManager.Instance == null) return;
        Client.OnChat -= HandleChat;
        Client.OnKicked -= HandleKick;
        Client.OnSessionLost -= HandleLost;
        Client.OnServerError -= HandleError;
    }

    void HandleChat(ChatMessage m)
    {
        string prefix = m.Channel == ChatChannel.ChatGlobal ? "[Genel] " : m.Channel == ChatChannel.ChatWhisper ? "[Fısıltı] " : "";
        _chatLog.Add($"{prefix}{m.FromName}: {m.Text}");
        if (_chatLog.Count > 50) _chatLog.RemoveAt(0);
        _chatScroll.y = float.MaxValue;
    }

    void HandleKick(string msg) { _status = "Sunucudan atıldın: " + msg; _chars = null; }
    void HandleLost() { _status = "Bağlantı koptu, tekrar giriş yap."; _chars = null; }
    void HandleError(ErrorResponse e) { _status = e.Message; }

    async void Run(Func<System.Threading.Tasks.Task> action)
    {
        if (_busy) return;
        _busy = true;
        _status = "...";
        try
        {
            await action();
            if (_status == "...") _status = "";
        }
        catch (NetException e) { _status = "Hata: " + e.Code; }
        catch (Exception e) { _status = "Hata: " + e.Message; }
        finally { _busy = false; }
    }

    void OnGUI()
    {
        // Telefonda okunabilsin diye ölçekle.
        float scale = Mathf.Max(1f, Screen.height / 720f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        var area = new Rect(10, 10, 360, Screen.height / scale - 20);
        GUILayout.BeginArea(area, GUI.skin.box);

        switch (Client.State)
        {
            case ClientState.Disconnected: DrawLogin(); break;
            case ClientState.LoggedIn: DrawCharacters(); break;
            case ClientState.InWorld: DrawInWorld(); break;
            case ClientState.Reconnecting: GUILayout.Label("Bağlantı koptu, yeniden bağlanılıyor..."); break;
        }
        if (!string.IsNullOrEmpty(_status)) GUILayout.Label(_status);
        GUILayout.EndArea();
    }

    void DrawLogin()
    {
        GUILayout.Label("Kullanıcı adı");
        _user = GUILayout.TextField(_user, 20);
        GUILayout.Label("Şifre");
        _pass = GUILayout.PasswordField(_pass, '*', 64);
        GUI.enabled = !_busy;
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Giriş"))
            Run(async () =>
            {
                await Client.LoginAsync(_user, _pass);
                PlayerPrefs.SetString("debug_user", _user);
                _chars = await Client.GetCharactersAsync();
            });
        if (GUILayout.Button("Kayıt ol"))
            Run(async () => { await Client.RegisterAsync(_user, _pass); _status = "Hesap açıldı, şimdi giriş yap."; });
        GUILayout.EndHorizontal();
        GUI.enabled = true;
    }

    void DrawCharacters()
    {
        GUI.enabled = !_busy;
        GUILayout.Label("Karakterler");
        if (_chars != null)
        {
            foreach (var c in _chars.Characters)
                if (GUILayout.Button($"{c.Name}  (Sv {c.Level}, {c.Class}, {c.Faction})"))
                    Run(() => Client.EnterWorldAsync(c.Id));

            if (_chars.Characters.Count < _chars.MaxCharacters)
            {
                GUILayout.Space(10);
                GUILayout.Label("Yeni karakter adı");
                _newName = GUILayout.TextField(_newName, 16);
                _class = GUILayout.Toolbar(_class - 1, new[] { "Savaşçı", "Hırsız", "Büyücü", "Rahip" }) + 1;
                _faction = GUILayout.Toolbar(_faction - 1, new[] { "Ulus 1", "Ulus 2" }) + 1;
                if (GUILayout.Button("Oluştur"))
                    Run(async () =>
                    {
                        await Client.CreateCharacterAsync(_newName, (CharacterClass)_class, (Faction)_faction);
                        _chars = await Client.GetCharactersAsync();
                    });
            }
        }
        if (GUILayout.Button("Çıkış")) { Client.Logout(); _chars = null; }
        GUI.enabled = true;
    }

    void DrawInWorld()
    {
        var w = Client.World;
        GUILayout.Label($"{w.Character.Name}  |  ping {Client.PingMs} ms");
        _chatScroll = GUILayout.BeginScrollView(_chatScroll, GUILayout.Height(200));
        foreach (var line in _chatLog) GUILayout.Label(line);
        GUILayout.EndScrollView();
        GUILayout.BeginHorizontal();
        _chatInput = GUILayout.TextField(_chatInput, 200);
        if (GUILayout.Button("Gönder", GUILayout.Width(80)) && _chatInput.Trim().Length > 0)
        {
            // "/g mesaj" → genel, "/w isim mesaj" → fısıltı, diğerleri → yakındakiler.
            string t = _chatInput.Trim();
            if (t.StartsWith("/g "))
                Client.SendChat(ChatChannel.ChatGlobal, t.Substring(3));
            else if (t.StartsWith("/w "))
            {
                var parts = t.Substring(3).Split(new[] { ' ' }, 2);
                if (parts.Length == 2) Client.SendChat(ChatChannel.ChatWhisper, parts[1], parts[0]);
            }
            else
                Client.SendChat(ChatChannel.ChatLocal, t);
            _chatInput = "";
        }
        GUILayout.EndHorizontal();
        if (GUILayout.Button("Oyundan çık")) { Client.Logout(); _chars = null; _chatLog.Clear(); }
    }
}
