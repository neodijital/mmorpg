using Godot;
using Mmo.Net.Proto;

/// Yükselip kaybolan hasar/iyileştirme yazısı. Kalabalıkta üst üste binmesin diye ekranda küçük rastgele kaydırma
/// alır ve aynı hedefe art arda gelenler bir satır yukarıdan başlar. Dirençli büyüde yanında küçük kalkan simgesi.
public partial class FloatingText : Node3D
{
    double _life;
    const double Duration = 1.1;
    Vector3 _start;
    uint _target;
    int _slot, _span = 1;

    // Ekran çözünürlüğünde çizilir (EkranYazisi.cs). Boyutlar "yazının pikseli": 0,0009 m, size ile büyür.
    EkranYazisi _yazi;
    string _metin = "";
    Color _renk;
    float _buyuk = 1f;
    Vector2 _kayma;
    Texture2D _icon; // direnç kalkanı (varsa)
    const float Birim = 0.0009f / EkranYazisi.PikselBoy;

    public override void _Ready() =>
        _yazi = EkranYazilari.Ekle(new EkranYazisi { Sahip = this, Boya = Ciz, Menzil = 1000f, Engelli = false, Dolu = true });

    void Ciz(CanvasItem ci, float k)
    {
        k *= Birim * _buyuk;
        EkranYazisi.Yaz(ci, k, _metin, 56, 14, _renk, new Color(0, 0, 0, 0.9f), EkranYazisi.Dikey.Orta, _kayma.X, _kayma.Y);
        if (_icon == null) return;
        float w = UiYazi.Kalin.GetStringSize(_metin, HorizontalAlignment.Left, -1, EkranYazisi.Punto(56, k)).X / k;
        EkranYazisi.Simge(ci, k, _icon, 44f, new Color(0.85f, 0.9f, 1f), _kayma.X + w * 0.5f + 28f, _kayma.Y);
    }

    // Hedef başına son yazılar: yeni gelen, henüz yükselmemiş olanın üstüne binmesin.
    static readonly System.Collections.Generic.Dictionary<uint, System.Collections.Generic.List<FloatingText>> Live = new();

    public static void Spawn(Node parent, Vector3 pos, string text, Color color, float size = 1f) =>
        Spawn(parent, 0, pos, text, color, size);

    // Telefon için havuz: biten yazı silinmez, gizlenip burada bekler; yeni yazı önce buradan alınır
    // (kalabalık dövüşte saniyede onlarca yazı yaratıp silmek yerine).
    static readonly System.Collections.Generic.Stack<FloatingText> Pool = new();
    const int PoolMax = 40;
    /// Havuzda bekliyor (görünmez, işlem görmüyor).
    public bool Idle { get; private set; }

    public static void Spawn(Node parent, uint target, Vector3 pos, string text, Color color, float size = 1f, Texture2D icon = null)
    {
        FloatingText t = null;
        while (Pool.Count > 0 && t == null)
        {
            var p = Pool.Pop();
            if (IsInstanceValid(p) && !p.IsQueuedForDeletion()) t = p;
        }
        t ??= new FloatingText();
        t._metin = text ?? "";
        t._renk = color;
        t._buyuk = size;
        t._icon = icon;
        t._life = 0;
        t.Idle = false;
        t.Visible = true;
        t.SetProcess(true);
        // Önce ağaca (başka düğümden geliyorsa _ExitTree aşağıdaki Live kaydını silmesin).
        if (t.GetParent() != parent)
        {
            t.GetParent()?.RemoveChild(t);
            parent.AddChild(t);
        }
        // Aynı hedefin yazıları: ilk boş satır (0, 1, 2...; satır ekranda ~60 px yukarı). Büyük yazı (kritik) iki satır kaplar.
        int span = size > 1.2f ? 2 : 1;
        int slot = 0;
        if (target != 0)
        {
            if (!Live.TryGetValue(target, out var list)) Live[target] = list = new();
            list.RemoveAll(x => !IsInstanceValid(x) || x._life > 0.5);
            bool Busy(int s) => list.Exists(x => s >= x._slot && s < x._slot + x._span);
            while (slot < 6 && (Busy(slot) || (span == 2 && Busy(slot + 1)))) slot++;
            list.Add(t);
        }
        t._target = target;
        t._slot = slot;
        t._span = span;
        // Ekranda rastgele kaydırma (piksel; FixedSize olduğu için uzaklıktan bağımsız). Offset yazının kendi pikseliyle:
        // büyük yazıda aynı ekran mesafesi için size'a bölünür.
        float y = (slot + (span - 1) * 0.5f) * 60f + (float)GD.RandRange(-6, 6);
        t._kayma = new Vector2((float)GD.RandRange(-34, 34) / size, y / size);
        t._start = pos + new Vector3((float)GD.RandRange(-0.15, 0.15), 0, (float)GD.RandRange(-0.15, 0.15));
        t.GlobalPosition = t._start;
        t._yazi.Modulate = Colors.White;
        t._yazi.Yenile(true);
    }

    public override void _Process(double delta)
    {
        _life += delta;
        float k = (float)(_life / Duration);
        GlobalPosition = _start + new Vector3(0, k * 1.2f, 0);
        _yazi.Modulate = new Color(1, 1, 1, Mathf.Max(0f, 1 - k * k));   // dış çizgi ve simge de birlikte söner
        if (_life >= Duration) Finish();
    }

    /// Süresi biten yazı: havuz doluysa silinir, değilse gizlenip havuza girer.
    void Finish()
    {
        Unlist();
        if (Pool.Count >= PoolMax) { QueueFree(); return; }
        Idle = true;
        Visible = false;
        SetProcess(false);
        Pool.Push(this);
    }

    void Unlist()
    {
        if (_target != 0 && Live.TryGetValue(_target, out var list))
        {
            list.Remove(this);
            if (list.Count == 0) Live.Remove(_target);
        }
        _target = 0;
    }

    public override void _ExitTree() => Unlist();
}
