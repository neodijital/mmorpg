// Oyun içi sohbet: mesaj geçmişi, kanal seçimi (Yakın / Genel / Fısıltı), yazı kutusu.
//  - Bir mesajdaki isme dokun = o kişiye fısıltı moduna geç.
//  - Kısayollar: "/g mesaj" genel, "/y mesaj" yakın, "/w isim mesaj" fısıltı, "/r mesaj" son fısıldayana cevap.
//  - Yakın sohbet mesajları konuşanın başının üstünde balon olarak da görünür.

using System.Collections.Generic;
using Mmo.Net.Proto;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ChatPanel : MonoBehaviour
{
    public int maxLines = 80;

    static readonly Color LocalColor = new Color(0.95f, 0.95f, 0.95f);
    static readonly Color GlobalColor = new Color(1f, 0.78f, 0.35f);
    static readonly Color WhisperColor = new Color(1f, 0.55f, 0.95f);

    ChatChannel _channel = ChatChannel.ChatLocal;
    string _lastWhisperTo = "";
    string _lastWhisperFrom = "";
    int _unread;
    bool _collapsed;

    ScrollRect _scroll;
    RectTransform _content;
    GameObject _logArea;
    InputField _input, _target;
    Button _channelBtn, _toggleBtn;
    readonly Queue<GameObject> _lines = new Queue<GameObject>();

    Mmo.Net.GameClient Client => NetworkManager.Instance.Client;

    public static ChatPanel Create(RectTransform rt)
    {
        var p = rt.gameObject.AddComponent<ChatPanel>();
        p.Build(rt);
        return p;
    }

    void Build(RectTransform rt)
    {
        // Geçmiş (yarı saydam kutu).
        var log = UiFactory.Panel("Gecmis", rt, new Color(0, 0, 0, 0.45f));
        var lrt = log.rectTransform;
        lrt.anchorMin = new Vector2(0, 0);
        lrt.anchorMax = new Vector2(1, 1);
        lrt.offsetMin = new Vector2(0, 96);
        lrt.offsetMax = Vector2.zero;
        _scroll = UiFactory.VerticalScroll("Liste", lrt, out _content, 2);
        UiFactory.Stretch((RectTransform)_scroll.transform, 4, 4, 4, 4);
        _logArea = log.gameObject;

        // Alt satır: [kanal] [kime] [mesaj.........] [>]
        var row = UiFactory.Rect("YaziSatiri", rt);
        row.anchorMin = new Vector2(0, 0);
        row.anchorMax = new Vector2(1, 0);
        row.pivot = new Vector2(0.5f, 0);
        row.offsetMin = new Vector2(0, 0);
        row.offsetMax = new Vector2(0, 86);
        var h = UiFactory.Row(row, 8);
        h.childForceExpandWidth = false;

        _toggleBtn = UiFactory.Button("Ac/Kapa", row, "–", ToggleCollapsed, new Color(0, 0, 0, 0.55f), UiTheme.FontSmall);
        UiFactory.Size(_toggleBtn, -1, 80);
        _channelBtn = UiFactory.Button("Kanal", row, "", CycleChannel, new Color(0, 0, 0, 0.55f), UiTheme.FontSmall);
        UiFactory.Size(_channelBtn, -1, 130);
        _target = UiFactory.Input("Kime", row, "kime?", InputField.ContentType.Standard, 16, UiTheme.FontSmall);
        UiFactory.Size(_target, -1, 170);
        _input = UiFactory.Input("Mesaj", row, "mesaj yaz...", InputField.ContentType.Standard, 200, UiTheme.FontSmall);
        UiFactory.Size(_input, -1, 100, 1);
        _input.onEndEdit.AddListener(OnEndEdit);
        var send = UiFactory.Button("Gonder", row, "Gönder", Send, UiTheme.AccentDark, UiTheme.FontSmall);
        UiFactory.Size(send, -1, 130);

        UpdateChannelUi();
    }

    void OnEnable()
    {
        if (NetworkManager.Instance != null) Client.OnChat += HandleChat;
    }

    void OnDisable()
    {
        if (NetworkManager.Instance != null) Client.OnChat -= HandleChat;
    }

    public void Clear()
    {
        while (_lines.Count > 0) Destroy(_lines.Dequeue());
        _unread = 0;
        UpdateToggleLabel();
    }

    // ---------------- Gelen mesajlar ----------------

    void HandleChat(ChatMessage m)
    {
        bool mine = m.FromEntityId == Client.MyEntityId;
        string from = UiFactory.Escape(m.FromName);
        string text = UiFactory.Escape(m.Text);
        string line;
        Color color;
        switch (m.Channel)
        {
            case ChatChannel.ChatGlobal:
                color = GlobalColor;
                line = $"[Genel] <b>{from}</b>: {text}";
                break;
            case ChatChannel.ChatWhisper:
                color = WhisperColor;
                if (mine)
                    line = $"[Fısıltı] → <b>{UiFactory.Escape(_lastWhisperTo)}</b>: {text}";
                else
                {
                    _lastWhisperFrom = m.FromName;
                    line = $"[Fısıltı] <b>{from}</b>: {text}";
                }
                break;
            default:
                color = LocalColor;
                line = $"<b>{from}</b>: {text}";
                ShowBubble(m, mine);
                break;
        }
        AddLine(line, color, mine ? null : m.FromName);
    }

    void ShowBubble(ChatMessage m, bool mine)
    {
        NameTag tag = null;
        if (mine)
        {
            if (LocalPlayer.Instance != null) tag = LocalPlayer.Instance.GetComponent<NameTag>();
        }
        else if (WorldView.Instance != null && WorldView.Instance.TryGet(m.FromEntityId, out var e) && e != null)
        {
            tag = e.Tag;
        }
        if (tag != null) tag.ShowChat(m.Text);
    }

    public void AddSystem(string text, Color color) => AddLine("• " + UiFactory.Escape(text), color, null);

    void AddLine(string richText, Color color, string clickName)
    {
        var t = UiFactory.Text("Satir", _content, richText, UiTheme.FontSmall, TextAnchor.UpperLeft, color);
        var outline = t.gameObject.AddComponent<Shadow>();
        outline.effectColor = new Color(0, 0, 0, 0.8f);
        if (!string.IsNullOrEmpty(clickName))
        {
            t.raycastTarget = true;
            var click = t.gameObject.AddComponent<ChatLineClick>();
            click.Init(this, clickName);
        }
        _lines.Enqueue(t.gameObject);
        while (_lines.Count > maxLines) Destroy(_lines.Dequeue());

        if (_collapsed)
        {
            _unread++;
            UpdateToggleLabel();
        }
        // En alta kaydır (yerleşim bir sonraki karede hesaplanır).
        Canvas.ForceUpdateCanvases();
        _scroll.verticalNormalizedPosition = 0f;
    }

    // ---------------- Gönderme ----------------

    void OnEndEdit(string _)
    {
        bool submit = Application.isMobilePlatform ? !_input.wasCanceled : EnterPressed();
        if (!submit) return;
        Send();
        // Bilgisayarda Enter'dan sonra yazmaya devam edilebilsin.
        if (!Application.isMobilePlatform) _input.ActivateInputField();
    }

    static bool EnterPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = UnityEngine.InputSystem.Keyboard.current;
        return k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#else
        return true;
#endif
    }

    void Send()
    {
        string t = (_input.text ?? "").Trim();
        if (t.Length == 0) return;
        var channel = _channel;
        string to = (_target.text ?? "").Trim();

        if (t.StartsWith("/"))
        {
            var parts = t.Split(new[] { ' ' }, 2);
            string cmd = parts[0].ToLowerInvariant();
            string rest = parts.Length > 1 ? parts[1].Trim() : "";
            switch (cmd)
            {
                case "/g": channel = ChatChannel.ChatGlobal; t = rest; break;
                case "/y": channel = ChatChannel.ChatLocal; t = rest; break;
                case "/w":
                case "/f":
                    var p = rest.Split(new[] { ' ' }, 2);
                    channel = ChatChannel.ChatWhisper;
                    to = p[0];
                    t = p.Length > 1 ? p[1].Trim() : "";
                    break;
                case "/r":
                case "/c":
                    channel = ChatChannel.ChatWhisper;
                    to = _lastWhisperFrom;
                    t = rest;
                    break;
            }
        }
        if (t.Length == 0) return;
        if (channel == ChatChannel.ChatWhisper)
        {
            if (to.Length == 0)
            {
                AddSystem("Fısıltı için kime yazacağını seç (bir isme dokun veya \"kime?\" kutusunu doldur).", UiTheme.Error);
                return;
            }
            _lastWhisperTo = to;
            _target.text = to;
        }
        Client.SendChat(channel, t, channel == ChatChannel.ChatWhisper ? to : "");
        _input.text = "";
    }

    // ---------------- Kanal / görünüm ----------------

    void CycleChannel()
    {
        _channel = _channel == ChatChannel.ChatLocal ? ChatChannel.ChatGlobal
            : _channel == ChatChannel.ChatGlobal ? ChatChannel.ChatWhisper
            : ChatChannel.ChatLocal;
        UpdateChannelUi();
    }

    /// Bir isme dokununca çağrılır: fısıltı moduna geçer ve yazı kutusunu açar.
    public void StartWhisper(string name)
    {
        _channel = ChatChannel.ChatWhisper;
        _target.text = name;
        UpdateChannelUi();
        if (_collapsed) ToggleCollapsed();
        _input.ActivateInputField();
    }

    void UpdateChannelUi()
    {
        string label;
        Color c;
        switch (_channel)
        {
            case ChatChannel.ChatGlobal: label = "Genel"; c = GlobalColor; break;
            case ChatChannel.ChatWhisper: label = "Fısıltı"; c = WhisperColor; break;
            default: label = "Yakın"; c = LocalColor; break;
        }
        UiFactory.SetLabel(_channelBtn, label);
        _channelBtn.GetComponentInChildren<Text>().color = c;
        _target.gameObject.SetActive(_channel == ChatChannel.ChatWhisper);
    }

    void ToggleCollapsed()
    {
        _collapsed = !_collapsed;
        _logArea.SetActive(!_collapsed);
        if (!_collapsed) _unread = 0;
        UpdateToggleLabel();
    }

    void UpdateToggleLabel()
    {
        UiFactory.SetLabel(_toggleBtn, _collapsed ? (_unread > 0 ? _unread.ToString() : "+") : "–");
    }
}
