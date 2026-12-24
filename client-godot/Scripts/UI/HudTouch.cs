// Oyun ekranındaki dokunmaları dağıtır:
//   - Sol alt bölgede (solak düzeninde sağ alt) başlayan dokunma → joystick; sabit joystick'te yalnız dairesinde başlayan
//   - Başka boş yerde başlayan dokunma → kamera (tek parmak döndür, iki parmak yakınlaş)
//   - Butonlar, sohbet gibi arayüz parçalarının üstündeki dokunmalar → onlara bırakılır (skill yuvası parmak
//     kalkınca çalışır; uzun basınca bilgi kutusu açılır, skill çalışmaz)
//   - Yere atılan büyüde (Meteor...) nişan alırken: oyun alanındaki ilk parmak daireyi taşır
// Bilgisayarda fare de dokunma gibi çalışır (project.godot: emulate_touch_from_mouse). Tekerlek = yakınlaş.

using System.Collections.Generic;
using Godot;

public partial class HudTouch : Control
{
    /// Joystick bölgesi (ekran oranı): sol %42, alt %50.
    public float JoystickWidth = 0.42f, JoystickHeight = 0.5f;
    /// Ekran genişliği boyunca sürükleyince kaç derece dönsün.
    public float DegreesPerScreen = 300f, PitchDegreesPerScreen = 120f;
    public float PinchZoomSpeed = 0.04f, WheelZoomStep = 1.5f;

    public VirtualJoystick Joystick;
    /// Bu kontrollerin üstüne dokunulursa joystick/kamera tepki vermez.
    public readonly List<Control> Blockers = new List<Control>();
    /// Dikdörtgeninin tamamı değil, yalnız görünen parçaları dokunuşu tutan kontroller (ör. etkinlik başvuru simgesi).
    public readonly List<System.Func<Vector2, bool>> HitBlockers = new List<System.Func<Vector2, bool>>();
    /// Saldırı/skill/iksir butonları (her parmakla basılabilsin).
    public readonly List<ActionButton> Buttons = new List<ActionButton>();

    // Kısa dokunma (sürüklemeden) = hedef seç.
    readonly Dictionary<int, Vector2> _tapStart = new Dictionary<int, Vector2>();
    readonly Dictionary<int, ulong> _tapTime = new Dictionary<int, ulong>();

    readonly Dictionary<int, Vector2> _camTouches = new Dictionary<int, Vector2>();
    float _lastPinch;
    int _aimTouch = -1; // daireyi taşıyan parmak

    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

    bool Blocked(Vector2 globalPos)
    {
        foreach (var c in Blockers)
            if (c.IsVisibleInTree() && c.GetGlobalRect().HasPoint(globalPos)) return true;
        foreach (var h in HitBlockers)
            if (h(globalPos)) return true;
        return false;
    }

    public override void _Input(InputEvent e)
    {
        if (!IsVisibleInTree() || (GameUI.Instance?.ModalOpen ?? false) || FotoModu.Acik) return;

        if (e is InputEventScreenTouch t)
        {
            var local = MakeInputLocal(t) as InputEventScreenTouch;
            var global = local.Position + GetGlobalRect().Position;
            if (t.Pressed)
            {
                if (Blocked(global)) return; // açık pencere/sohbet önce gelir
                foreach (var b in Buttons)
                    if (b.TryPress(global, t.Index))
                    {
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                GetViewport().GuiReleaseFocus(); // oyun alanına dokununca sohbet klavyesi kapansın
                // Sohbet açıkken joystick yukarı kayar; çizili dairesinin üst yarısı bölgenin dışında kalıyordu.
                float x = Joystick.Sagda ? Size.X - local.Position.X : local.Position.X;
                bool inStickZone = !Settings.JoystickSabit && x < Size.X * JoystickWidth && local.Position.Y > Size.Y * (1 - JoystickHeight)
                    || Joystick.Ustunde(local.Position);
                var pc = PlayerCombat.Instance;
                if (inStickZone && !Joystick.Engaged) Joystick.Begin(t.Index, local.Position);
                else if (pc?.Aiming != null && _aimTouch < 0 && _camTouches.Count == 0 && pc.AimAt(t.Position))
                {
                    _aimTouch = t.Index;
                    GetViewport().SetInputAsHandled();
                }
                else
                {
                    _camTouches[t.Index] = local.Position;
                    _tapStart[t.Index] = t.Position;
                    _tapTime[t.Index] = Time.GetTicksMsec();
                    if (_camTouches.Count == 2) _lastPinch = PinchDistance();
                }
            }
            else
            {
                foreach (var b in Buttons)
                    if (b.Release(t.Index))
                    {
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                if (t.Index == _aimTouch)
                {
                    _aimTouch = -1;
                    return;
                }
                if (_tapStart.TryGetValue(t.Index, out var start))
                {
                    _tapStart.Remove(t.Index);
                    bool quick = Time.GetTicksMsec() - _tapTime[t.Index] < 450;
                    float slop = 20f * DisplayServer.WindowGetSize().Y / 1080f;
                    if (quick && start.DistanceTo(t.Position) < slop && _camTouches.Count <= 1)
                        PlayerCombat.Instance?.TapAt(t.Position);
                }
                if (t.Index == Joystick.TouchIndex) Joystick.Reset();
                if (_camTouches.Remove(t.Index) && _camTouches.Count == 2) _lastPinch = PinchDistance();
            }
        }
        else if (e is InputEventScreenDrag d)
        {
            var local = (InputEventScreenDrag)MakeInputLocal(d);
            if (d.Index == Joystick.TouchIndex)
            {
                Joystick.Move(local.Position);
                return;
            }
            if (d.Index == _aimTouch)
            {
                if (PlayerCombat.Instance?.Aiming == null) _aimTouch = -1;
                else PlayerCombat.Instance.AimAt(d.Position);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (!_camTouches.ContainsKey(d.Index)) return;
            _camTouches[d.Index] = local.Position;
            var cam = CameraRig.Instance;
            if (cam == null) return;
            if (_camTouches.Count == 1)
            {
                cam.Orbit(-local.Relative.X / Size.X * DegreesPerScreen, local.Relative.Y / Size.Y * PitchDegreesPerScreen);
            }
            else if (_camTouches.Count == 2)
            {
                float dist = PinchDistance();
                cam.Zoom(-(dist - _lastPinch) * PinchZoomSpeed);
                _lastPinch = dist;
            }
        }
        else if (e is InputEventMouseButton mb && mb.Pressed &&
                 (mb.ButtonIndex == MouseButton.WheelUp || mb.ButtonIndex == MouseButton.WheelDown))
        {
            var global = ((InputEventMouseButton)MakeInputLocal(mb)).Position + GetGlobalRect().Position;
            if (Blocked(global)) return; // sohbetin üstündeyken sohbet kaysın
            CameraRig.Instance?.Zoom(mb.ButtonIndex == MouseButton.WheelUp ? -WheelZoomStep : WheelZoomStep);
        }
    }

    float PinchDistance()
    {
        var it = _camTouches.Values.GetEnumerator();
        it.MoveNext();
        var a = it.Current;
        it.MoveNext();
        return a.DistanceTo(it.Current);
    }

    /// Parmakların kalktığı buraya ulaşmayacak (mesaj kutusu açıldı, uygulama arkaya atıldı): hepsi kalkmış sayılır.
    /// Yoksa karakter kendi kendine yürümeyi sürdürür, kamera da tek parmakla dönmek yerine yakınlaşırdı.
    void HepsiniBirak()
    {
        _camTouches.Clear();
        _tapStart.Clear();
        foreach (var b in Buttons) b.CancelHold();
        _aimTouch = -1;
    }

    public override void _Process(double delta)
    {
        if (!(GameUI.Instance?.ModalOpen ?? false) && !FotoModu.Acik) return;
        if (Joystick.Engaged) Joystick.Release();
        if (_camTouches.Count > 0 || _aimTouch >= 0) HepsiniBirak();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationVisibilityChanged && !IsVisibleInTree()) HepsiniBirak();
        if (what == NotificationApplicationPaused || what == NotificationApplicationFocusOut) HepsiniBirak();
    }
}
